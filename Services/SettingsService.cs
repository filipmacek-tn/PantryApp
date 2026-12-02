using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using PantryWeb.Data;
using PantryWeb.Models;

namespace PantryWeb.Services;

public class SettingsService(
    IDbContextFactory<ApplicationDbContext> factory,
    IDataProtectionProvider protection)
{
    public const string GroqApiKeySetting = "groq:apiKey";
    private readonly IDataProtector _protector = protection.CreateProtector("PantryWeb.Settings.v1");

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.Value)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var setting = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (setting is null)
        {
            db.AppSettings.Add(new AppSetting { Key = key, Value = value, UpdatedAt = DateTime.UtcNow });
        }
        else
        {
            setting.Value = value;
            setting.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var setting = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, cancellationToken);
        if (setting is null) return;
        db.AppSettings.Remove(setting);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string?> GetGroqApiKeyAsync(CancellationToken cancellationToken = default)
    {
        var protectedValue = await GetAsync(GroqApiKeySetting, cancellationToken);
        if (string.IsNullOrWhiteSpace(protectedValue)) return null;

        try
        {
            return _protector.Unprotect(protectedValue);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public async Task SaveGroqApiKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        var trimmed = key.Trim();
        if (trimmed.Length == 0) throw new ArgumentException("Klucz nie może być pusty.", nameof(key));
        await SetAsync(GroqApiKeySetting, _protector.Protect(trimmed), cancellationToken);
    }

    public Task RemoveGroqApiKeyAsync(CancellationToken cancellationToken = default)
        => RemoveAsync(GroqApiKeySetting, cancellationToken);

    public async Task<bool> HasGroqApiKeyAsync(CancellationToken cancellationToken = default)
        => !string.IsNullOrWhiteSpace(await GetGroqApiKeyAsync(cancellationToken));
}
