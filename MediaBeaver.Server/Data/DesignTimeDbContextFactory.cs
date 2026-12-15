using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MediaBeaver.Server.Data;

/// <summary>Used only by the `dotnet ef` tools to create migrations, without starting the web app.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MediaBeaverDbContext>
{
    public MediaBeaverDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MediaBeaverDbContext>()
            .UseSqlite(DatabaseOptions.DefaultConnectionString)
            .Options);
}
