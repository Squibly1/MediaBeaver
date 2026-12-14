using Microsoft.AspNetCore.DataProtection;

namespace MediaBeaver.Server.Services.Settings;

public static class SettingsServiceCollectionExtensions
{
    /// <summary>Registers the settings store (a JSON file, path from the "Settings:FilePath" setting).</summary>
    public static IServiceCollection AddSettingsStore(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDataProtection().SetApplicationName("MediaBeaver");
        services.Configure<SettingsStoreOptions>(configuration.GetSection(SettingsStoreOptions.SectionName));
        services.AddSingleton<ISettingsStore, JsonFileSettingsStore>();
        return services;
    }
}
