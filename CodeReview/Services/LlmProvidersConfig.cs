namespace CodeReview.Services;

/// <summary>
/// Configuration options for LLM providers.
/// Binds to the "LlmProviders" section in appsettings.json.
/// </summary>
public class LlmProviderOptions
{
    /// <summary>The configuration section name for LLM providers.</summary>
    public const string SectionName = "LlmProviders";

    /// <summary>Gets or sets the path to the LLM CLI executable.</summary>
    public string ExecutablePath { get; set; } = string.Empty;

    /// <summary>Gets or sets the timeout in minutes for LLM operations (default: 30).</summary>
    public int TimeoutMinutes { get; set; } = 30;

    /// <summary>Gets or sets the default model name to use when none is specified.</summary>
    public string DefaultModel { get; set; } = string.Empty;

    /// <summary>Gets or sets the fallback model name for subsequent iterations (default: same as DefaultModel).</summary>
    public string FallbackModel { get; set; } = string.Empty;
}

/// <summary>
/// Provides constant names for supported LLM providers.
/// Used for dependency injection and configuration binding.
/// </summary>
public static class LlmProviderNames
{
    /// <summary>Claude Code by Anthropic.</summary>
    public const string Claude = "Claude";

    /// <summary>OpenCode CLI wrapper.</summary>
    public const string OpenCode = "OpenCode";

    /// <summary>Qwen by Alibaba.</summary>
    public const string Qwen = "Qwen";

    /// <summary>Gemini by Google.</summary>
    public const string Gemini = "Gemini";
}
