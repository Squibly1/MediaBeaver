using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace MediaBeaver.Server.Services.Llm;

/// <summary>Convenience helpers that work with any <see cref="ILlmClient"/>.</summary>
public static class LlmClientExtensions
{
    /// <summary>JSON settings used for structured replies: camelCase names, enums as strings.</summary>
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        // Web defaults accept numbers written as strings, which makes the schema say "string or number".
        // Strict keeps numbers as plain JSON numbers in both the schema and the reply.
        NumberHandling = JsonNumberHandling.Strict,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    /// <summary>Asks a single question and returns the reply text.</summary>
    public static async Task<string> AskAsync(
        this ILlmClient client, string prompt, string? systemPrompt = null, CancellationToken cancellationToken = default)
    {
        var response = await client.CompleteAsync(LlmRequest.FromPrompt(prompt, systemPrompt), cancellationToken);
        EnsureUsable(client, response);
        return response.Text;
    }

    /// <summary>
    /// Sends the request with a JSON Schema generated from <typeparamref name="T"/> so the model must reply
    /// with matching JSON, then deserializes the reply.
    /// </summary>
    /// <exception cref="LlmException">
    /// <see cref="LlmErrorKind.InvalidResponse"/> when the reply was refused, truncated or not valid JSON for <typeparamref name="T"/>.
    /// </exception>
    public static async Task<T> CompleteJsonAsync<T>(
        this ILlmClient client, LlmRequest request, CancellationToken cancellationToken = default)
    {
        var schemaRequest = request with { ResponseJsonSchema = CreateJsonSchema<T>() };
        var response = await client.CompleteAsync(schemaRequest, cancellationToken);
        EnsureUsable(client, response);

        try
        {
            return JsonSerializer.Deserialize<T>(response.Text, JsonOptions)
                ?? throw new JsonException("The reply was the JSON value null.");
        }
        catch (JsonException ex)
        {
            throw new LlmException(LlmErrorKind.InvalidResponse, client.ProviderName,
                $"The model's reply could not be read as {typeof(T).Name}: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Builds a JSON Schema for <typeparamref name="T"/> suitable for structured output:
    /// every object is closed (<c>additionalProperties: false</c>) and lists all its properties as required.
    /// </summary>
    public static JsonElement CreateJsonSchema<T>()
    {
        var exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (_, node) =>
            {
                if (node is JsonObject obj && obj["properties"] is JsonObject properties)
                {
                    obj["additionalProperties"] = false;
                    obj["required"] = new JsonArray(properties.Select(p => (JsonNode?)p.Key).ToArray());
                }
                return node;
            },
        };

        var schema = JsonOptions.GetJsonSchemaAsNode(typeof(T), exporterOptions);
        return JsonSerializer.SerializeToElement(schema);
    }

    private static void EnsureUsable(ILlmClient client, LlmResponse response)
    {
        switch (response.StopReason)
        {
            case LlmStopReason.Refused:
                throw new LlmException(LlmErrorKind.InvalidResponse, client.ProviderName,
                    $"The model declined the request. {response.RefusalExplanation}".Trim());
            case LlmStopReason.MaxTokens:
                throw new LlmException(LlmErrorKind.InvalidResponse, client.ProviderName,
                    "The reply was cut off at the maximum output length. Increase MaxOutputTokens.");
        }
    }
}
