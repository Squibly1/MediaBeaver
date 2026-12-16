using MediaBeaver.Server.Services.Library;
using MediaBeaver.Server.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

/// <summary>Reads the user's music library, for step 1 on the Organise page.</summary>
[ApiController]
[Route("api/[controller]")]
public class LibraryController(ISettingsStore settingsStore) : ControllerBase
{
    /// <summary>
    /// GET api/library/files?path=D:\Music: the files in the folder and its subfolders, as relative paths.
    /// With "Show music files only" on in Settings, only files with the music file extensions are listed.
    /// </summary>
    [HttpGet("files")]
    [ProducesResponseType<LibraryListing>(StatusCodes.Status200OK)]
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
            return Ok(listing);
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
