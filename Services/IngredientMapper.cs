using System.Reflection;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Newtonsoft.Json;
using PantryWeb.Data;
using PantryWeb.Models;

namespace PantryWeb.Services;

public class IngredientMapper(
    IDbContextFactory<ApplicationDbContext> factory,
    IMemoryCache cache)
{
    private const string DictionaryResource = "PantryWeb.Resources.ingredient_map.json";
    private const string SnapshotCacheKey = "ingredient-mapper:snapshot";
    private static readonly Lazy<Dictionary<string, string>> Dictionary = new(LoadDictionary, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly SemaphoreSlim SnapshotLock = new(1, 1);

    public sealed record MappingSnapshot(
        Dictionary<string, string> Aliases,
        Dictionary<string, string> Reverse,
        Dictionary<string, string> CanonicalNames);

    /// <summary>
    /// Returns the canonical (English, TheMealDB-friendly) ingredient name for a
    /// Polish product name, or null when no match can be made.
    /// </summary>
    public async Task<string?> GetCanonicalAsync(string name, CancellationToken cancellationToken = default)
    {
        var norm = Normalize(name);
        if (string.IsNullOrEmpty(norm)) return null;

        var snapshot = await GetSnapshotAsync(cancellationToken);

        if (snapshot.Aliases.TryGetValue(norm, out var alias) && !string.IsNullOrWhiteSpace(alias))
            return alias;

        if (Dictionary.Value.TryGetValue(norm, out var direct))
            return direct;

        if (snapshot.CanonicalNames.TryGetValue(norm, out var selfCanonical))
            return selfCanonical;

        return FindBestFuzzyMatch(norm, Dictionary.Value, snapshot.CanonicalNames);
    }

    public async Task<Dictionary<string, string>> GetCanonicalMappingAsync(
        IEnumerable<string> names,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            var canonical = await GetCanonicalAsync(name, cancellationToken);
            if (canonical is not null)
                result[name] = canonical;
        }
        return result;
    }

    /// <summary>
    /// Returns a Polish display name for a canonical (English) ingredient, falling
    /// back to the canonical name itself when no Polish term is known.
    /// </summary>
    public async Task<string> GetPolishNameAsync(string canonical, CancellationToken cancellationToken = default)
    {
        var snapshot = await GetSnapshotAsync(cancellationToken);
        var key = Normalize(canonical);
        if (snapshot.Reverse.TryGetValue(key, out var polish) && !string.IsNullOrWhiteSpace(polish))
            return polish;
        return canonical;
    }

    public async Task SaveAliasAsync(string name, string canonical, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(canonical)) return;

        var normalized = Normalize(name);
        if (normalized.Length == 0) return;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.IngredientAliases
            .FirstOrDefaultAsync(a => a.NormalizedName == normalized, cancellationToken);

        if (existing is null)
        {
            db.IngredientAliases.Add(new IngredientAlias
            {
                Name = name.Trim(),
                NormalizedName = normalized,
                CanonicalName = canonical.Trim(),
                UpdatedAt = DateTime.UtcNow
            });
        }
        else
        {
            existing.Name = name.Trim();
            existing.CanonicalName = canonical.Trim();
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        cache.Remove(SnapshotCacheKey);
    }

    public async Task DeleteAliasAsync(string name, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(name);
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var existing = await db.IngredientAliases
            .FirstOrDefaultAsync(a => a.NormalizedName == normalized, cancellationToken);
        if (existing is null) return;
        db.IngredientAliases.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);
        cache.Remove(SnapshotCacheKey);
    }

    public async Task<List<IngredientAlias>> GetAliasRowsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.IngredientAliases
            .AsNoTracking()
            .OrderBy(a => a.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<HashSet<string>> GetAliasedNamesAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = await GetSnapshotAsync(cancellationToken);
        return new HashSet<string>(snapshot.Aliases.Keys, StringComparer.Ordinal);
    }

    public async Task<string?> GetSuggestionAsync(string name, CancellationToken cancellationToken = default)
    {
        var canonical = await GetCanonicalAsync(name, cancellationToken);
        if (string.IsNullOrWhiteSpace(canonical)) return null;
        if (string.Equals(canonical.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return canonical;
    }

    private async Task<MappingSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(SnapshotCacheKey, out MappingSnapshot? cached) && cached is not null)
            return cached;

        await SnapshotLock.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue(SnapshotCacheKey, out cached) && cached is not null)
                return cached;

            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            var rows = await db.IngredientAliases.AsNoTracking().ToListAsync(cancellationToken);

            var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                var key = row.NormalizedName.Length > 0 ? row.NormalizedName : Normalize(row.Name);
                if (key.Length > 0)
                    aliases[key] = row.CanonicalName.Trim();
            }

            var reverse = new Dictionary<string, string>(StringComparer.Ordinal);
            // User aliases take priority for display names.
            foreach (var row in rows)
            {
                var canonical = Normalize(row.CanonicalName);
                if (canonical.Length > 0 && !reverse.ContainsKey(canonical))
                    reverse[canonical] = row.Name.Trim();
            }
            foreach (var kv in Dictionary.Value)
            {
                var canonical = Normalize(kv.Value);
                if (canonical.Length > 0 && !reverse.ContainsKey(canonical))
                    reverse[canonical] = kv.Key;
            }

            var canonicalNames = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in Dictionary.Value)
            {
                var canonical = Normalize(kv.Value);
                if (canonical.Length > 0 && !canonicalNames.ContainsKey(canonical))
                    canonicalNames[canonical] = kv.Value.Trim();
            }
            foreach (var row in rows)
            {
                var canonical = Normalize(row.CanonicalName);
                if (canonical.Length > 0 && !canonicalNames.ContainsKey(canonical))
                    canonicalNames[canonical] = row.CanonicalName.Trim();
            }

            var snapshot = new MappingSnapshot(aliases, reverse, canonicalNames);
            cache.Set(SnapshotCacheKey, snapshot, TimeSpan.FromMinutes(30));
            return snapshot;
        }
        finally
        {
            SnapshotLock.Release();
        }
    }

    /// <summary>
    /// Lowercases, trims and strips Polish diacritics; also drops leading
    /// percentage qualifiers such as "2% mleko".
    /// </summary>
    public static string Normalize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var text = input.ToLowerInvariant().Trim();

        var open = text.IndexOf('(');
        if (open >= 0)
        {
            var close = text.IndexOf(')', open);
            text = (close >= 0 ? text.Remove(open, close - open + 1) : text.Remove(open)).Trim();
        }

        var marker = text.IndexOf('%');
        if (marker >= 0 && marker <= 4)
        {
            var end = marker + 1;
            while (end < text.Length && text[end] == ' ') end++;
            text = text[end..];
        }

        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            sb.Append(c switch
            {
                'ą' => 'a', 'ć' => 'c', 'ę' => 'e', 'ł' => 'l',
                'ń' => 'n', 'ó' => 'o', 'ś' => 's', 'ź' => 'z', 'ż' => 'z',
                _ => c
            });
        }
        return sb.ToString().Trim();
    }

    /// <summary>
    /// Reduces an English word to a singular form so that "eggs" matches "egg",
    /// "tomatoes" matches "tomato", etc.
    /// </summary>
    public static string Singularize(string word)
    {
        if (string.IsNullOrEmpty(word)) return word;

        if (word.EndsWith("ss", StringComparison.Ordinal)) return word;
        if (word.EndsWith("us", StringComparison.Ordinal)) return word;
        if (word.EndsWith("is", StringComparison.Ordinal)) return word;
        if (word.EndsWith("ies", StringComparison.Ordinal) && word.Length > 4)
            return word[..^3] + "y";
        if (word.EndsWith("oes", StringComparison.Ordinal) && word.Length > 4)
            return word[..^2];
        if (word.EndsWith("s", StringComparison.Ordinal) && word.Length > 3)
            return word[..^1];
        return word;
    }

    public static (string Normal, string Singular) NormalizeWithSingular(string input)
    {
        var norm = Normalize(input);
        return (norm, Singularize(norm));
    }

    private static string? FindBestFuzzyMatch(
        string normalizedName,
        Dictionary<string, string> dictionary,
        Dictionary<string, string> canonicalNames)
    {
        string? bestValue = null;
        var bestLength = 0;

        void Consider(string needle, string result)
        {
            if (needle.Length < 4) return;

            var isMatch = normalizedName.Contains(needle, StringComparison.Ordinal);
            if (!isMatch && normalizedName.Length >= needle.Length)
            {
                foreach (var word in normalizedName.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (word == needle)
                    {
                        isMatch = true;
                        break;
                    }
                }
            }

            if (isMatch && needle.Length > bestLength)
            {
                bestValue = result;
                bestLength = needle.Length;
            }
        }

        foreach (var kv in dictionary)
            Consider(kv.Key, kv.Value);

        foreach (var kv in canonicalNames)
            Consider(kv.Key, kv.Value);

        return bestValue;
    }

    private static Dictionary<string, string> LoadDictionary()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream(DictionaryResource);
            if (stream is null)
            {
                return result;
            }

            using var reader = new StreamReader(stream, Encoding.UTF8);
            var raw = JsonConvert.DeserializeObject<Dictionary<string, string>>(reader.ReadToEnd());
            if (raw is null) return result;

            foreach (var kv in raw)
            {
                var key = Normalize(kv.Key);
                if (key.Length > 0)
                    result[key] = kv.Value.Trim();
            }
        }
        catch (Exception ex)
        {
            // The dictionary is an optimisation; matching degrades gracefully without it.
            Console.Error.WriteLine($"Nie udało się wczytać słownika składników: {ex.Message}");
        }
        return result;
    }
}
