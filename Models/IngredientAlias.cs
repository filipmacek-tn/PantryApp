namespace PantryWeb.Models;

public class IngredientAlias
{
    public int Id { get; set; }

    /// <summary>Original product name as typed by the user.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Normalised name used for lookups (unique).</summary>
    public string NormalizedName { get; set; } = string.Empty;

    /// <summary>TheMealDB-friendly English ingredient name.</summary>
    public string CanonicalName { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
