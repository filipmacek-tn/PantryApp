using PantryWeb.Models;

namespace PantryWeb.Services;

/// <summary>
/// Turns the missing ingredients of a recipe into shopping-list entries,
/// translating names back to Polish and normalising English units.
/// </summary>
public class RecipeShoppingService(
    ShoppingService shopping,
    IngredientMapper mapper)
{
    public async Task<int> AddMissingAsync(
        RecipeMatch match,
        CancellationToken cancellationToken = default)
    {
        var items = new List<ShoppingListItem>();

        for (var i = 0; i < match.MissingIngredients.Count; i++)
        {
            var canonical = match.MissingIngredients[i];
            var polish = await mapper.GetPolishNameAsync(canonical, cancellationToken);
            var measure = i < match.MissingMeasures.Count ? match.MissingMeasures[i] : string.Empty;
            var (quantity, unit) = MeasureParser.Parse(measure);

            items.Add(new ShoppingListItem
            {
                Name = polish,
                Quantity = quantity,
                Unit = PolishUnit(unit)
            });
        }

        if (items.Count == 0) return 0;

        await shopping.AddMissingAsync(items, match.Name, cancellationToken);
        return items.Count;
    }

    public async Task<string> AddOneAsync(
        string canonical,
        string measure,
        string source,
        CancellationToken cancellationToken = default)
    {
        var polish = await mapper.GetPolishNameAsync(canonical, cancellationToken);
        var (quantity, unit) = MeasureParser.Parse(measure);

        await shopping.AddAsync(new ShoppingListItem
        {
            Name = polish,
            Quantity = quantity,
            Unit = PolishUnit(unit),
            Source = source
        }, cancellationToken);

        return polish;
    }

    public static string PolishUnit(string unit)
    {
        var key = unit.Trim().ToLowerInvariant();
        return key switch
        {
            "tbsp" or "tbs" or "tablespoon" or "tablespoons" => "łyżki",
            "tsp" or "teaspoon" or "teaspoons" => "łyżeczki",
            "cup" or "cups" => "szklanki",
            "clove" or "cloves" => "ząbki",
            "pinch" or "pinches" => "szczypta",
            "can" or "cans" => "puszka",
            "slice" or "slices" => "plastry",
            "sprig" or "sprigs" => "gałązki",
            "handful" or "handfuls" => "garść",
            "packet" or "packets" => "opak.",
            "bunch" or "bunches" => "pęczek",
            _ => unit.Trim()
        };
    }
}
