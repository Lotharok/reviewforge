using CodeReview.Services.GitProviders;

namespace CodeReview.Services;

/// <summary>
/// Provides Git operations for cloning repositories, generating diffs, and managing working directories.
/// Handles authentication for different Git providers and manages temporary work directories.
/// </summary>
public class GitService(
    IConfiguration configuration,
    ILogger<GitService> logger,
    IEnumerable<IGitProvider> gitProviders) : IGitService
{
    private readonly string _workDir = configuration["Git:WorkDirectory"] ?? Path.Combine(Path.GetTempPath(), "codereview-work");

    public GitService() : this(
        new ConfigurationBuilder().Build(),
        null!,
        Enumerable.Empty<IGitProvider>())
    {
    }

    private IGitProvider GetGitProvider(string? providerName = null)
    {
        var name = providerName ?? configuration["Git:Provider"] ?? "AzureDevOps";
        return gitProviders.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Git provider '{name}' not found. Available providers: {string.Join(", ", gitProviders.Select(p => p.Name))}");
    }

    /// <summary>
    /// Clones the repository with working tree and generates the diff.
    /// Creates:
    /// - Full working tree of the feature branch
    /// - diff.patch: changes between targetBranch and feature branch  
    /// - instructions.md: review instructions and context
    /// </summary>
    /// <summary>
    /// Prepares a code review by cloning the repository and generating necessary files.
    /// Creates a working directory with full source code, diff.patch, and instructions.md.
    /// </summary>
    /// <param name="project">The project name containing the repository.</param>
    /// <param name="repository">The repository name within the project.</param>
    /// <param name="branch">The feature branch to review.</param>
    /// <param name="targetBranch">The target branch to compare against.</param>
    /// <param name="jobId">The unique identifier of the review job.</param>
    /// <param name="profile">The review profile to apply.</param>
    /// <param name="iteration">The iteration number for this review.</param>
    /// <returns>A tuple containing the working directory path and the generated diff.</returns>
    public async Task<(string workDir, string diff)> PrepareAsync(
        string project, string repository, string branch, string targetBranch, string jobId, string profile, int iteration)
    {
        var repoDir = Path.Combine(this._workDir, jobId);

        // Clean up any existing directory first
        if (Directory.Exists(repoDir))
        {
            SetDirectoryWritable(repoDir);
            Directory.Delete(repoDir, recursive: true);
        }

        Directory.CreateDirectory(repoDir);

        var cloneUrl = await BuildCloneUrlAsync(project, repository);

        // Clone the feature branch with depth 1 (working tree included)
        logger.LogInformation("Cloning {Repository}/{Branch} to {Dir}", repository, branch, jobId);
        await this.RunGitAsync(repoDir, $"clone --depth 1 --branch \"{branch}\" \"{cloneUrl}\" .");

        // Configure git user for potential operations
        await this.RunGitAsync(repoDir, "config user.name \"Code Review\"");
        await this.RunGitAsync(repoDir, "config user.email \"codereview@local\"");

        // Fetch the target branch for comparison
        logger.LogInformation("Fetching {TargetBranch} from {Repository}", targetBranch, repository);
        await this.RunGitAsync(repoDir, $"fetch origin --no-tags --depth 1 \"{targetBranch}:refs/remotes/origin/{targetBranch}\"");

        // Generate diff.patch — comparing target branch (origin/targetBranch) against feature branch (HEAD)
        // This shows what's NEW in the feature branch (what we want to review)
        // Excluding lockfiles and minified files to save LLM context window
        logger.LogInformation("Generating diff {TargetBranch}..{Branch}", targetBranch, branch);
        var diffCmd = $"diff origin/{targetBranch}..HEAD --unified=3 -- . \":(exclude)*lock.json\" \":(exclude)*lock.yaml\" \":(exclude)*.lock\" \":(exclude)*.min.js\" \":(exclude)*.min.css\"";
        var diff = await this.RunGitAsync(repoDir, diffCmd);

        if (string.IsNullOrWhiteSpace(diff))
        {
            throw new InvalidOperationException($"No differences found between {targetBranch} and {branch}.");
        }

        // Write diff.patch
        var diffPath = Path.Combine(repoDir, "diff.patch");
        await File.WriteAllTextAsync(diffPath, diff);
        logger.LogDebug("Written diff to {Path}", diffPath);

        // Write instructions.md
        var instructionsPath = Path.Combine(repoDir, "instructions.md");
        var instructions = BuildInstructions(jobId, branch, targetBranch, profile, iteration);
        await File.WriteAllTextAsync(instructionsPath, instructions);
        logger.LogDebug("Written instructions to {Path}", instructionsPath);

        // Copy skill files to working directory so agent can read them
        var skillSource = configuration["Skills:Directory"] ?? Path.Combine(AppContext.BaseDirectory, "Skills");
        var skillCodeReview = Path.Combine(skillSource, "code-review");
        var skillDest = Path.Combine(repoDir, "Skills", "code-review");

        if (Directory.Exists(skillCodeReview))
        {
            CopyDirectory(skillCodeReview, skillDest);
            logger.LogDebug("Copied skill files to {Dest}", skillDest);
        }

        return (repoDir, diff);
    }

    private static string BuildInstructions(string jobId, string branch, string targetBranch, string profile, int iteration)
    {
        var iterationSection = iteration > 1
            ? $"""
## Previous Iteration

A file `previous_iteration.md` exists in this directory with the previous review.
A file `acknowledgments.md` may also exist — if it does, it lists findings the developer has explicitly accepted and will not fix.

**For each finding in previous_iteration.md:**
- If FIXED in current diff: Acknowledge the fix, do NOT re-report it
- If listed in `acknowledgments.md` (code still present but developer accepted it): Report it with prefix "RECONOCIDO — " and include the stated reason. Place it in the "Hallazgos Reconocidos" section, NOT in Bloqueantes/Mejoras/Sugerencias
- If NOT FIXED and NOT in `acknowledgments.md` (code still present): Re-report with same severity, prefix with "SIN CORREGIR desde iteracion anterior —"

**Also search for NEW issues** that were not in the previous iteration. Report them normally with their appropriate severity.

"""
            : string.Empty;

        return $"""
# Code Review Instructions

## Context
- **Job ID:** {jobId}
- **Branch:** {branch}
- **Target Branch:** {targetBranch}
- **Profile:** {profile}
- **Iteration:** {iteration}

{iterationSection}
## Files in This Directory
- `diff.patch` - Changes to review
- `Skills/code-review/SKILL.md` - Review skill and criteria
- `previous_iteration.md` - Previous review (if iteration > 1)
- `acknowledgments.md` - Findings the developer accepted and won't fix (if iteration > 1 and any exist)
- **Full source code** of the `{branch}` branch

## Available Context
You have access to the **complete source code** of the feature branch in this directory.

**If you need more context about a change:**
- Explore related files to understand dependencies
- Check imports/references to verify correctness
- Review existing code patterns for consistency
- Verify method signatures, class definitions, etc.

## Task
1. Read `Skills/code-review/SKILL.md` for the review workflow
2. Read the criteria files referenced in the skill (based on profile `{profile}`)
3. Read `diff.patch` for the changes to review
4. Explore the codebase as needed for context
5. Generate the complete code review report following the skill's output template

## Output
**IMPORTANT:** Output the complete report to stdout. Do NOT write to a file.
""";
    }

    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);

        // Copy files
        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var fileName = Path.GetFileName(file);
            var targetFile = Path.Combine(targetDir, fileName);
            File.Copy(file, targetFile, overwrite: true);
        }

        // Copy subdirectories
        foreach (var dir in Directory.GetDirectories(sourceDir))
        {
            var dirName = Path.GetFileName(dir);
            var targetSubDir = Path.Combine(targetDir, dirName);
            CopyDirectory(dir, targetSubDir);
        }
    }

    /// <summary>
    /// Cleans up the working directory for a completed or failed job.
    /// Handles read-only files that may be left by Git on Windows.
    /// </summary>
    /// <param name="jobWorkDir">The working directory path to remove.</param>
    public void Cleanup(string jobWorkDir)
    {
        try
        {
            if (Directory.Exists(jobWorkDir))
            {
                // On Windows, git may leave read-only files
                SetDirectoryWritable(jobWorkDir);
                Directory.Delete(jobWorkDir, recursive: true);
                logger.LogInformation("Cleaned up working directory {Dir}", jobWorkDir);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not fully clean up {Dir}", jobWorkDir);
        }
    }

    private async Task<string> BuildCloneUrlAsync(string project, string repository)
    {
        var provider = GetGitProvider();
        return await provider.BuildCloneUrlAsync(project, repository);
    }

    private async Task<string> RunGitAsync(string workDir, string arguments)
    {
        // Get auth header from Azure DevOps provider if on-premise
        string? authHeader = null;
        if (gitProviders.FirstOrDefault(p => p is AzureDevOpsGitProvider) is AzureDevOpsGitProvider adoProvider)
        {
            authHeader = adoProvider.GetAuthHeader();
        }

        // On-premise: inject Basic auth via http.extraHeader
        if (!string.IsNullOrWhiteSpace(authHeader))
        {
            arguments = $"-c http.extraHeader=\"{authHeader}\" {arguments}";
        }

        var process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                WorkingDirectory = workDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            }
        };

        // Prevent git from prompting for credentials
        process.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
        process.StartInfo.EnvironmentVariables["GIT_ASKPASS"] = "echo";

        var gitTimeoutMinutes = configuration.GetValue<int>("Git:TimeoutMinutes", 2);
        using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(gitTimeoutMinutes));

        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cts.Token);
        var stderrTask = process.StandardError.ReadToEndAsync(cts.Token);

        try
        {
            await process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"git {arguments.Split(' ')[0]} timed out after {gitTimeoutMinutes} minutes.");
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (process.ExitCode != 0)
        {
            // git writes progress to stderr even on success; filter real errors
            var errorLines = stderr.Split('\n')
                .Where(l => !l.StartsWith("remote:") && !l.Contains("Cloning") && !l.Contains("Receiving"))
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();

            if (errorLines.Any() && process.ExitCode != 0)
            {
                throw new InvalidOperationException($"git {arguments.Split(' ')[0]} failed (exit {process.ExitCode}): {string.Join(" | ", errorLines)}");
            }
        }

        return stdout;
    }

    private static void SetDirectoryWritable(string path)
    {
        foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }
    }
}
