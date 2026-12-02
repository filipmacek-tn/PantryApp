namespace PantryWeb.Models;

public class ShoppingListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Unit { get; set; } = string.Empty;
    public bool IsChecked { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>Optional recipe name that produced this item.</summary>
    public string Source { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string QuantityText
    {
        get
        {
            var unit = Unit.Trim();
            if (Quantity <= 0) return unit;
            return unit.Length == 0
                ? Quantity.ToString("0.##")
                : $"{Quantity.ToString("0.##")} {unit}";
        }
    }
}
