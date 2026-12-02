using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PantryWeb.Data;
using PantryWeb.Models;

namespace PantryWeb.Services;

public sealed class BackupDocument
{
    public int Version { get; set; } = 1;
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;
    public List<BackupIngredient> Ingredients { get; set; } = new();
    public List<BackupShoppingItem> ShoppingList { get; set; } = new();
    public List<BackupAlias> Aliases { get; set; } = new();
}

public sealed class BackupIngredient
{
    public string Name { get; set; } = string.Empty;
    public StorageLocation Location { get; set; }
    public double Quantity { get; set; }
    public string Unit { get; set; } = string.Empty;
    public DateOnly BoughtDate { get; set; }
    public DateOnly ExpirationDate { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string? Category { get; set; }
}

public sealed class BackupShoppingItem
{
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = string.Empty;
    public bool IsChecked { get; set; }
    public string? Category { get; set; }
}

public sealed class BackupAlias
{
    public string Name { get; set; } = string.Empty;
    public string CanonicalName { get; set; } = string.Empty;
}

public sealed record BackupImportResult(int Ingredients, int ShoppingItems, int Aliases, bool Replaced);

public class BackupService(
    IDbContextFactory<ApplicationDbContext> factory,
    ILogger<BackupService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public async Task<byte[]> ExportAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        var categories = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        var ingredients = await db.Ingredients.AsNoTracking().OrderBy(i => i.Name).ToListAsync(cancellationToken);
        var shopping = await db.ShoppingListItems.AsNoTracking().OrderBy(i => i.Name).ToListAsync(cancellationToken);
        var aliases = await db.IngredientAliases.AsNoTracking().OrderBy(a => a.Name).ToListAsync(cancellationToken);

        string? CategoryName(int? categoryId)
            => categoryId is not null && categories.TryGetValue(categoryId.Value, out var name) ? name : null;

        var document = new BackupDocument
        {
            ExportedAt = DateTime.UtcNow,
            Ingredients = ingredients.Select(i => new BackupIngredient
            {
                Name = i.Name,
                Location = i.Location,
                Quantity = i.Quantity,
                Unit = i.Unit,
                BoughtDate = i.BoughtDate,
                ExpirationDate = i.ExpirationDate,
                Notes = i.Notes,
                Category = CategoryName(i.CategoryId)
            }).ToList(),
            ShoppingList = shopping.Select(i => new BackupShoppingItem
            {
                Name = i.Name,
                Quantity = i.Quantity,
                Unit = i.Unit,
                IsChecked = i.IsChecked,
                Category = CategoryName(i.CategoryId)
            }).ToList(),
            Aliases = aliases.Select(a => new BackupAlias
            {
                Name = a.Name,
                CanonicalName = a.CanonicalName
            }).ToList()
        };

        return JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions);
    }

    public async Task<BackupImportResult> ImportAsync(
        Stream jsonStream,
        bool replace,
        CancellationToken cancellationToken = default)
    {
        BackupDocument? document;
        try
        {
            document = await JsonSerializer.DeserializeAsync<BackupDocument>(
                jsonStream, JsonOptions, cancellationToken);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Plik nie jest poprawną kopią zapasową.", ex);
        }

        if (document is null)
            throw new InvalidOperationException("Plik kopii zapasowej jest pusty.");

        if (document.Version > 1)
            throw new InvalidOperationException("Kopia pochodzi z nowszej wersji aplikacji.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        if (replace)
        {
            db.Ingredients.RemoveRange(await db.Ingredients.ToListAsync(cancellationToken));
            db.ShoppingListItems.RemoveRange(await db.ShoppingListItems.ToListAsync(cancellationToken));
            db.IngredientAliases.RemoveRange(await db.IngredientAliases.ToListAsync(cancellationToken));
            await db.SaveChangesAsync(cancellationToken);
        }

        var categories = await db.Categories.ToDictionaryAsync(c => c.Name, c => c.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var item in document.Ingredients)
        {
            if (string.IsNullOrWhiteSpace(item.Name)) continue;
            db.Ingredients.Add(new Ingredient
            {
                Name = item.Name.Trim(),
                Location = Enum.IsDefined(item.Location) ? item.Location : StorageLocation.Pantry,
                Quantity = Math.Max(0, item.Quantity),
                Unit = item.Unit.Trim(),
                BoughtDate = item.BoughtDate == default ? DateOnly.FromDateTime(DateTime.Today) : item.BoughtDate,
                ExpirationDate = item.ExpirationDate == default
                    ? DateOnly.FromDateTime(DateTime.Today.AddDays(7))
                    : item.ExpirationDate,
                Notes = item.Notes.Trim(),
                CategoryId = ResolveCategory(item.Category, categories),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        foreach (var item in document.ShoppingList)
        {
            if (string.IsNullOrWhiteSpace(item.Name)) continue;
            db.ShoppingListItems.Add(new ShoppingListItem
            {
                Name = item.Name.Trim(),
                Quantity = Math.Max(0, item.Quantity),
                Unit = item.Unit.Trim(),
                IsChecked = item.IsChecked,
                CategoryId = ResolveCategory(item.Category, categories),
                CreatedAt = DateTime.UtcNow
            });
        }

        foreach (var alias in document.Aliases)
        {
            if (string.IsNullOrWhiteSpace(alias.Name) || string.IsNullOrWhiteSpace(alias.CanonicalName))
                continue;

            var normalized = IngredientMapper.Normalize(alias.Name);
            if (normalized.Length == 0) continue;

            var existing = await db.IngredientAliases
                .FirstOrDefaultAsync(a => a.NormalizedName == normalized, cancellationToken);
            if (existing is null)
            {
                db.IngredientAliases.Add(new IngredientAlias
                {
                    Name = alias.Name.Trim(),
                    NormalizedName = normalized,
                    CanonicalName = alias.CanonicalName.Trim(),
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Name = alias.Name.Trim();
                existing.CanonicalName = alias.CanonicalName.Trim();
                existing.UpdatedAt = DateTime.UtcNow;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Zaimportowano kopię zapasową: {Ingredients} produktów, {Shopping} zakupów, {Aliases} aliasów (replace={Replace}).",
            document.Ingredients.Count, document.ShoppingList.Count, document.Aliases.Count, replace);

        return new BackupImportResult(
            document.Ingredients.Count,
            document.ShoppingList.Count,
            document.Aliases.Count,
            replace);
    }

    private static int? ResolveCategory(string? name, IReadOnlyDictionary<string, int> categories)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return categories.TryGetValue(name.Trim(), out var id) ? id : null;
    }
}
