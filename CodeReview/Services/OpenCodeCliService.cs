using Microsoft.Extensions.Options;

namespace CodeReview.Services;

/// <summary>
/// LLM service implementation for OpenCode CLI.
/// Uses the opencode CLI tool to execute code reviews via stdin prompt.
/// </summary>
public class OpenCodeCliService(IOptionsSnapshot<LlmProviderOptions> options, ILogger<OpenCodeCliService> logger)
    : BaseLlmCliService(LlmProviderNames.OpenCode, options, logger)
{
    /// <summary>
    /// Builds the command-line arguments for invoking OpenCode.
    /// Uses 'run' command with --model flag.
    /// </summary>
    /// <param name="model">The model name to use.</param>
    /// <returns>The CLI arguments string for OpenCode.</returns>
    protected override string BuildArguments(string? model)
        => $"run --model \"{model}\"";
}
