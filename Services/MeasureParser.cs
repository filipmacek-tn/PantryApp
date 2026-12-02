using System.Globalization;
using System.Text.RegularExpressions;

namespace PantryWeb.Services;

public static partial class MeasureParser
{
    [GeneratedRegex(@"^\s*(?<qty>\d+\s+\d+\s*/\s*\d+|\d+\s*/\s*\d+|\d+(?:[.,]\d+)?)(?:\s*[-–]\s*\d+(?:[.,]\d+)?)?\s*(?<unit>.*)$")]
    private static partial Regex MeasureRegex();

    /// <summary>
    /// Parses TheMealDB measures such as "200g", "1 1/2 tbsp" or "2-3 cloves"
    /// into a quantity and a unit suitable for a shopping list.
    /// </summary>
    public static (double Quantity, string Unit) Parse(string? measure)
    {
        if (string.IsNullOrWhiteSpace(measure)) return (0, string.Empty);

        var text = measure.Trim().Replace('×', ' ').Trim();

        var unicodeFractionIndex = text.IndexOfAny(['½', '¼', '¾', '⅓', '⅔']);
        if (unicodeFractionIndex >= 0)
        {
            var fraction = text[unicodeFractionIndex] switch
            {
                '½' => 0.5,
                '¼' => 0.25,
                '¾' => 0.75,
                '⅓' => 1.0 / 3,
                '⅔' => 2.0 / 3,
                _ => 0
            };
            var prefix = text[..unicodeFractionIndex].Trim();
            var rest = text[(unicodeFractionIndex + 1)..].Trim();
            var whole = double.TryParse(prefix.Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var w) ? w : 0;
            return (whole + fraction, CleanUnit(rest));
        }

        var match = MeasureRegex().Match(text);
        if (!match.Success)
            return (0, CleanUnit(text));

        return (ParseQuantity(match.Groups["qty"].Value), CleanUnit(match.Groups["unit"].Value));
    }

    private static double ParseQuantity(string raw)
    {
        var text = raw.Trim().Replace(',', '.');
        if (text.Contains('/'))
        {
            var space = text.LastIndexOf(' ');
            var whole = 0.0;
            var fractionText = text;

            if (space > 0)
            {
                double.TryParse(text[..space], NumberStyles.Float, CultureInfo.InvariantCulture, out whole);
                fractionText = text[(space + 1)..];
            }

            var parts = fractionText.Split('/', StringSplitOptions.TrimEntries);
            if (parts.Length == 2
                && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var numerator)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var denominator)
                && denominator > 0)
            {
                return whole + numerator / denominator;
            }
            return whole;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var quantity)
            ? quantity
            : 0;
    }

    private static string CleanUnit(string unit)
        => unit.Trim().TrimStart('x', 'X').Trim();
}
