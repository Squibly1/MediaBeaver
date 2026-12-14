using System.Net;
using System.Text;
using System.Text.Json;

namespace MediaBeaver.Server.Tests.Llm;

/// <summary>
/// Stands in for the network: records every request the SDK sends and replies with canned responses,
/// so the Claude client can be tested offline and for free.
/// </summary>
public sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

    public List<RecordedRequest> Requests { get; } = [];

    public FakeHttpHandler Respond(HttpStatusCode status, string body)
    {
        _responses.Enqueue((status, body));
        return this;
    }

    /// <summary>Queues a successful Messages API reply containing one text block.</summary>
    public FakeHttpHandler RespondWithText(
        string text, string stopReason = "end_turn", string model = "claude-haiku-5-5", string? stopDetailsJson = null)
    {
        var body = $$"""
        {
          "id": "msg_test_123",
          "type": "message",
          "role": "assistant",
          "model": "{{model}}",
          "content": [ { "type": "text", "text": {{JsonSerializer.Serialize(text)}} } ],
          "stop_reason": "{{stopReason}}",
          "stop_sequence": null,
          "stop_details": {{stopDetailsJson ?? "null"}},
          "usage": { "input_tokens": 42, "output_tokens": 7 }
        }
        """;
        return Respond(HttpStatusCode.OK, body);
    }

    /// <summary>Queues an API error reply in the Anthropic error format.</summary>
    public FakeHttpHandler RespondWithError(HttpStatusCode status, string errorType, string message) =>
        Respond(status, $$"""{ "type": "error", "error": { "type": "{{errorType}}", "message": "{{message}}" } }""");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add(new RecordedRequest(
            request.Method,
            request.RequestUri!,
            request.Headers.ToDictionary(h => h.Key.ToLowerInvariant(), h => string.Join(",", h.Value)),
            body));

        if (_responses.Count == 0)
            throw new InvalidOperationException("FakeHttpHandler received a request but has no response queued.");

        var (status, responseBody) = _responses.Dequeue();
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(responseBody, Encoding.UTF8, "application/json"),
        };
    }
}

public sealed record RecordedRequest(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string Body)
{
    public JsonElement Json => JsonDocument.Parse(Body).RootElement;
}
