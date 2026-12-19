using System.Text.Json.Serialization;
using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Settings;

namespace MediaBeaver.Server.Services.Identify;

/// <summary>
/// One track as the LLM must return it. The names (spaces and all) are the output format the
/// LLM is held to, so they appear in the JSON Schema sent with every request.
/// </summary>
public sealed record LlmTrack(
    [property: JsonPropertyName("File path")] string FilePath,
    [property: JsonPropertyName("Title")] string Title,
    [property: JsonPropertyName("Artist")] string Artist,
    [property: JsonPropertyName("Album")] string Album,
    [property: JsonPropertyName("Album Artist")] string AlbumArtist,
    [property: JsonPropertyName("Track number")] string TrackNumber,
    [property: JsonPropertyName("Track total")] string TrackTotal,
    [property: JsonPropertyName("Disc number")] string DiscNumber,
    [property: JsonPropertyName("Disc total")] string DiscTotal,
    [property: JsonPropertyName("Year/Date")] string Year,
    [property: JsonPropertyName("Genre")] string Genre,
    [property: JsonPropertyName("Compilation")] bool Compilation,
    [property: JsonPropertyName("Confidence")] double Confidence);

/// <summary>The LLM's whole reply: one entry per file path it was sent.</summary>
public sealed record LlmTrackList([property: JsonPropertyName("tracks")] IReadOnlyList<LlmTrack> Tracks);

/// <summary>A file the LLM identified, as the Organise page shows it.</summary>
/// <param name="RelativePath">The file's path from the library folder, as the page sent it.</param>
/// <param name="Compilation">True if the album is a compilation of different artists (album artist "Various Artists").</param>
/// <param name="Confidence">0 to 1: how likely every field is right.</param>
public sealed record IdentifiedTrack(
    string RelativePath,
    string Title,
    string Artist,
    string Album,
    string AlbumArtist,
    string TrackNumber,
    string TrackTotal,
    string DiscNumber,
    string DiscTotal,
    string Year,
    string Genre,
    bool Compilation,
    double Confidence);

/// <param name="Model">The model that identified the files.</param>
/// <param name="Tracks">One entry for each file the LLM returned.</param>
/// <param name="Unidentified">Files sent that the LLM left out of its reply, by relative path.</param>
public sealed record IdentifyResult(string Model, IReadOnlyList<IdentifiedTrack> Tracks, IReadOnlyList<string> Unidentified);

/// <summary>Thrown when there's no API key saved in Settings, so nothing can be sent.</summary>
public sealed class MissingApiKeyException() : Exception("Add your API key on the Settings page before identifying files.");

/// <summary>
/// Identifies music files from their paths by asking the LLM, using the prompts, model and
/// connection saved on the Settings page. What the LLM identifies is remembered, so each file is only
/// sent once: after that it's answered from the database, until it's forgotten.
/// </summary>
public sealed class TrackIdentifier(ILlmClient llm, ISettingsStore settingsStore, IdentifiedTrackStore store)
{
    /// <summary>More than this many files in one request is almost certainly a mistake, and the reply would get cut off.</summary>
    public const int MaxFilesPerRequest = 500;

    /// <summary>
    /// Sends one prompt for a folder's files. Every file must be in the same folder, so each folder
    /// gets its own prompt: files that share a folder usually share an album, which helps the LLM.
    /// </summary>
    /// <param name="libraryPath">The library folder chosen on the Organise page.</param>
    /// <param name="relativePaths">The chosen files, as paths from the library folder.</param>
    /// <param name="refresh">True to send every file to the LLM, replacing what it identified for them before.</param>
    /// <exception cref="ArgumentException">The paths are missing, outside the library, or in more than one folder.</exception>
    /// <exception cref="MissingApiKeyException">No API key is saved, and some of the files aren't remembered.</exception>
    /// <exception cref="LlmException">The LLM request failed or its reply couldn't be read.</exception>
    public async Task<IdentifyResult> IdentifyAsync(
        string libraryPath, IReadOnlyList<string> relativePaths, bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        var paths = ResolvePaths(libraryPath, relativePaths);
        var settings = (await settingsStore.GetAsync(cancellationToken)).Settings;
        // Always the model chosen in Settings: it can only be changed there.
        var chosenModel = settings.Connection.Model;

        // Files identified before are answered from the database; only the rest go to the LLM. A refresh sends them all.
        var remembered = new List<IdentifiedTrack>();
        var found = refresh ? new Dictionary<string, IdentifiedTrack>() : await store.FindAsync(paths.Keys, cancellationToken);
        foreach (var (key, track) in found)
        {
            remembered.Add(track with { RelativePath = paths[key] });
            paths.Remove(key);
        }
        if (paths.Count == 0) return new IdentifyResult(chosenModel, remembered, []);

        var apiKey = await settingsStore.GetApiKeyAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(apiKey)) throw new MissingApiKeyException();

        var request = new LlmRequest
        {
            SystemPrompt = settings.Prompt.SystemPrompt,
            Messages = [LlmMessage.User(BuildUserPrompt(settings.Prompt.UserPrompt, paths.Keys))],
            Model = chosenModel,
            ReasoningEffort = settings.Connection.Effort,
            Connection = new LlmConnection(apiKey, settings.Connection.MaxRetries),
        };
        var reply = await llm.CompleteJsonAsync<LlmTrackList>(request, cancellationToken);

        var result = MatchReply(reply, paths, chosenModel);
        await store.SaveAsync(result.Tracks, chosenModel, cancellationToken);
        return result with { Tracks = [.. remembered, .. result.Tracks] };
    }

    /// <summary>
    /// Puts the file paths into the user prompt, one per line, where its placeholder is. A prompt
    /// without the placeholder gets the paths at the end, so they're never left out.
    /// </summary>
    public static string BuildUserPrompt(string userPrompt, IEnumerable<string> filePaths)
    {
        var paths = string.Join('\n', filePaths);
        return userPrompt.Contains(PromptSettings.FilePathsPlaceholder, StringComparison.Ordinal)
            ? userPrompt.Replace(PromptSettings.FilePathsPlaceholder, "\n" + paths, StringComparison.Ordinal)
            : $"{userPrompt}\n{paths}";
    }

    /// <summary>
    /// Checks the paths and returns each one tidied up (what the LLM is sent, e.g. ACDC\Back In Black\Hells Bells.mp3)
    /// mapped to the path as the page sent it. Only paths from the library folder are sent, never the
    /// folders above it, which can hold personal details such as a Windows user name.
    /// </summary>
    private static Dictionary<string, string> ResolvePaths(string libraryPath, IReadOnlyList<string> relativePaths)
    {
        if (string.IsNullOrWhiteSpace(libraryPath) || !Path.IsPathFullyQualified(libraryPath))
            throw new ArgumentException("Choose a library folder first.");
        if (relativePaths.Count == 0)
            throw new ArgumentException("Tick at least one file to identify.");
        if (relativePaths.Count > MaxFilesPerRequest)
            throw new ArgumentException($"Identify at most {MaxFilesPerRequest} files from one folder at a time.");

        var library = Path.TrimEndingDirectorySeparator(Path.GetFullPath(libraryPath)) + Path.DirectorySeparatorChar;
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? folder = null;

        foreach (var relativePath in relativePaths)
        {
            if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
                throw new ArgumentException($"'{relativePath}' isn't a path inside the library.");

            var fullPath = Path.GetFullPath(Path.Combine(library, relativePath));
            if (!fullPath.StartsWith(library, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"'{relativePath}' isn't a path inside the library.");

            var fileFolder = Path.GetDirectoryName(fullPath);
            folder ??= fileFolder;
            if (!string.Equals(folder, fileFolder, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Send one folder's files at a time, so each folder gets its own prompt.");

            paths.TryAdd(Path.GetRelativePath(library, fullPath), relativePath);
        }

        return paths;
    }

    /// <summary>
    /// Pairs each track in the reply with the file it's for, by the path the LLM copied back.
    /// Tracks for paths that weren't sent are dropped; files the LLM left out are listed as unidentified.
    /// </summary>
    private static IdentifyResult MatchReply(LlmTrackList reply, Dictionary<string, string> paths, string model)
    {
        var tracks = new List<IdentifiedTrack>();
        var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var track in reply.Tracks)
        {
            var path = track.FilePath.Trim()
                .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
                .TrimStart(Path.DirectorySeparatorChar);
            if (!paths.TryGetValue(path, out var relativePath) || !matched.Add(path)) continue;

            tracks.Add(new IdentifiedTrack(
                relativePath,
                track.Title,
                track.Artist,
                track.Album,
                track.AlbumArtist,
                track.TrackNumber,
                track.TrackTotal,
                track.DiscNumber,
                track.DiscTotal,
                track.Year,
                track.Genre,
                track.Compilation,
                Math.Clamp(track.Confidence, 0, 1)));
        }

        var unidentified = paths.Where(p => !matched.Contains(p.Key)).Select(p => p.Value).ToList();
        return new IdentifyResult(model, tracks, unidentified);
    }
}
