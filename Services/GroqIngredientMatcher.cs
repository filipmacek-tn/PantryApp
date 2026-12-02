using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PantryWeb.Data;
using PantryWeb.Models;

namespace PantryWeb.Services;

public sealed record GroqMapResult(int Mapped, string? Error = null);

/// <summary>
/// Maps Polish product names to English cooking ingredients using Groq's fast
/// inference API. Results are persisted as ingredient aliases so subsequent
/// searches are instant and work offline.
/// </summary>
public class GroqIngredientMatcher(
    IHttpClientFactory httpClientFactory,
    IDbContextFactory<ApplicationDbContext> factory,
    IngredientMapper mapper,
    SettingsService settings,
    IConfiguration configuration,
    ILogger<GroqIngredientMatcher> logger)
{
    private const string VocabularyCacheKey = "groq:vocabulary";
    private static readonly TimeSpan VocabularyTtl = TimeSpan.FromDays(7);

    private HttpClient GroqClient => httpClientFactory.CreateClient("groq");
    private HttpClient MealDbClient => httpClientFactory.CreateClient("mealdb");

    public async Task<GroqMapResult> MapNamesAsync(
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var apiKey = await settings.GetGroqApiKeyAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(apiKey))
                return new GroqMapResult(0, "Brak klucza API.");

            var list = names
                .Select(n => n.Trim())
                .Where(n => n.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (list.Count == 0) return new GroqMapResult(0);

            var vocabulary = await GetIngredientVocabularyAsync(cancellationToken);
            if (vocabulary.Count == 0)
                return new GroqMapResult(0, "Nie udało się pobrać listy składników.");

            var normalizedVocabulary = new HashSet<string>(
                vocabulary.Select(IngredientMapper.Normalize),
                StringComparer.Ordinal);

            var mapped = 0;
            foreach (var chunk in list.Chunk(40))
            {
                var parsed = await CallGroqAsync(apiKey, BuildPrompt(vocabulary, chunk), cancellationToken);
                if (parsed is null) continue;

                foreach (var property in parsed.Properties())
                {
                    var polish = property.Name.Trim();
                    var canonical = property.Value?.ToString().Trim();
                    if (polish.Length == 0 || string.IsNullOrWhiteSpace(canonical)) continue;

                    var normalized = IngredientMapper.Normalize(canonical);
                    var matchesVocabulary = normalizedVocabulary.Contains(normalized)
                                            || normalizedVocabulary.Contains(IngredientMapper.Singularize(normalized));
                    if (!matchesVocabulary) continue;

                    await mapper.SaveAliasAsync(polish, canonical, cancellationToken);
                    mapped++;
                }
            }

            return new GroqMapResult(mapped);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Mapowanie AI nie powiodło się.");
            return new GroqMapResult(0, "Mapowanie AI nie powiodło się. Użyto dopasowania offline.");
        }
    }

    public async Task<(bool Ok, string Message)> TestKeyAsync(CancellationToken cancellationToken = default)
    {
        var apiKey = await settings.GetGroqApiKeyAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey))
            return (false, "Brak zapisanego klucza.");

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "models");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            using var response = await GroqClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return (true, "Klucz działa poprawnie.");
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                return (false, "Klucz jest nieprawidłowy (401).");
            return (false, $"Groq odpowiedział {(int)response.StatusCode}.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Test klucza Groq nie powiódł się.");
            return (false, "Nie udało się połączyć z Groq.");
        }
    }

    private object BuildPrompt(IReadOnlyList<string> ingredients, IReadOnlyList<string> names)
    {
        var system = "You map Polish names of food products to English cooking ingredient names. "
                     + "Use ONLY ingredient names from the provided list. Answer with strict JSON only, no explanations.";

        var user = "Available ingredients: " + JsonConvert.SerializeObject(ingredients)
                   + "\nProducts to map: " + JsonConvert.SerializeObject(names)
                   + "\nReturn a JSON object where each key is exactly one product name and each value is the closest matching "
                   + "ingredient from the list. Omit products without a reasonable match. Return only the JSON object.";

        return new
        {
            model = configuration.GetValue("Groq:Model", "llama-3.1-8b-instant"),
            temperature = 0,
            response_format = new { type = "json_object" },
            messages = new[]
            {
                new { role = "system", content = system },
                new { role = "user", content = user }
            }
        };
    }

    private async Task<JObject?> CallGroqAsync(string apiKey, object payload, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(payload);

        using var response = await GroqClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var root = JObject.Parse(body);
        var content = root["choices"]?[0]?["message"]?["content"]?.ToString();
        return string.IsNullOrWhiteSpace(content) ? null : JObject.Parse(content);
    }

    private async Task<List<string>> GetIngredientVocabularyAsync(CancellationToken cancellationToken)
    {
        var cached = await ReadCacheAsync(VocabularyCacheKey, cancellationToken);
        if (cached is not null)
        {
            try
            {
                return JsonConvert.DeserializeObject<List<string>>(cached) ?? new List<string>();
            }
            catch (JsonException)
            {
                // Ignore malformed cache and refresh.
            }
        }

        using var response = await MealDbClient.GetAsync("list.php?i=list", cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var root = JObject.Parse(body);
        var ingredients = root["meals"]?
            .Select(m => m?["strIngredient"]?.ToString())
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();

        if (ingredients.Count > 0)
            await SaveCacheAsync(VocabularyCacheKey, JsonConvert.SerializeObject(ingredients), cancellationToken);

        return ingredients;
    }

    private async Task<string?> ReadCacheAsync(string key, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entry = await db.RecipeCache
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Key == key, cancellationToken);
        if (entry is null) return null;
        if (DateTime.UtcNow - entry.SavedAt > VocabularyTtl) return null;
        return entry.PayloadJson;
    }

    private async Task SaveCacheAsync(string key, string payload, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var entry = await db.RecipeCache.FirstOrDefaultAsync(c => c.Key == key, cancellationToken);
        if (entry is null)
        {
            db.RecipeCache.Add(new RecipeCacheEntry
            {
                Key = key,
                PayloadJson = payload,
                SavedAt = DateTime.UtcNow
            });
        }
        else
        {
            entry.PayloadJson = payload;
            entry.SavedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
    }
}
