using Microsoft.Data.Sqlite;

namespace MediaBeaver.Server.Data;

/// <summary>Where the database lives. Override with the "ConnectionStrings:MediaBeaver" setting.</summary>
public static class DatabaseOptions
{
    public const string ConnectionStringName = "MediaBeaver";

    /// <summary>%LOCALAPPDATA%\MediaBeaver: home of the database (and, before it, the settings file).</summary>
    public static string AppDataFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MediaBeaver");

    public static string DefaultConnectionString { get; } =
        new SqliteConnectionStringBuilder { DataSource = Path.Combine(AppDataFolder, "mediabeaver.db") }.ToString();

    public static string GetConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(ConnectionStringName) is { Length: > 0 } configured
            ? configured
            : DefaultConnectionString;
}
