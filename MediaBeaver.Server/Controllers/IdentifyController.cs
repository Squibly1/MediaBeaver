using System.ComponentModel.DataAnnotations;
using MediaBeaver.Server.Services.Identify;
using MediaBeaver.Server.Services.Llm;
using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

/// <summary>Identifies music files with the LLM, for step 2 on the Organise page.</summary>
[ApiController]
[Route("api/[controller]")]
public class IdentifyController(TrackIdentifier identifier, IdentifiedTrackStore store) : ControllerBase
{
    /// <param name="LibraryPath">The library folder, e.g. D:\Music.</param>
    /// <param name="RelativePaths">The ticked files in one folder, as paths from the library folder.</param>
    /// <param name="Refresh">True to send every file to the LLM again, replacing what it identified before.</param>
    public sealed record IdentifyRequest(
        [Required] string LibraryPath, [Required] IReadOnlyList<string> RelativePaths, bool Refresh = false);

    /// <param name="RelativePaths">The files to forget, as paths from the library folder.</param>
    public sealed record ForgetRequest([Required] IReadOnlyList<string> RelativePaths);

    /// <param name="Forgotten">How many of the files were remembered, and now aren't.</param>
    public sealed record ForgetResult(int Forgotten);

    /// <summary>
    /// POST api/identify: sends one prompt for one folder's files and returns what the LLM identified.
    /// The page calls this once per folder, so results appear folder by folder. Files identified before
    /// are answered from the database instead, without asking the LLM, unless Refresh is set.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<IdentifyResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Identify(IdentifyRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await identifier.IdentifyAsync(
                request.LibraryPath, request.RelativePaths, request.Refresh, cancellationToken));
        }
        catch (Exception ex) when (ex is ArgumentException or MissingApiKeyException)
        {
            return Problem(title: ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (LlmException ex)
        {
            // The LLM, not this server, failed: 502, with the reason for the page to show.
            return Problem(title: ex.Message, statusCode: StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>
    /// POST api/identify/forget: forgets what the LLM identified for the files, so the next time
    /// they're identified they're sent to the LLM again.
    /// </summary>
    [HttpPost("forget")]
    [ProducesResponseType<ForgetResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Forget(ForgetRequest request, CancellationToken cancellationToken) =>
        Ok(new ForgetResult(await store.ForgetAsync(request.RelativePaths, cancellationToken)));
}
