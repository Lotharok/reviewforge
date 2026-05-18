using Microsoft.Extensions.Options;

namespace CodeReview.Services;

/// <summary>
/// LLM service implementation for Claude Code by Anthropic.
/// Uses the claude CLI tool to execute code reviews.
/// </summary>
public class ClaudeCliService : BaseLlmCliService
{
    /// <summary>
    /// Initializes a new instance of the Claude CLI service.
    /// </summary>
    /// <param name="options">Configuration options for the Claude provider.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    public ClaudeCliService(IOptionsSnapshot<LlmProviderOptions> options, ILogger<ClaudeCliService> logger)
        : base(LlmProviderNames.Claude, options, logger)
    {
    }

    /// <summary>
    /// Builds the command-line arguments for invoking Claude Code.
    /// Uses -p (prompt) and --print flags to output the review to stdout.
    /// </summary>
    /// <param name="model">The model name to use (e.g., "sonnet", "opus").</param>
    /// <returns>The CLI arguments string for Claude.</returns>
    protected override string BuildArguments(string? model)
        => $"-p --print --model \"{model}\"";
}
