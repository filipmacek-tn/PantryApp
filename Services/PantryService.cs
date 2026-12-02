using Microsoft.EntityFrameworkCore;
using PantryWeb.Data;
using PantryWeb.Models;

namespace PantryWeb.Services;

public record PantryStats(int Total, int Expired, int ExpiringSoon, int Pantry, int Fridge, int Freezer);

public class PantryService(IDbContextFactory<ApplicationDbContext> factory)
{
    public async Task<List<Ingredient>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Ingredients
            .AsNoTracking()
            .Include(i => i.Category)
            .OrderBy(i => i.ExpirationDate)
            .ThenBy(i => i.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<Ingredient?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Ingredients
            .AsNoTracking()
            .Include(i => i.Category)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
    }

    public async Task<PantryStats> GetStatsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var soon = today.AddDays(3);

        var items = await db.Ingredients
            .AsNoTracking()
            .Select(i => new { i.ExpirationDate, i.Location })
            .ToListAsync(cancellationToken);

        return new PantryStats(
            Total: items.Count,
            Expired: items.Count(i => i.ExpirationDate < today),
            ExpiringSoon: items.Count(i => i.ExpirationDate >= today && i.ExpirationDate <= soon),
            Pantry: items.Count(i => i.Location == StorageLocation.Pantry),
            Fridge: items.Count(i => i.Location == StorageLocation.Fridge),
            Freezer: items.Count(i => i.Location == StorageLocation.Freezer));
    }

    public async Task<Ingredient> SaveAsync(Ingredient input, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
            throw new InvalidOperationException("Nazwa produktu jest wymagana.");

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        Ingredient entity;

        if (input.Id == 0)
        {
            entity = new Ingredient { CreatedAt = DateTime.UtcNow };
            db.Ingredients.Add(entity);
        }
        else
        {
            entity = await db.Ingredients.FirstOrDefaultAsync(i => i.Id == input.Id, cancellationToken)
                     ?? throw new InvalidOperationException("Produkt nie istnieje.");
        }

        entity.Name = input.Name.Trim();
        entity.Location = input.Location;
        entity.Quantity = input.Quantity < 0 ? 0 : input.Quantity;
        entity.Unit = (input.Unit ?? string.Empty).Trim();
        entity.BoughtDate = input.BoughtDate;
        entity.ExpirationDate = input.ExpirationDate;
        entity.Notes = (input.Notes ?? string.Empty).Trim();
        entity.CategoryId = input.CategoryId;
        entity.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Ingredients.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (entity is null) return;
        db.Ingredients.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var items = await db.Ingredients.ToListAsync(cancellationToken);
        db.Ingredients.RemoveRange(items);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<string>> GetDistinctNamesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var names = await db.Ingredients
            .AsNoTracking()
            .Select(i => i.Name)
            .ToListAsync(cancellationToken);

        return names
            .Select(n => n.Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<List<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);
    }
}
