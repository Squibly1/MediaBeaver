using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StatusController : ControllerBase
{
    // GET api/status
    [HttpGet]
    public ActionResult<StatusResponse> Get() => new StatusResponse(
        App: "MediaBeaver",
        Message: "Backend is up and running",
        ServerTime: DateTimeOffset.Now,
        Runtime: System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);

    // POST api/status/echo   body: { "text": "hello" }
    [HttpPost("echo")]
    public ActionResult<EchoResponse> Echo(EchoRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            return BadRequest("Text is required.");

        return new EchoResponse(
            Original: request.Text,
            Reversed: new string(request.Text.Reverse().ToArray()),
            Length: request.Text.Length);
    }
}

public record StatusResponse(string App, string Message, DateTimeOffset ServerTime, string Runtime);
public record EchoRequest(string Text);
public record EchoResponse(string Original, string Reversed, int Length);
