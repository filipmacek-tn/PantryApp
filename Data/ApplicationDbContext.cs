using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PantryWeb.Models;

namespace PantryWeb.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ShoppingListItem> ShoppingListItems => Set<ShoppingListItem>();
    public DbSet<IngredientAlias> IngredientAliases => Set<IngredientAlias>();
    public DbSet<RecipeCacheEntry> RecipeCache => Set<RecipeCacheEntry>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Ingredient>(entity =>
        {
            entity.Property(i => i.Name).HasMaxLength(200).IsRequired();
            entity.Property(i => i.Unit).HasMaxLength(40);
            entity.Property(i => i.Notes).HasMaxLength(1000);
            entity.HasIndex(i => i.Name);
            entity.HasIndex(i => i.ExpirationDate);
            entity.HasOne(i => i.Category)
                .WithMany(c => c.Ingredients)
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Category>(entity =>
        {
            entity.Property(c => c.Name).HasMaxLength(80).IsRequired();
            entity.Property(c => c.Color).HasMaxLength(20);
            entity.HasIndex(c => c.Name).IsUnique();
        });

        builder.Entity<ShoppingListItem>(entity =>
        {
            entity.Property(i => i.Name).HasMaxLength(200).IsRequired();
            entity.Property(i => i.Unit).HasMaxLength(40);
            entity.Property(i => i.Source).HasMaxLength(200);
            entity.HasIndex(i => i.IsChecked);
            entity.HasOne(i => i.Category)
                .WithMany(c => c.ShoppingListItems)
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<IngredientAlias>(entity =>
        {
            entity.Property(a => a.Name).HasMaxLength(200).IsRequired();
            entity.Property(a => a.NormalizedName).HasMaxLength(200).IsRequired();
            entity.Property(a => a.CanonicalName).HasMaxLength(200).IsRequired();
            entity.HasIndex(a => a.NormalizedName).IsUnique();
        });

        builder.Entity<RecipeCacheEntry>(entity =>
        {
            entity.Property(c => c.Key).HasMaxLength(200);
            entity.HasIndex(c => c.SavedAt);
        });

        builder.Entity<AppSetting>(entity =>
        {
            entity.Property(s => s.Key).HasMaxLength(100);
        });
    }
}
