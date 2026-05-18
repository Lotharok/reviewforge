namespace CodeReview.Services;

/// <summary>
/// Provides Git operations for cloning repositories, generating diffs, and managing working directories.
/// </summary>
public interface IGitService
{
    /// <summary>
    /// Prepares a code review by cloning the repository and generating necessary files.
    /// Creates a working directory with full source code, diff.patch, and instructions.md.
    /// </summary>
    Task<(string workDir, string diff)> PrepareAsync(
        string project, string repository, string branch, string targetBranch,
        string jobId, string profile, int iteration);

    /// <summary>
    /// Cleans up the working directory for a completed or failed job.
    /// </summary>
    void Cleanup(string jobWorkDir);
}
