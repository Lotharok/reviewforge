namespace CodeReview.Services.GitProviders;

/// <summary>
/// Abstraction for Git repository providers (Azure DevOps, GitHub, GitLab, Bitbucket, etc.).
/// </summary>
public interface IGitProvider
{
    /// <summary>
    /// Name of the Git provider (e.g., "AzureDevOps", "GitHub", "GitLab").
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Builds the clone URL for a given project and repository.
    /// </summary>
    /// <param name="project">Project name (organization/group/workspace depending on provider).</param>
    /// <param name="repository">Repository name within the project.</param>
    /// <returns>Git clone URL with authentication.</returns>
    Task<string> BuildCloneUrlAsync(string project, string repository);

    /// <summary>
    /// Validates the connection to the Git provider.
    /// </summary>
    /// <returns>True if connection is valid.</returns>
    Task<bool> ValidateConnectionAsync();
}
