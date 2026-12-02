namespace PantryWeb.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string Color { get; set; } = "#2F6B4F";

    public ICollection<Ingredient> Ingredients { get; set; } = new List<Ingredient>();
    public ICollection<ShoppingListItem> ShoppingListItems { get; set; } = new List<ShoppingListItem>();
}
