using Microsoft.EntityFrameworkCore;
using PantryWeb.Models;

namespace PantryWeb.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(ApplicationDbContext db, CancellationToken cancellationToken = default)
    {
        if (!await db.Categories.AnyAsync(cancellationToken))
        {
            db.Categories.AddRange(
                new Category { Name = "Produkty", SortOrder = 10, Color = "#2F6B4F" },
                new Category { Name = "Nabiał", SortOrder = 20, Color = "#4C7FA8" },
                new Category { Name = "Mięso i ryby", SortOrder = 30, Color = "#B4553F" },
                new Category { Name = "Warzywa", SortOrder = 40, Color = "#5C8A3A" },
                new Category { Name = "Owoce", SortOrder = 50, Color = "#C98A2E" },
                new Category { Name = "Pieczywo", SortOrder = 60, Color = "#9A6B3F" },
                new Category { Name = "Przyprawy", SortOrder = 70, Color = "#8A5A9E" },
                new Category { Name = "Mrożonki", SortOrder = 80, Color = "#5D7FA3" },
                new Category { Name = "Napoje", SortOrder = 90, Color = "#3E8C8C" },
                new Category { Name = "Inne", SortOrder = 100, Color = "#7A7A72" });

            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
