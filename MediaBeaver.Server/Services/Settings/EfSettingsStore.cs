using System.Security.Cryptography;
using MediaBeaver.Server.Data;
using MediaBeaver.Server.Data.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace MediaBeaver.Server.Services.Settings;

/// <summary>
/// Keeps settings in the database (one row). The API key is encrypted with ASP.NET Core Data Protection
/// before it is stored; on Windows the encryption keys are themselves protected with DPAPI for the current user.
/// </summary>
public sealed class EfSettingsStore(
    MediaBeaverDbContext db, IDataProtectionProvider dataProtection, ILogger<EfSettingsStore> logger) : ISettingsStore
{
    /// <summary>Data Protection purpose for the API key. Changing it would make saved keys unreadable.</summary>
    public const string ApiKeyPurpose = "MediaBeaver.Settings.ApiKey";

    private readonly IDataProtector _protector = dataProtection.CreateProtector(ApiKeyPurpose);

    public async Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        var record = await db.Settings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == SettingsRecord.SingletonId, cancellationToken);

        return record is null
            ? new SettingsSnapshot(new UserSettings(), HasApiKey: false)
            : ToSnapshot(record);
    }

    public async Task<string?> GetApiKeyAsync(CancellationToken cancellationToken = default)
    {
        var protectedKey = await db.Settings.AsNoTracking()
            .Where(s => s.Id == SettingsRecord.SingletonId)
            .Select(s => s.ProtectedApiKey)
            .SingleOrDefaultAsync(cancellationToken);
        if (protectedKey is null) return null;

        try
        {
            return _protector.Unprotect(protectedKey);
        }
        catch (CryptographicException ex)
        {
            // Happens if the encryption keys were lost (e.g. a different user or machine). The user must re-enter the key.
            logger.LogWarning(ex, "The saved API key could not be decrypted; it needs to be entered again");
            return null;
        }
    }

    public async Task<SettingsSnapshot> SaveAsync(
        UserSettings settings, string? newApiKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var record = await db.Settings.SingleOrDefaultAsync(s => s.Id == SettingsRecord.SingletonId, cancellationToken);
        if (record is null)
        {
            record = new SettingsRecord();
            db.Settings.Add(record);
        }

        record.Connection = settings.Connection;
        record.Prompt = settings.Prompt;
        record.FileSystem = settings.FileSystem;
        record.UpdatedAt = DateTimeOffset.UtcNow;
        record.ProtectedApiKey = newApiKey switch
        {
            null => record.ProtectedApiKey,
            _ when string.IsNullOrWhiteSpace(newApiKey) => null,
            _ => _protector.Protect(newApiKey.Trim()),
        };

        await db.SaveChangesAsync(cancellationToken);
        return ToSnapshot(record);
    }

    private static SettingsSnapshot ToSnapshot(SettingsRecord record) => new(
        new UserSettings { Connection = record.Connection, Prompt = record.Prompt, FileSystem = record.FileSystem },
        HasApiKey: record.ProtectedApiKey is not null);
}
