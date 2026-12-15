namespace MediaBeaver.Server.Services.Settings;

/// <summary>What the Settings page loads: the settings, and whether an API key has been saved (not the key itself).</summary>
public sealed record SettingsSnapshot(UserSettings Settings, bool HasApiKey)
{
    /// <summary>The default settings, so the page can reset fields without keeping its own copy of them.</summary>
    public UserSettings Defaults { get; } = new();
}

/// <summary>Loads and saves the user's settings.</summary>
public interface ISettingsStore
{
    Task<SettingsSnapshot> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>The saved API key, decrypted. Null when none is saved or it can't be decrypted.</summary>
    Task<string?> GetApiKeyAsync(CancellationToken cancellationToken = default);

    /// <summary>Saves the settings.</summary>
    /// <param name="newApiKey">
    /// Null keeps the saved key; an empty or blank string removes it; anything else replaces it.
    /// </param>
    Task<SettingsSnapshot> SaveAsync(UserSettings settings, string? newApiKey, CancellationToken cancellationToken = default);
}
