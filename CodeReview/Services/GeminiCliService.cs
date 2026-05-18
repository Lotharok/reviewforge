using Microsoft.Extensions.Options;

namespace CodeReview.Services;

/// <summary>
/// LLM service implementation for Gemini by Google.
/// Uses the gemini CLI tool to execute code reviews with prompt via stdin.
/// </summary>
public class GeminiCliService : BaseLlmCliService
{
    /// <summary>
    /// Initializes a new instance of the Gemini CLI service.
    /// </summary>
    /// <param name="options">Configuration options for the Gemini provider.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    public GeminiCliService(IOptionsSnapshot<LlmProviderOptions> options, ILogger<GeminiCliService> logger)
        : base(LlmProviderNames.Gemini, options, logger)
    {
    }

    /// <summary>
    /// Builds the command-line arguments for invoking Gemini.
    /// Uses --model and -p (prompt from stdin) flags.
    /// </summary>
    /// <param name="model">The model name to use.</param>
    /// <returns>The CLI arguments string for Gemini.</returns>
    protected override string BuildArguments(string? model)
        => $"--model \"{model}\" -p";
}
