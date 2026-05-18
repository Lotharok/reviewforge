namespace CodeReview.Services;

/// <summary>
/// Builds prompts for LLM-based code reviews.
/// </summary>
public interface IPromptBuilderService
{
    /// <summary>
    /// Builds a minimal prompt that instructs the agent to follow instructions.md.
    /// </summary>
    string BuildMinimalPrompt(string profile, string branch, string baseBranch, int iteration = 1);
}
