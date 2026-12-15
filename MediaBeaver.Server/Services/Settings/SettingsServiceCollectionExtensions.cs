using Microsoft.AspNetCore.DataProtection;

namespace MediaBeaver.Server.Services.Settings;

public static class SettingsServiceCollectionExtensions
{
    /// <summary>Registers the settings store, which keeps settings in the database (call AddMediaBeaverDatabase too).</summary>
    public static IServiceCollection AddSettingsStore(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDataProtection().SetApplicationName("MediaBeaver");
        services.Configure<LegacySettingsImportOptions>(configuration.GetSection(LegacySettingsImportOptions.SectionName));

        // Scoped, like the DbContext it uses: one per request.
        services.AddScoped<ISettingsStore, EfSettingsStore>();
        services.AddScoped<LegacySettingsImporter>();
        return services;
    }
}
