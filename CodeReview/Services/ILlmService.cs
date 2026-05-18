namespace CodeReview.Services;

/// <summary>
/// Interface for LLM (Large Language Model) service implementations.
/// Provides a common abstraction for different LLM providers like Claude, OpenCode, Qwen, and Gemini.
/// </summary>
public interface ILlmService
{
    /// <summary>Gets the name of the LLM provider.</summary>
    string ProviderName { get; }

    /// <summary>
    /// Executes a code review using the LLM with the provided prompt and working directory.
    /// The LLM reads context files from the working directory and outputs the report to stdout.
    /// </summary>
    /// <param name="prompt">The prompt instructions for the review.</param>
    /// <param name="workingDirectory">The working directory containing source code and context files.</param>
    /// <param name="model">Optional model name to use (uses provider default if null).</param>
    /// <param name="ct">Cancellation token for aborting the operation.</param>
    /// <returns>The raw output from the LLM containing the code review report.</returns>
    Task<string> RunReviewAsync(string prompt, string workingDirectory, string? model = null, CancellationToken ct = default);

    /// <summary>
    /// Resolves the effective model name based on iteration and optional override.
    /// Returns the override if provided, otherwise DefaultModel for iteration 1 or FallbackModel for subsequent iterations.
    /// </summary>
    /// <param name="iteration">The review iteration number.</param>
    /// <param name="overrideModel">Optional model override from the job.</param>
    /// <returns>The resolved model name.</returns>
    string ResolveModel(int iteration, string? overrideModel = null);
}
