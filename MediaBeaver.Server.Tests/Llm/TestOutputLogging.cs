using System.Diagnostics;
using System.Text;
using MediaBeaver.Server.Services.Llm;
using Microsoft.Extensions.Logging;

namespace MediaBeaver.Server.Tests.Llm;

/// <summary>
/// Wraps an <see cref="ILlmClient"/> and writes every request and reply to the xUnit test output,
/// so you can see exactly what came back from the provider.
/// </summary>
public sealed class LoggingLlmClient(ILlmClient inner, ITestOutputHelper output) : ILlmClient
{
    public string ProviderName => inner.ProviderName;

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken = default)
    {
        output.WriteLine(DescribeRequest(request));

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await inner.CompleteAsync(request, cancellationToken);
            output.WriteLine(DescribeResponse(response, stopwatch.Elapsed));
            return response;
        }
        catch (LlmException ex)
        {
            output.WriteLine(
                $"""
                ---- {ProviderName} error after {stopwatch.Elapsed.TotalSeconds:F1}s ----
                Kind:       {ex.Kind} (transient: {ex.IsTransient})
                Status:     {ex.StatusCode?.ToString() ?? "-"}
                Message:    {ex.Message}
                """);
            throw;
        }
    }

    private string DescribeRequest(LlmRequest request)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"==== {ProviderName} request ====");
        if (request.Model is not null) sb.AppendLine($"Model:      {request.Model}");
        if (request.ReasoningEffort is not null) sb.AppendLine($"Effort:     {request.ReasoningEffort}");
        if (request.MaxOutputTokens is not null) sb.AppendLine($"Max tokens: {request.MaxOutputTokens}");
        if (request.SystemPrompt is not null) sb.AppendLine($"System:     {request.SystemPrompt}");
        if (request.ResponseJsonSchema is { } schema) sb.AppendLine($"JSON schema: {schema.GetRawText()}");
        foreach (var message in request.Messages)
            sb.AppendLine($"[{message.Role}] {message.Content}");
        return sb.ToString().TrimEnd();
    }

    private static string DescribeResponse(LlmResponse response, TimeSpan elapsed) =>
        $"""
        ---- Reply after {elapsed.TotalSeconds:F1}s ----
        Model:      {response.Model}
        Response id: {response.ResponseId ?? "-"}
        Stop:       {response.StopReason} (provider: {response.ProviderStopReason ?? "-"})
        Tokens:     {response.Usage.InputTokens} in / {response.Usage.OutputTokens} out
        Refusal:    {response.RefusalExplanation ?? "-"}
        Text:
        {response.Text}
        ----------------------------
        """;
}

/// <summary>Sends <see cref="ILogger"/> messages to the xUnit test output.</summary>
public sealed class TestOutputLogger<T>(ITestOutputHelper output, LogLevel minLevel = LogLevel.Debug) : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel >= minLevel;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;
        output.WriteLine($"[log {logLevel}] {typeof(T).Name}: {formatter(state, exception)}");
        if (exception is not null) output.WriteLine($"    {exception.GetType().Name}: {exception.Message}");
    }
}
