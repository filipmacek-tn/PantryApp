using Microsoft.EntityFrameworkCore;
using PantryWeb.Data;
using PantryWeb.Models;

namespace PantryWeb.Services;

public class ShoppingService(IDbContextFactory<ApplicationDbContext> factory)
{
    public async Task<List<ShoppingListItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.ShoppingListItems
            .AsNoTracking()
            .Include(i => i.Category)
            .OrderBy(i => i.IsChecked)
            .ThenBy(i => i.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<ShoppingListItem> AddAsync(ShoppingListItem item, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
            throw new InvalidOperationException("Nazwa produktu jest wymagana.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        // Avoid duplicate open entries with the same name and unit.
        var existing = await db.ShoppingListItems.FirstOrDefaultAsync(i =>
            !i.IsChecked &&
            i.Name.ToLower() == item.Name.Trim().ToLower() &&
            i.Unit.ToLower() == item.Unit.Trim().ToLower(), cancellationToken);

        if (existing is not null)
        {
            existing.Quantity += item.Quantity;
            await db.SaveChangesAsync(cancellationToken);
            return existing;
        }

        item.Name = item.Name.Trim();
        item.Unit = item.Unit.Trim();
        item.CreatedAt = DateTime.UtcNow;
        db.ShoppingListItems.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        return item;
    }

    public async Task AddMissingAsync(IEnumerable<ShoppingListItem> items, string source, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);

        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Name)) continue;
            var name = item.Name.Trim();
            var unit = item.Unit.Trim();
            var existing = await db.ShoppingListItems.FirstOrDefaultAsync(i =>
                !i.IsChecked &&
                i.Name.ToLower() == name.ToLower() &&
                i.Unit.ToLower() == unit.ToLower(), cancellationToken);

            if (existing is not null)
            {
                existing.Quantity += item.Quantity;
            }
            else
            {
                db.ShoppingListItems.Add(new ShoppingListItem
                {
                    Name = name,
                    Quantity = item.Quantity,
                    Unit = unit,
                    IsChecked = false,
                    Source = source,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task SetCheckedAsync(int id, bool isChecked, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var item = await db.ShoppingListItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (item is null) return;
        item.IsChecked = isChecked;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var item = await db.ShoppingListItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (item is null) return;
        db.ShoppingListItems.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearCheckedAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var items = await db.ShoppingListItems.Where(i => i.IsChecked).ToListAsync(cancellationToken);
        db.ShoppingListItems.RemoveRange(items);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var items = await db.ShoppingListItems.ToListAsync(cancellationToken);
        db.ShoppingListItems.RemoveRange(items);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Automatycznie przenosi kupiony produkt do spiżarni z wartościami domyślnymi.
    /// Używa: spiżarnia, data zakupu = dzisiaj, ważność = +7 dni, kategoria z listy zakupów.
    /// Zwraca utworzony Ingredient.
    /// </summary>
    public async Task<Ingredient> AutoMoveToPantryAsync(int shoppingItemId, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var item = await db.ShoppingListItems.FirstOrDefaultAsync(i => i.Id == shoppingItemId, cancellationToken)
                   ?? throw new InvalidOperationException("Pozycja listy zakupów nie istnieje.");

        var ingredient = new Ingredient
        {
            Name = item.Name.Trim(),
            Quantity = item.Quantity,
            Unit = item.Unit.Trim(),
            Location = StorageLocation.Pantry,
            BoughtDate = DateOnly.FromDateTime(DateTime.Today),
            ExpirationDate = DateOnly.FromDateTime(DateTime.Today.AddDays(7)),
            CategoryId = item.CategoryId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.Ingredients.Add(ingredient);
        db.ShoppingListItems.Remove(item);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ingredient;
    }

    public async Task<Ingredient> MoveToPantryAsync(
        int shoppingItemId,
        StorageLocation location,
        DateOnly expirationDate,
        int? categoryId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var item = await db.ShoppingListItems.FirstOrDefaultAsync(i => i.Id == shoppingItemId, cancellationToken)
                   ?? throw new InvalidOperationException("Pozycja listy zakupów nie istnieje.");

        var ingredient = new Ingredient
        {
            Name = item.Name.Trim(),
            Quantity = item.Quantity,
            Unit = item.Unit.Trim(),
            Location = location,
            BoughtDate = DateOnly.FromDateTime(DateTime.Today),
            ExpirationDate = expirationDate,
            CategoryId = categoryId ?? item.CategoryId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.Ingredients.Add(ingredient);
        db.ShoppingListItems.Remove(item);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ingredient;
    }
}
