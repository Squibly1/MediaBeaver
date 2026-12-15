using MediaBeaver.Server.Services.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MediaBeaver.Server.Data;

public static class DatabaseServiceCollectionExtensions
{
    /// <summary>Registers the SQLite database context.</summary>
    public static IServiceCollection AddMediaBeaverDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = DatabaseOptions.GetConnectionString(configuration);
        services.AddDbContext<MediaBeaverDbContext>(options => options.UseSqlite(connectionString));
        return services;
    }

    /// <summary>
    /// Creates the database folder, applies any pending migrations, and imports settings from the old
    /// settings.json file the first time. Call once at startup, before handling requests.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MediaBeaverDbContext>();

        var dataSource = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
        if (!string.IsNullOrEmpty(dataSource) && dataSource != ":memory:")
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dataSource))!);

        await db.Database.MigrateAsync(cancellationToken);

        await scope.ServiceProvider.GetRequiredService<LegacySettingsImporter>().ImportIfNeededAsync(cancellationToken);
    }
}
