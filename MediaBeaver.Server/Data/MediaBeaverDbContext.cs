using MediaBeaver.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace MediaBeaver.Server.Data;

/// <summary>
/// The app's SQLite database. To change the schema: edit the entities or this class, then run
///   dotnet ef migrations add &lt;Name&gt; --project MediaBeaver.Server --output-dir Data/Migrations
/// The app applies pending migrations when it starts.
/// </summary>
public sealed class MediaBeaverDbContext(DbContextOptions<MediaBeaverDbContext> options) : DbContext(options)
{
    public DbSet<SettingsRecord> Settings => Set<SettingsRecord>();
    public DbSet<IdentifiedTrackRecord> IdentifiedTracks => Set<IdentifiedTrackRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SettingsRecord>(settings =>
        {
            settings.ToTable("Settings");
            settings.Property(s => s.Id).ValueGeneratedNever();

            // Enums are stored by name ("Medium"), so the database stays readable and reordering the enum is safe.
            settings.ComplexProperty(s => s.Connection, c => c.Property(x => x.Effort).HasConversion<string>());
            settings.ComplexProperty(s => s.Prompt);
            settings.ComplexProperty(s => s.FileSystem);
        });

        modelBuilder.Entity<IdentifiedTrackRecord>(track =>
        {
            track.ToTable("IdentifiedTracks");
            track.HasKey(t => t.RelativePath);
            // Windows paths ignore case, so ACDC\Hells Bells.mp3 and acdc\hells bells.mp3 are the same file.
            track.Property(t => t.RelativePath).UseCollation("NOCASE");
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite has no native date/time-with-offset type that sorts correctly; store as ticks (UTC).
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();
    }
}
