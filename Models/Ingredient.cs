namespace PantryWeb.Models;

public class Ingredient
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public StorageLocation Location { get; set; } = StorageLocation.Pantry;
    public double Quantity { get; set; }
    public string Unit { get; set; } = string.Empty;
    public DateOnly BoughtDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public DateOnly ExpirationDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));
    public string Notes { get; set; } = string.Empty;

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int DaysLeft => ExpirationDate.DayNumber - DateOnly.FromDateTime(DateTime.Today).DayNumber;

    public bool IsExpired => DaysLeft < 0;

    public string QuantityText
    {
        get
        {
            var unit = Unit.Trim();
            if (Quantity <= 0 && unit.Length == 0) return "—";
            if (Quantity <= 0) return unit;
            return unit.Length == 0
                ? Quantity.ToString("0.##")
                : $"{Quantity.ToString("0.##")} {unit}";
        }
    }
}
