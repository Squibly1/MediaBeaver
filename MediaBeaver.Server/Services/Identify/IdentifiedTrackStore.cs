using MediaBeaver.Server.Data;
using MediaBeaver.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace MediaBeaver.Server.Services.Identify;

/// <summary>
/// Remembers what the LLM identified for each file, by its path from the library folder, so a file
/// is only sent to the LLM once. Forgetting a file lets it be sent again.
/// </summary>
public sealed class IdentifiedTrackStore(MediaBeaverDbContext db)
{
    /// <summary>Paths per query, well under SQLite's limit on query parameters, so a big library can be looked up.</summary>
    private const int PathsPerQuery = 500;

    /// <summary>
    /// The path as it's stored: \ between folders (as on Windows), with no separator at either end.
    /// Case is left alone, as the database compares paths ignoring case.
    /// </summary>
    public static string KeyOf(string relativePath) =>
        relativePath.Trim()
            .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .Trim(Path.DirectorySeparatorChar);

    /// <summary>
    /// The remembered tracks for whichever of the paths have one, keyed by the path as given (ignoring case).
    /// Each track's RelativePath is the path as given too, so it matches what the page sent.
    /// </summary>
    public async Task<Dictionary<string, IdentifiedTrack>> FindAsync(
        IEnumerable<string> relativePaths, CancellationToken cancellationToken = default)
    {
        // Stored key -> the path as given, both ignoring case.
        var given = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in relativePaths) given.TryAdd(KeyOf(path), path);

        var found = new Dictionary<string, IdentifiedTrack>(StringComparer.OrdinalIgnoreCase);
        foreach (var keys in given.Keys.Chunk(PathsPerQuery))
        {
            var records = await db.IdentifiedTracks.AsNoTracking()
                .Where(t => keys.Contains(t.RelativePath))
                .ToListAsync(cancellationToken);
            foreach (var record in records)
            {
                if (given.TryGetValue(record.RelativePath, out var path)) found.TryAdd(path, ToTrack(record, path));
            }
        }
        return found;
    }

    /// <summary>Remembers the tracks, replacing what was remembered for the same files before.</summary>
    /// <param name="model">The model that identified them.</param>
    public async Task SaveAsync(IEnumerable<IdentifiedTrack> tracks, string model, CancellationToken cancellationToken = default)
    {
        var byKey = new Dictionary<string, IdentifiedTrack>(StringComparer.OrdinalIgnoreCase);
        foreach (var track in tracks) byKey[KeyOf(track.RelativePath)] = track;
        if (byKey.Count == 0) return;

        var now = DateTimeOffset.UtcNow;
        foreach (var keys in byKey.Keys.Chunk(PathsPerQuery))
        {
            var existing = await db.IdentifiedTracks
                .Where(t => keys.Contains(t.RelativePath))
                .ToDictionaryAsync(t => t.RelativePath, StringComparer.OrdinalIgnoreCase, cancellationToken);
            foreach (var key in keys)
            {
                if (!existing.TryGetValue(key, out var record))
                {
                    record = new IdentifiedTrackRecord { RelativePath = key };
                    db.IdentifiedTracks.Add(record);
                }
                Fill(record, byKey[key], model, now);
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Forgets the files, so they're sent to the LLM the next time they're identified.</summary>
    /// <returns>How many files were forgotten; files that weren't remembered aren't counted.</returns>
    public async Task<int> ForgetAsync(IEnumerable<string> relativePaths, CancellationToken cancellationToken = default)
    {
        var forgotten = 0;
        foreach (var keys in relativePaths.Select(KeyOf).Distinct(StringComparer.OrdinalIgnoreCase).Chunk(PathsPerQuery))
        {
            forgotten += await db.IdentifiedTracks
                .Where(t => keys.Contains(t.RelativePath))
                .ExecuteDeleteAsync(cancellationToken);
        }
        return forgotten;
    }

    private static IdentifiedTrack ToTrack(IdentifiedTrackRecord r, string relativePath) =>
        new(relativePath, r.Title, r.Artist, r.Album, r.AlbumArtist, r.TrackNumber, r.TrackTotal,
            r.DiscNumber, r.DiscTotal, r.Year, r.Genre, r.Compilation, r.Confidence);

    private static void Fill(IdentifiedTrackRecord record, IdentifiedTrack track, string model, DateTimeOffset now)
    {
        record.Title = track.Title ?? "";
        record.Artist = track.Artist ?? "";
        record.Album = track.Album ?? "";
        record.AlbumArtist = track.AlbumArtist ?? "";
        record.TrackNumber = track.TrackNumber ?? "";
        record.TrackTotal = track.TrackTotal ?? "";
        record.DiscNumber = track.DiscNumber ?? "";
        record.DiscTotal = track.DiscTotal ?? "";
        record.Year = track.Year ?? "";
        record.Genre = track.Genre ?? "";
        record.Compilation = track.Compilation;
        record.Confidence = track.Confidence;
        record.Model = model;
        record.IdentifiedAt = now;
    }
}
