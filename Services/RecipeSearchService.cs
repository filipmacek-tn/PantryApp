using PantryWeb.Models;

namespace PantryWeb.Services;

public sealed record RecipeSearchOutcome(
    IReadOnlyList<RecipeMatch> Matches,
    string StatusText,
    string MappingMode,
    bool HasApiKey,
    int PantryItemCount,
    int CanonicalCount,
    IReadOnlyList<string> UnmappedNames);

public class RecipeSearchService(
    PantryService pantry,
    IngredientMapper mapper,
    GroqIngredientMatcher groq,
    RecipeService recipes,
    SettingsService settings,
    ILogger<RecipeSearchService> logger)
{
    public async Task<RecipeSearchOutcome> SearchAsync(
        IProgress<RecipeSearchProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var ingredients = await pantry.GetAllAsync(cancellationToken);
        var names = ingredients
            .Select(i => i.Name.Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0)
        {
            return new RecipeSearchOutcome(
                Array.Empty<RecipeMatch>(),
                "Dodaj produkty do spiżarni, aby zobaczyć dopasowane przepisy.",
                "offline", false, 0, 0, Array.Empty<string>());
        }

        var hasApiKey = await settings.HasGroqApiKeyAsync(cancellationToken);
        var aliased = await mapper.GetAliasedNamesAsync(cancellationToken);
        var unresolved = names
            .Where(n => !aliased.Contains(IngredientMapper.Normalize(n)))
            .ToList();

        if (hasApiKey && unresolved.Count > 0)
        {
            progress?.Report(new RecipeSearchProgress("Dopasowuję nazwy produktów (AI)", 0, unresolved.Count));
            var result = await groq.MapNamesAsync(unresolved, cancellationToken);
            if (result.Error is not null)
                logger.LogInformation("Mapowanie AI: {Message}", result.Error);
        }

        var mapping = await mapper.GetCanonicalMappingAsync(names, cancellationToken);
        var canonicals = mapping.Values
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var unmapped = names
            .Where(n => !mapping.ContainsKey(n))
            .ToList();

        if (canonicals.Count == 0)
        {
            return new RecipeSearchOutcome(
                Array.Empty<RecipeMatch>(),
                "Nie rozpoznano żadnego składnika. Dostosuj mapowanie, aby lepiej dopasować przepisy.",
                hasApiKey ? "AI (Groq)" : "offline", hasApiKey, names.Count, 0, unmapped);
        }

        var matches = await recipes.GetMatchesAsync(canonicals, progress, cancellationToken);
        var complete = matches.Count(m => m.IsComplete);
        var almost = matches.Count(m => m.IsAlmost);

        var status = matches.Count == 0
            ? "Nie znaleziono przepisów dla Twoich składników."
            : $"{complete} gotowych · {almost} prawie gotowych";

        return new RecipeSearchOutcome(
            matches,
            status,
            hasApiKey ? "AI (Groq)" : "offline",
            hasApiKey,
            names.Count,
            canonicals.Count,
            unmapped);
    }

    public async Task<(RecipeMatch? Match, IReadOnlyList<string> PantryCanonicals)> GetRecipeAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        var names = await pantry.GetDistinctNamesAsync(cancellationToken);
        var mapping = await mapper.GetCanonicalMappingAsync(names, cancellationToken);
        var canonicals = mapping.Values
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var match = await recipes.GetMatchAsync(id, canonicals, cancellationToken);
        return (match, canonicals);
    }
}
