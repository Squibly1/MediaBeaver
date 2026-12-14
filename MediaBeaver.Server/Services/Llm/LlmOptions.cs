namespace MediaBeaver.Server.Services.Llm;

/// <summary>Settings bound from the "Llm" configuration section.</summary>
public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    /// <summary>Which provider implementation to use. Currently supported: "Claude".</summary>
    public string Provider { get; set; } = "Claude";
}
