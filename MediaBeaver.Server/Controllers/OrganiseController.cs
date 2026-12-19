using System.ComponentModel.DataAnnotations;
using MediaBeaver.Server.Services.Library;
using MediaBeaver.Server.Services.Organise;
using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

/// <summary>Puts identified files into the new library, and lists and deletes its files, for step 3 on the Organise page.</summary>
[ApiController]
[Route("api/[controller]")]
public class OrganiseController(LibraryOrganiser organiser) : ControllerBase
{
    /// <param name="LibraryPath">The library folder the files are in, e.g. D:\Music.</param>
    /// <param name="NewLibraryPath">The folder to organise them into, e.g. D:\Sorted. Created if it doesn't exist.</param>
    /// <param name="Tracks">The ticked tracks, with what the LLM identified about each.</param>
    public sealed record OrganiseRequest(
        [Required] string LibraryPath, [Required] string NewLibraryPath, [Required] IReadOnlyList<TrackDetails> Tracks);

    /// <param name="NewLibraryPath">The new library folder, e.g. D:\Sorted.</param>
    /// <param name="RelativePaths">The ticked files, as paths from the new library folder.</param>
    public sealed record DeleteRequest([Required] string NewLibraryPath, [Required] IReadOnlyList<string> RelativePaths);

    /// <param name="Files">One entry per file, saying whether it was deleted.</param>
    public sealed record DeleteResult(IReadOnlyList<DeletedFile> Files);

    /// <summary>
    /// POST api/organise: copies each file into the new library and writes its tags,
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
            return Ok(await organiser.OrganiseAsync(
                request.LibraryPath, request.NewLibraryPath, request.Tracks, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <param name="Tracks">Identified tracks, with what the LLM identified about each.</param>
    public sealed record PlanRequest([Required] IReadOnlyList<TrackDetails> Tracks);

    /// <param name="Files">Where each track would go in the new library.</param>
    public sealed record PlanResult(IReadOnlyList<PlannedFile> Files);

    /// <summary>
    /// POST api/organise/plan: where each track would go in the new library, following the file structure
    /// settings, without touching any file. The page uses it to tell which tracks are already there.
    /// </summary>
    [HttpPost("plan")]
    [ProducesResponseType<PlanResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Plan(PlanRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(new PlanResult(await organiser.PlanAsync(request.Tracks, cancellationToken)));
        }
        catch (ArgumentException ex)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// GET api/organise/files?path=D:\Sorted: the files in the new library, as relative paths, listed as
    /// the library is (only music files with "Show music files only" on). Empty if the folder doesn't exist yet.
    /// </summary>
    [HttpGet("files")]
    [ProducesResponseType<LibraryListing>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetFiles(string? path, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await organiser.ListAsync(path ?? "", cancellationToken));
        }
        catch (UnauthorizedAccessException)
        {
            return Problem(title: "The server isn't allowed to open this folder.", statusCode: StatusCodes.Status403Forbidden);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// POST api/organise/delete: deletes the files from the new library, and any folders that leaves empty.
    /// One file failing doesn't stop the others.
    /// </summary>
    [HttpPost("delete")]
    [ProducesResponseType<DeleteResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Delete(DeleteRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(new DeleteResult(await organiser.DeleteAsync(request.NewLibraryPath, request.RelativePaths, cancellationToken)));
        }
        catch (ArgumentException ex)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
