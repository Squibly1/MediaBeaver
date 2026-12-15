using MediaBeaver.Server.Services.Folders;
using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

/// <summary>Browses folders on the server, for the folder picker on the Organise page.</summary>
[ApiController]
[Route("api/[controller]")]
public class FoldersController : ControllerBase
{
    /// <summary>
    /// GET api/folders?path=D:\Music: the subfolders of a folder. Leave out the path for the top level
    /// (well-known folders and drives).
    /// </summary>
    [HttpGet]
    [ProducesResponseType<FolderListing>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Get(string? path)
    {
        try
        {
            return Ok(FolderBrowser.List(path));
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
