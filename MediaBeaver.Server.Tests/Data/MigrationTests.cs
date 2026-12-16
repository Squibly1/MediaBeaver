using MediaBeaver.Server.Data;
using MediaBeaver.Server.Services.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace MediaBeaver.Server.Tests.Data;

/// <summary>Checks that upgrading an existing database keeps the user's saved settings.</summary>
public sealed class MigrationTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "mb-mig-" + Guid.NewGuid().ToString("N"));
    private readonly string _connectionString;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public MigrationTests()
    {
        Directory.CreateDirectory(_folder);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(_folder, "old.db") }.ToString();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private MediaBeaverDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<MediaBeaverDbContext>().UseSqlite(_connectionString).Options);

    /// <summary>A database as it was at the first release, with settings saved in it.</summary>
    private static async Task CreateOriginalDatabaseAsync(MediaBeaverDbContext db)
    {
        await db.GetService<IMigrator>().MigrateAsync("InitialCreate", cancellationToken: Ct);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Settings (Id, UpdatedAt, Connection_Effort, Connection_MaxRetries, Connection_Model,
                Paths_DesiredStructure, Paths_LibraryFolder, Paths_NewLibraryFolder,
                Prompt_GroupFilesByFolder, Prompt_SystemPrompt, Prompt_UserPrompt)
            VALUES (1, 0, 'High', 4, 'claude-opus-5-5', 'Band', 'D:\Music', 'D:\Sorted', 0, 'sys', 'user')
            """, Ct);
    }

    /// <summary>Checked with SQL, not the EF model, so this keeps working as the model changes later.</summary>
    [Fact]
    public async Task RemoveNewLibraryFolder_KeepsTheLibraryFolderAsTheDefault()
    {
        await using var db = CreateContext();
        await CreateOriginalDatabaseAsync(db);

        await db.GetService<IMigrator>().MigrateAsync("RemoveNewLibraryFolder", cancellationToken: Ct);

        var folder = await db.Database
            .SqlQueryRaw<string>("SELECT Paths_DefaultLibraryFolder AS Value FROM Settings")
            .SingleAsync(Ct);
        Assert.Equal(@"D:\Music", folder);
    }

    [Fact]
    public async Task UpgradingToTheLatestVersion_KeepsTheSavedSettings()
    {
        await using var db = CreateContext();
        await CreateOriginalDatabaseAsync(db);

        await db.Database.MigrateAsync(Ct);

        db.ChangeTracker.Clear();
        var row = await db.Settings.SingleAsync(Ct);
        Assert.Equal("claude-opus-5-5", row.Connection.Model);
        Assert.Equal(4, row.Connection.MaxRetries);
        Assert.Equal("sys", row.Prompt.SystemPrompt);
        Assert.Equal("Band", row.FileSystem.NewLibraryStructure);
        // Settings added since get their defaults, not blanks
        Assert.Equal(FileSystemSettings.DefaultMusicFileExtensions, row.FileSystem.MusicFileExtensions);
        Assert.True(row.FileSystem.CopyFiles);
        Assert.True(row.FileSystem.OnlyShowMusicFiles);
    }
}
