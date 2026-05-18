using System.Text;

namespace CodeReview.Services;

/// <summary>
/// Manages code review reports including saving, reading, and parsing report content.
/// Handles iteration-specific file management and report cleanup.
/// </summary>
public class ReportService(
    IConfiguration configuration,
    ILogger<ReportService> logger) : IReportService
{
    private readonly string _reportsDir = configuration["Reports:Directory"]
        ?? Path.Combine(AppContext.BaseDirectory, "reports");

    /// <summary>
    /// Saves a code review report to disk with iteration-specific naming.
    /// Each iteration gets its own permanent file, plus a latest.md copy for easy access.
    /// </summary>
    /// <param name="project">The project name containing the repository.</param>
    /// <param name="repository">The repository name within the project.</param>
    /// <param name="branch">The branch that was reviewed.</param>
    /// <param name="content">The markdown content of the report.</param>
    /// <param name="iteration">The iteration number for this review.</param>
    /// <returns>The full path to the saved report file.</returns>
    public string SaveReport(string project, string repository, string branch, string content, int iteration)
    {
        var dir = Path.Combine(this._reportsDir,
            Sanitize(project),
            Sanitize(repository),
            Sanitize(branch));

        Directory.CreateDirectory(dir);

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var iterationPath = Path.Combine(dir, $"iteration_{iteration}_{timestamp}.md");
        var latestPath = Path.Combine(dir, "latest.md");

        File.WriteAllText(iterationPath, content, Encoding.UTF8);
        File.Copy(iterationPath, latestPath, overwrite: true);

        logger.LogInformation("Report saved to {Path}", iterationPath);

        return iterationPath;
    }

    /// <summary>
    /// Reads an existing report from disk by its file path.
    /// </summary>
    /// <param name="reportPath">The full path to the report file.</param>
    /// <returns>The markdown content of the report, or null if the file doesn't exist.</returns>
    public string? ReadReport(string reportPath)
    {
        if (string.IsNullOrWhiteSpace(reportPath) || !File.Exists(reportPath))
        {
            return null;
        }

        return File.ReadAllText(reportPath);
    }

    /// <summary>
    /// Parses blocker, improvement, and minor counts along with the final decision from a report.
    /// Extracts summary statistics from the report's markdown table format.
    /// </summary>
    /// <param name="reportContent">The markdown content of the report to parse.</param>
    /// <returns>A tuple containing blockers count, improvements count, minor count, and decision.</returns>
    public (int blockers, int improvements, int minor, string decision) ParseSummary(string reportContent)
    {
        if (string.IsNullOrWhiteSpace(reportContent))
        {
            logger.LogWarning("Report content is empty, returning default values");
            return (0, 0, 0, "Requires Changes");
        }

        int blockers = 0, improvements = 0, minor = 0;
        var decision = "Requires Changes";

        foreach (var line in reportContent.Split('\n'))
        {
            var trimmed = line.Trim();

            if (trimmed.Contains("Bloqueantes") && trimmed.Contains('|'))
            {
                blockers = ExtractCount(trimmed);
            }
            else if (trimmed.Contains("Mejoras Recomendadas") && trimmed.Contains('|'))
            {
                improvements = ExtractCount(trimmed);
            }
            else if (trimmed.Contains("Sugerencias Menores") && trimmed.Contains('|'))
            {
                minor = ExtractCount(trimmed);
            }
            else if (trimmed.StartsWith("| **Aprobado**") || trimmed.Contains("**Aprobado**"))
            {
                decision = "Approved";
            }
            else if (trimmed.Contains("Requiere Discusión") || trimmed.Contains("Requiere discusión"))
            {
                decision = "Requires Discussion";
            }
            else if (trimmed.Contains("Requiere Cambios") || trimmed.Contains("Requiere cambios"))
            {
                decision = "Requires Changes";
            }
        }

        return (blockers, improvements, minor, decision);
    }

    /// <summary>
    /// Determines the next iteration number for a given repository and branch combination.
    /// Counts existing iteration files to determine the sequence number.
    /// </summary>
    /// <param name="project">The project name containing the repository.</param>
    /// <param name="repository">The repository name within the project.</param>
    /// <param name="branch">The branch being reviewed.</param>
    /// <returns>The next iteration number (1-based).</returns>
    public int GetNextIteration(string project, string repository, string branch)
    {
        var dir = Path.Combine(this._reportsDir,
            Sanitize(project),
            Sanitize(repository),
            Sanitize(branch));

        if (!Directory.Exists(dir))
        {
            return 1;
        }

        var files = Directory.GetFiles(dir, "iteration_*.md");
        return files.Length + 1;
    }

    private string GetBranchDir(string project, string repository, string branch)
        => Path.Combine(this._reportsDir, Sanitize(project), Sanitize(repository), Sanitize(branch));

    private static int ExtractCount(string tableLine)
    {
        // Table line format: | 🔴 Bloqueantes | 3 |
        var parts = tableLine.Split('|');
        if (parts.Length < 3)
        {
            return 0;
        }

        var countText = parts[2].Trim();
        return int.TryParse(countText, out var count) ? count : 0;
    }

    private static string Sanitize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value cannot be empty", nameof(value));
        }

        var invalid = Path.GetInvalidFileNameChars();
        var result = new StringBuilder(value.Length);

        foreach (var c in value)
        {
            if (invalid.Contains(c) || c == '@')
            {
                result.Append('_');
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString().Trim('.', ' ');
    }

    /// <summary>
    /// Saves an insights report to disk in a dedicated insights folder.
    /// </summary>
    /// <param name="scope">The scope: "team" or developer email.</param>
    /// <param name="from">The start date of the analysis period.</param>
    /// <param name="to">The end date of the analysis period.</param>
    /// <param name="content">The markdown content of the insights report.</param>
    /// <returns>The full path to the saved insights file.</returns>
    public string SaveInsightsReport(string scope, DateTime from, DateTime to, string content)
    {
        var dir = Path.Combine(this._reportsDir, "insights");
        Directory.CreateDirectory(dir);

        var scopeLabel = string.Equals(scope, "team", StringComparison.OrdinalIgnoreCase) ? "team" : Sanitize(scope);
        var filename = $"insights_{scopeLabel}_{from:yyyyMMdd}_{to:yyyyMMdd}.md";
        var filePath = Path.Combine(dir, filename);

        File.WriteAllText(filePath, content, Encoding.UTF8);
        logger.LogInformation("Insights report saved to {Path}", filePath);

        return filePath;
    }

    /// <summary>
    /// Cleans up old report files older than 30 days.
    /// Called periodically during application runtime to manage disk space.
    /// </summary>
    public void CleanupOldReports()
    {
        if (!Directory.Exists(this._reportsDir))
        {
            return;
        }

        try
        {
            // Keep reports from last 30 days
            var cutoff = DateTime.Now.AddDays(-30);
            var files = Directory.GetFiles(this._reportsDir, "iteration_*.md", SearchOption.AllDirectories);

            foreach (var file in files)
            {
                var info = new FileInfo(file);
                if (info.CreationTime < cutoff)
                {
                    try
                    {
                        info.Delete();
                        logger.LogDebug("Deleted old report: {Path}", file);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Could not delete old report: {Path}", file);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error cleaning up old reports");
        }
    }
}
