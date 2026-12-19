using System.ComponentModel.DataAnnotations;
using MediaBeaver.Server.Services.Identify;
using MediaBeaver.Server.Services.Library;
using MediaBeaver.Server.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

/// <summary>Reads the user's music library, for step 1 on the Organise page.</summary>
[ApiController]
[Route("api/[controller]")]
public class LibraryController(ISettingsStore settingsStore, IdentifiedTrackStore identifiedTracks) : ControllerBase
{
    /// <param name="Path">The library folder, as a full path.</param>
    /// <param name="Files">Sorted by folder, then by name, so each folder's files are together.</param>
    /// <param name="Truncated">True when only the first <see cref="LibraryScanner.MaxFiles"/> files are listed.</param>
    /// <param name="Identified">What the LLM identified before for any of the files, so they needn't be sent again.</param>
    public sealed record LibraryContents(
        string Path, IReadOnlyList<LibraryFile> Files, bool Truncated, IReadOnlyList<IdentifiedTrack> Identified);

    /// <param name="LibraryPath">The library folder, e.g. D:\Music.</param>
    /// <param name="RelativePaths">The ticked files, as paths from the library folder.</param>
    public sealed record DeleteRequest([Required] string LibraryPath, [Required] IReadOnlyList<string> RelativePaths);

    /// <param name="Files">One entry per file, saying whether it was deleted.</param>
    public sealed record DeleteResult(IReadOnlyList<DeletedFile> Files);

    /// <summary>
    /// POST api/library/delete: deletes the files from the library, and any folders that leaves empty. What the
    /// LLM identified for them stays remembered, so if they come back they needn't be sent again.
    /// One file failing doesn't stop the others.
    /// </summary>
    [HttpPost("delete")]
    [ProducesResponseType<DeleteResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(DeleteRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(new DeleteResult(await FolderFileDeleter.DeleteAsync(
                request.LibraryPath, "Choose a library folder first.", request.RelativePaths, cancellationToken)));
        }
        catch (ArgumentException ex)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// GET api/library/files?path=D:\Music: the files in the folder and its subfolders, as relative paths.
    /// With "Show music files only" on in Settings, only files with the music file extensions are listed.
    /// Files the LLM identified before come with what it identified.
    /// </summary>
    [HttpGet("files")]
    [ProducesResponseType<LibraryContents>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFiles(string? path, CancellationToken cancellationToken)
    {
        var fileSystem = (await settingsStore.GetAsync(cancellationToken)).Settings.FileSystem;
        var musicExtensions = fileSystem.ParseMusicFileExtensions();

        try
        {
            // Walking a big library is slow disk work, so keep it off the request thread.
            var listing = await Task.Run(
                () => LibraryScanner.Scan(path, musicExtensions, fileSystem.OnlyShowMusicFiles, cancellationToken),
                cancellationToken);
            var identified = await identifiedTracks.FindAsync(listing.Files.Select(f => f.RelativePath), cancellationToken);
            return Ok(new LibraryContents(listing.Path, listing.Files, listing.Truncated, [.. identified.Values]));
        }
        catch (DirectoryNotFoundException ex)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status404NotFound);
        }
        catch (UnauthorizedAccessException)
        {
            return Problem(title: "The server isn't allowed to open this folder.", statusCode: StatusCodes.Status403Forbidden);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
        {
            return Problem(title: ex is ArgumentException ? ex.Message : "That isn't a valid folder path.",
                statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
