using MediaBeaver.Server.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MediaBeaver.Server.Tests.Data;

/// <summary>
/// A real SQLite database file in a temp folder, with the app's migrations applied, deleted afterwards.
/// Using a real file (not an in-memory fake) means tests exercise the same SQL the app runs.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    public string Folder { get; } = Path.Combine(Path.GetTempPath(), "mb-db-" + Guid.NewGuid().ToString("N"));
    public string ConnectionString { get; }

    public TestDatabase()
    {
        Directory.CreateDirectory(Folder);
        ConnectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(Folder, "test.db") }.ToString();
        using var db = CreateContext();
        db.Database.Migrate();
    }

    /// <summary>A fresh context, as the app would get per request.</summary>
    public MediaBeaverDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<MediaBeaverDbContext>().UseSqlite(ConnectionString).Options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools(); // pooled connections keep the file open
        if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true);
    }
}
