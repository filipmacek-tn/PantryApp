using System.ComponentModel.DataAnnotations;

namespace PantryWeb.Models;

public class RecipeCacheEntry
{
    [Key]
    public string Key { get; set; } = string.Empty;

    public string PayloadJson { get; set; } = string.Empty;

    public DateTime SavedAt { get; set; } = DateTime.UtcNow;
}
