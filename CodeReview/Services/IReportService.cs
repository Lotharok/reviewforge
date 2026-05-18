namespace CodeReview.Services;

/// <summary>
/// Manages code review reports including saving, reading, and parsing report content.
/// </summary>
public interface IReportService
{
    /// <summary>
    /// Saves a code review report to disk with iteration-specific naming.
    /// </summary>
    string SaveReport(string project, string repository, string branch, string content, int iteration);

    /// <summary>
    /// Reads an existing report from disk by its file path.
    /// </summary>
    string? ReadReport(string reportPath);

    /// <summary>
    /// Parses blocker, improvement, and minor counts along with the final decision from a report.
    /// </summary>
    (int blockers, int improvements, int minor, string decision) ParseSummary(string reportContent);

    /// <summary>
    /// Determines the next iteration number for a given repository and branch combination.
    /// </summary>
    int GetNextIteration(string project, string repository, string branch);

    /// <summary>
    /// Cleans up old report files older than 30 days.
    /// </summary>
    void CleanupOldReports();

    /// <summary>
    /// Saves an insights report to disk in a dedicated insights folder.
    /// </summary>
    string SaveInsightsReport(string scope, DateTime from, DateTime to, string content);
}
