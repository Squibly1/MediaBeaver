using System.ComponentModel.DataAnnotations;
using MediaBeaver.Server.Services.Organise;
using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

/// <summary>Puts identified files into the new library, for step 3 on the Organise page.</summary>
[ApiController]
[Route("api/[controller]")]
public class OrganiseController(LibraryOrganiser organiser) : ControllerBase
{
    /// <param name="LibraryPath">The library folder the files are in, e.g. D:\Music.</param>
    /// <param name="NewLibraryPath">The folder to organise them into, e.g. D:\Sorted. Created if it doesn't exist.</param>
    /// <param name="Tracks">The ticked tracks, with what the LLM identified about each.</param>
    public sealed record OrganiseRequest(
        [Required] string LibraryPath, [Required] string NewLibraryPath, [Required] IReadOnlyList<TrackDetails> Tracks);

    /// <summary>
    /// POST api/organise: copies or moves each file into the new library and writes its tags,
    /// following the File System settings. One file failing doesn't stop the others; each file's
    /// result says where it went or why it failed.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<OrganiseResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Organise(OrganiseRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await organiser.OrganiseAsync(request.LibraryPath, request.NewLibraryPath, request.Tracks, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
