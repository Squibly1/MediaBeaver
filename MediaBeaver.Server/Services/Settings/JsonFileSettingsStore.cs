using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace MediaBeaver.Server.Services.Settings;

/// <summary>Where the settings file lives.</summary>
public sealed class SettingsStoreOptions
{
    public const string SectionName = "Settings";

    /// <summary>Full path of the settings file. Defaults to %LOCALAPPDATA%\MediaBeaver\settings.json.</summary>
    public string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediaBeaver", "settings.json");
}

/// <summary>
/// Keeps settings in a JSON file. The API key is encrypted with ASP.NET Core Data Protection
/// (on Windows the encryption keys are themselves protected with DPAPI for the current user),
/// so the file never holds the key in plain text.
/// </summary>
public sealed class JsonFileSettingsStore : ISettingsStore
{
    private const string ApiKeyPurpose = "MediaBeaver.Settings.ApiKey";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _filePath;
    private readonly IDataProtector _protector;
    private readonly ILogger<JsonFileSettingsStore> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public JsonFileSettingsStore(
        IOptions<SettingsStoreOptions> options, IDataProtectionProvider dataProtection, ILogger<JsonFileSettingsStore> logger)
    {
        _filePath = options.Value.FilePath;
        _protector = dataProtection.CreateProtector(ApiKeyPurpose);
        _logger = logger;
    }

    public async Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        var stored = await ReadLockedAsync(cancellationToken);
        return new SettingsSnapshot(stored.Settings, stored.ProtectedApiKey is not null);
    }

    public async Task<string?> GetApiKeyAsync(CancellationToken cancellationToken = default)
    {
        var stored = await ReadLockedAsync(cancellationToken);
        if (stored.ProtectedApiKey is null) return null;

        try
        {
            return _protector.Unprotect(stored.ProtectedApiKey);
        }
        catch (CryptographicException ex)
        {
            // Happens if the encryption keys were lost (e.g. a different user or machine). The user must re-enter the key.
            _logger.LogWarning(ex, "The saved API key could not be decrypted; it needs to be entered again");
            return null;
        }
    }

    public async Task<SettingsSnapshot> SaveAsync(
        UserSettings settings, string? newApiKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var current = await ReadAsync(cancellationToken);
            var protectedKey = newApiKey switch
            {
                null => current.ProtectedApiKey,
                _ when string.IsNullOrWhiteSpace(newApiKey) => null,
                _ => _protector.Protect(newApiKey.Trim()),
            };

            var updated = new StoredSettings(settings, protectedKey);
            await WriteAsync(updated, cancellationToken);
            return new SettingsSnapshot(updated.Settings, updated.ProtectedApiKey is not null);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<StoredSettings> ReadLockedAsync(CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            return await ReadAsync(cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<StoredSettings> ReadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath)) return StoredSettings.Default;

        try
        {
            await using var stream = File.OpenRead(_filePath);
            return await JsonSerializer.DeserializeAsync<StoredSettings>(stream, JsonOptions, cancellationToken)
                   ?? StoredSettings.Default;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Settings file {Path} is not valid JSON; using defaults", _filePath);
            return StoredSettings.Default;
        }
    }

    private async Task WriteAsync(StoredSettings stored, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_filePath))!);

        // Write to a temporary file first, then swap it in, so a crash mid-write can't leave a half-written file.
        var tempPath = _filePath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, stored, JsonOptions, cancellationToken);
        }
        File.Move(tempPath, _filePath, overwrite: true);
    }

    /// <summary>The file's shape: the settings plus the encrypted key.</summary>
    private sealed record StoredSettings(UserSettings Settings, string? ProtectedApiKey)
    {
        public static StoredSettings Default { get; } = new(new UserSettings(), null);
    }
}
