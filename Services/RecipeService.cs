using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PantryWeb.Data;
using PantryWeb.Models;

namespace PantryWeb.Services;

public sealed class MealSummary
{
    public string? IdMeal { get; set; }
    public string? StrMeal { get; set; }
    public string? StrMealThumb { get; set; }
}

public sealed class MealDetail
{
    public string IdMeal { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ThumbnailUrl { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string YoutubeUrl { get; set; } = string.Empty;
    public List<string> Ingredients { get; set; } = new();
    public List<string> Measures { get; set; } = new();
}

public sealed class RecipeMatch
{
    public string IdMeal { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ThumbnailUrl { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string Instructions { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string YoutubeUrl { get; set; } = string.Empty;
    public List<string> RequiredIngredients { get; set; } = new();
    public List<string> RequiredMeasures { get; set; } = new();
    public List<string> MatchedIngredients { get; set; } = new();
    public List<string> MissingIngredients { get; set; } = new();
    public List<string> MissingMeasures { get; set; } = new();

    public bool IsComplete => MissingIngredients.Count == 0;
    public bool IsAlmost => MissingIngredients.Count is > 0 and <= 2;
    public int TotalIngredients => RequiredIngredients.Count;

    public int CoveragePercent => RequiredIngredients.Count == 0
        ? 0
        : (int)Math.Round((double)MatchedIngredients.Count / RequiredIngredients.Count * 100.0);
}

public sealed record RecipeSearchProgress(string Phase, int Done, int Total);

public sealed class RecipeService(
    IHttpClientFactory httpClientFactory,
    IDbContextFactory<ApplicationDbContext> factory,
    IConfiguration configuration,
    ILogger<RecipeService> logger)
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromDays(7);
    private static readonly SemaphoreSlim CacheWriteLock = new(1, 1);

    private HttpClient Client => httpClientFactory.CreateClient("mealdb");

    public async Task<List<RecipeMatch>> GetMatchesAsync(
        IReadOnlyCollection<string> pantryCanonicals,
        IProgress<RecipeSearchProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var canonicals = pantryCanonicals
            .Select(c => c.Trim())
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (canonicals.Count == 0) return new List<RecipeMatch>();

        var newCacheEntries = new ConcurrentBag<(string Key, string Json)>();
        var meals = new ConcurrentDictionary<string, MealSummary>(StringComparer.OrdinalIgnoreCase);

        progress?.Report(new RecipeSearchProgress("Szukam przepisów dla Twoich składników", 0, canonicals.Count));

        var ingredientDone = 0;
        await Parallel.ForEachAsync(
            canonicals,
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellationToken },
            async (canonical, ct) =>
            {
                try
                {
                    var found = await GetMealsForIngredientAsync(canonical, newCacheEntries, ct);
                    foreach (var meal in found)
                    {
                        if (!string.IsNullOrWhiteSpace(meal.IdMeal))
                            meals[meal.IdMeal] = meal;
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Nie udało się pobrać przepisów dla składnika {Ingredient}", canonical);
                }
                finally
                {
                    var done = Interlocked.Increment(ref ingredientDone);
                    progress?.Report(new RecipeSearchProgress("Szukam przepisów dla Twoich składników", done, canonicals.Count));
                }
            });

        var maxDetails = Math.Max(20, configuration.GetValue("Recipes:MaxDetails", 180));
        var detailIds = meals.Keys.Take(maxDetails).ToList();

        progress?.Report(new RecipeSearchProgress("Sprawdzam składniki przepisów", 0, detailIds.Count));

        var normalizedCanonicals = canonicals.Select(IngredientMapper.Normalize)
            .Where(c => c.Length > 0)
            .ToList();
        var matches = new ConcurrentBag<RecipeMatch>();
        var detailDone = 0;

        await Parallel.ForEachAsync(
            detailIds,
            new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = cancellationToken },
            async (id, ct) =>
            {
                try
                {
                    var detail = await GetMealDetailAsync(id, newCacheEntries, ct);
                    if (detail is not null && detail.Ingredients.Count > 0)
                    {
                        var match = BuildMatch(detail, normalizedCanonicals);
                        if (match.TotalIngredients > 0)
                            matches.Add(match);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Nie udało się pobrać szczegółów przepisu {RecipeId}", id);
                }
                finally
                {
                    var done = Interlocked.Increment(ref detailDone);
                    progress?.Report(new RecipeSearchProgress("Sprawdzam składniki przepisów", done, detailIds.Count));
                }
            });

        await SaveCacheBatchAsync(newCacheEntries.ToList(), cancellationToken);

        progress?.Report(new RecipeSearchProgress("Gotowe", detailIds.Count, detailIds.Count));

        return matches
            .OrderBy(m => m.IsComplete ? 0 : 1)
            .ThenBy(m => m.MissingIngredients.Count)
            .ThenByDescending(m => m.CoveragePercent)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<RecipeMatch?> GetMatchAsync(
        string id,
        IReadOnlyCollection<string> pantryCanonicals,
        CancellationToken cancellationToken = default)
    {
        var detail = await GetMealDetailAsync(id, null, cancellationToken);
        if (detail is null) return null;

        var normalized = pantryCanonicals
            .Select(IngredientMapper.Normalize)
            .Where(c => c.Length > 0)
            .ToList();

        return BuildMatch(detail, normalized);
    }

    public async Task<MealDetail?> GetMealDetailAsync(string id, CancellationToken cancellationToken = default)
        => await GetMealDetailAsync(id, null, cancellationToken);

    private async Task<List<MealSummary>> GetMealsForIngredientAsync(
        string canonical,
        ConcurrentBag<(string Key, string Json)>? newCache,
        CancellationToken cancellationToken)
    {
        var key = "filter:" + IngredientMapper.Normalize(canonical);
        var json = await ReadCacheAsync(key, cancellationToken);

        if (json is null)
        {
            var url = "filter.php?i=" + Uri.EscapeDataString(canonical.Trim());
            json = await Client.GetStringAsync(url, cancellationToken);
            newCache?.Add((key, json));
        }

        var response = JsonConvert.DeserializeObject<TheMealDbFilterResponse>(json);
        return response?.Meals ?? new List<MealSummary>();
    }

    private async Task<MealDetail?> GetMealDetailAsync(
        string id,
        ConcurrentBag<(string Key, string Json)>? newCache,
        CancellationToken cancellationToken)
    {
        var key = "lookup:" + id;
        var json = await ReadCacheAsync(key, cancellationToken);

        if (json is null)
        {
            var url = "lookup.php?i=" + Uri.EscapeDataString(id);
            json = await Client.GetStringAsync(url, cancellationToken);
            newCache?.Add((key, json));
        }

        if (string.IsNullOrWhiteSpace(json)) return null;

        var root = JsonConvert.DeserializeObject<JObject>(json);
        var meals = root?["meals"] as JArray;
        var meal = meals?.FirstOrDefault() as JObject;
        return meal is null ? null : ParseDetail(meal);
    }

    private static MealDetail ParseDetail(JObject meal)
    {
        var detail = new MealDetail
        {
            IdMeal = meal["idMeal"]?.Value<string>() ?? string.Empty,
            Name = meal["strMeal"]?.Value<string>() ?? string.Empty,
            ThumbnailUrl = meal["strMealThumb"]?.Value<string>() ?? string.Empty,
            Instructions = meal["strInstructions"]?.Value<string>() ?? string.Empty,
            Category = meal["strCategory"]?.Value<string>() ?? string.Empty,
            Area = meal["strArea"]?.Value<string>() ?? string.Empty,
            Tags = meal["strTags"]?.Value<string>() ?? string.Empty,
            SourceUrl = meal["strSource"]?.Value<string>() ?? string.Empty,
            YoutubeUrl = meal["strYoutube"]?.Value<string>() ?? string.Empty
        };

        for (var i = 1; i <= 20; i++)
        {
            var ingredient = meal[$"strIngredient{i}"]?.Value<string>();
            var measure = meal[$"strMeasure{i}"]?.Value<string>();

            if (string.IsNullOrWhiteSpace(ingredient)) continue;
            if (ingredient.Any(char.IsDigit) && !ingredient.Any(char.IsLetter)) continue;

            detail.Ingredients.Add(ingredient.Trim());
            detail.Measures.Add((measure ?? string.Empty).Trim());
        }

        return detail;
    }

    private static RecipeMatch BuildMatch(MealDetail detail, IReadOnlyCollection<string> pantryCanonicals)
    {
        var match = new RecipeMatch
        {
            IdMeal = detail.IdMeal,
            Name = detail.Name,
            ThumbnailUrl = detail.ThumbnailUrl,
            Category = detail.Category,
            Area = detail.Area,
            Instructions = detail.Instructions,
            SourceUrl = detail.SourceUrl,
            YoutubeUrl = detail.YoutubeUrl
        };

        var canonicals = new HashSet<string>(pantryCanonicals, StringComparer.Ordinal);
        var canonicalSingular = new HashSet<string>(
            pantryCanonicals.Select(IngredientMapper.Singularize),
            StringComparer.Ordinal);

        for (var i = 0; i < detail.Ingredients.Count; i++)
        {
            var raw = detail.Ingredients[i];
            var (normalized, singular) = IngredientMapper.NormalizeWithSingular(raw);
            if (normalized.Length == 0) continue;

            match.RequiredIngredients.Add(raw);
            match.RequiredMeasures.Add(i < detail.Measures.Count ? detail.Measures[i] : string.Empty);

            var covered = canonicals.Contains(normalized)
                          || canonicals.Contains(singular)
                          || canonicalSingular.Contains(normalized)
                          || canonicalSingular.Contains(singular)
                          || canonicals.Any(p => p.Length >= 4 && normalized.Contains(p, StringComparison.Ordinal))
                          || canonicalSingular.Any(p => p.Length >= 4 && normalized.Contains(p, StringComparison.Ordinal));

            if (covered)
            {
                match.MatchedIngredients.Add(raw);
            }
            else
            {
                match.MissingIngredients.Add(raw);
                match.MissingMeasures.Add(i < detail.Measures.Count ? detail.Measures[i] : string.Empty);
            }
        }

        return match;
    }

    private async Task<string?> ReadCacheAsync(string key, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entry = await db.RecipeCache
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Key == key, cancellationToken);

        if (entry is null) return null;
        if (DateTime.UtcNow - entry.SavedAt > CacheTtl) return null;
        return entry.PayloadJson;
    }

    private async Task SaveCacheBatchAsync(
        IReadOnlyCollection<(string Key, string Json)> entries,
        CancellationToken cancellationToken)
    {
        if (entries.Count == 0) return;

        await CacheWriteLock.WaitAsync(cancellationToken);
        try
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var keys = entries.Select(e => e.Key).Distinct().ToList();
            var existing = await db.RecipeCache
                .Where(c => keys.Contains(c.Key))
                .ToDictionaryAsync(c => c.Key, cancellationToken);
            var added = new HashSet<string>(StringComparer.Ordinal);

            foreach (var (key, json) in entries)
            {
                if (existing.TryGetValue(key, out var row))
                {
                    row.PayloadJson = json;
                    row.SavedAt = DateTime.UtcNow;
                }
                else if (added.Add(key))
                {
                    db.RecipeCache.Add(new RecipeCacheEntry
                    {
                        Key = key,
                        PayloadJson = json,
                        SavedAt = DateTime.UtcNow
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Nie udało się zapisać pamięci podręcznej przepisów.");
        }
        finally
        {
            CacheWriteLock.Release();
        }
    }

    public async Task ClearCacheAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var rows = await db.RecipeCache.ToListAsync(cancellationToken);
        db.RecipeCache.RemoveRange(rows);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(int Entries, DateTime? Oldest)> GetCacheInfoAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var count = await db.RecipeCache.CountAsync(cancellationToken);
        var oldest = await db.RecipeCache
            .OrderBy(c => c.SavedAt)
            .Select(c => (DateTime?)c.SavedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return (count, oldest);
    }

    private sealed class TheMealDbFilterResponse
    {
        public List<MealSummary>? Meals { get; set; }
    }
}
