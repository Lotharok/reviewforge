using Microsoft.Extensions.Options;

namespace CodeReview.Services;

/// <summary>
/// LLM service implementation for Qwen by Alibaba.
/// Uses the qwen CLI tool to execute code reviews with prompt via stdin.
/// </summary>
public class QwenCliService : BaseLlmCliService
{
    /// <summary>
    /// Initializes a new instance of the Qwen CLI service.
    /// </summary>
    /// <param name="options">Configuration options for the Qwen provider.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    public QwenCliService(IOptionsSnapshot<LlmProviderOptions> options, ILogger<QwenCliService> logger)
        : base(LlmProviderNames.Qwen, options, logger)
    {
    }

    /// <summary>
    /// Builds the command-line arguments for invoking Qwen.
    /// Uses -m (model) and -p (prompt from stdin) flags.
    /// </summary>
    /// <param name="model">The model name to use.</param>
    /// <returns>The CLI arguments string for Qwen.</returns>
    protected override string BuildArguments(string? model)
        => $"-m \"{model}\" -p";
}
