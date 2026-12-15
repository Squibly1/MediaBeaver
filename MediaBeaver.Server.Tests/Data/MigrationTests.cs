using MediaBeaver.Server.Data;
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

    [Fact]
    public async Task RemoveNewLibraryFolder_KeepsTheLibraryFolderAsTheDefault()
    {
        await using var db = new MediaBeaverDbContext(
            new DbContextOptionsBuilder<MediaBeaverDbContext>().UseSqlite(_connectionString).Options);
        var migrator = db.GetService<IMigrator>();

        // A database as it was before this change, with settings saved in it.
        await migrator.MigrateAsync("InitialCreate", cancellationToken: Ct);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Settings (Id, UpdatedAt, Connection_Effort, Connection_MaxRetries, Connection_Model,
                Paths_DesiredStructure, Paths_LibraryFolder, Paths_NewLibraryFolder,
                Prompt_GroupFilesByFolder, Prompt_SystemPrompt, Prompt_UserPrompt)
            VALUES (1, 0, 'Medium', 2, 'claude-haiku-5-5', 'Band', 'D:\Music', 'D:\Sorted', 1, 'sys', 'user')
            """, Ct);

        await migrator.MigrateAsync(cancellationToken: Ct);

        db.ChangeTracker.Clear();
        var row = await db.Settings.SingleAsync(Ct);
        Assert.Equal(@"D:\Music", row.Paths.DefaultLibraryFolder);
        Assert.Equal("sys", row.Prompt.SystemPrompt);
    }
}
