using System.Text;
using CodeReview.Data;
using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Generates code review insights and analytics reports for teams or individual developers.
/// Uses LLM to analyze patterns, trends, and provide actionable recommendations.
/// </summary>
public class InsightsService(
    IJobRepository jobRepository,
    IReportService reportService,
    ILlmServiceFactory llmServiceFactory,
    IEmailService emailService,
    IConfiguration configuration,
    ILogger<InsightsService> logger)
{
    private readonly string _insightsDir = Path.Combine(
        configuration["Skills:Directory"] ?? Path.Combine(AppContext.BaseDirectory, "Skills"),
        "insights");
    private readonly string _ownerEmail = configuration["Email:OwnerEmail"] ?? string.Empty;
    private readonly string _defaultProvider = LlmProviderNames.Claude;

    private ILlmService GetLlmService() => llmServiceFactory.GetService(_defaultProvider);

    /// <summary>
    /// Generates insights for a specific scope (team or developer) and date range.
    /// Analyzes completed reviews to identify patterns and trends.
    /// </summary>
    /// <param name="scope">The analysis scope: "team" or "developer".</param>
    /// <param name="email">The developer email (required when scope is "developer").</param>
    /// <param name="from">The start date of the analysis period.</param>
    /// <param name="to">The end date of the analysis period.</param>
    /// <param name="ct">Cancellation token for aborting the operation.</param>
    /// <returns>The generated insights report in markdown format.</returns>
    public async Task<string> GenerateAsync(string scope, string? email, DateTime from, DateTime to, CancellationToken ct = default)
    {
        var isTeam = scope.Equals("team", StringComparison.OrdinalIgnoreCase);
        var filterEmail = isTeam ? null : email;

        var jobs = (await jobRepository.GetCompletedAsync(from, to, filterEmail)).ToList();

        if (jobs.Count == 0)
        {
            throw new InvalidOperationException($"No completed reviews found between {from:yyyy-MM-dd} and {to:yyyy-MM-dd}.");
        }

        logger.LogInformation("Generating {Scope} insights: {Count} reviews from {From} to {To}",
            scope, jobs.Count, from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"));

        var prompt = this.BuildInsightsPrompt(jobs, scope, email, from, to);
        var insights = await GetLlmService().RunReviewAsync(prompt, AppContext.BaseDirectory, ct: ct);

        return insights;
    }

    /// <summary>
    /// Generates insights and sends them via email to the owner or developer.
    /// Called by Hangfire jobs (manual trigger from admin endpoint).
    /// </summary>
    /// <param name="scope">The analysis scope: "team" or "developer".</param>
    /// <param name="email">The developer email (optional, used when scope is "developer").</param>
    /// <param name="from">The start date of the analysis period.</param>
    /// <param name="to">The end date of the analysis period.</param>
    /// <param name="ct">Cancellation token for aborting the operation.</param>
    public async Task GenerateAndSendAsync(string scope, string? email, DateTime from, DateTime to, CancellationToken ct = default)
    {
        var insights = await this.GenerateAsync(scope, email, from, to, ct);
        reportService.SaveInsightsReport(scope, from, to, insights);
        await this.SendInsightsEmailAsync(scope, email, insights, from, to);
        logger.LogInformation("Insights ({Scope}) generated, saved, and sent for {From} to {To}", scope, from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"));
    }

    /// <summary>
    /// Generates and emails monthly team insights automatically.
    /// Called by Hangfire recurring job on the last day of each month at 23:00.
    /// </summary>
    /// <param name="ct">Cancellation token for aborting the operation.</param>
    public async Task GenerateMonthlyTeamInsightsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var from = new DateTime(now.Year, now.Month, 1);
        var to = now;

        try
        {
            var insights = await this.GenerateAsync("team", null, from, to, ct);
            reportService.SaveInsightsReport("team", from, to, insights);
            await this.SendInsightsEmailAsync("team", null, insights, from, to);
            logger.LogInformation("Monthly team insights generated, saved, and sent");
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning("Monthly insights skipped: {Reason}", ex.Message);
        }
    }

    /// <summary>
    /// Sends the generated insights report via email.
    /// Formats the content as HTML with proper styling.
    /// </summary>
    /// <param name="scope">The analysis scope: "team" or "developer".</param>
    /// <param name="developerEmail">The developer email (null for team insights).</param>
    /// <param name="insightsContent">The markdown insights report content.</param>
    /// <param name="from">The start date of the analysis period.</param>
    /// <param name="to">The end date of the analysis period.</param>
    public async Task SendInsightsEmailAsync(string scope, string? developerEmail, string insightsContent, DateTime from, DateTime to)
    {
        var isTeam = scope.Equals("team", StringComparison.OrdinalIgnoreCase);
        var subject = isTeam
            ? $"[Code Review] Insights del equipo — {from:yyyy-MM-dd} a {to:yyyy-MM-dd}"
            : $"[Code Review] Insights de {developerEmail} — {from:yyyy-MM-dd} a {to:yyyy-MM-dd}";

        var htmlBody = $"""
            <html>
            <body style="font-family: Arial, sans-serif; max-width: 700px; margin: 0 auto;">
              <h2 style="color: #333;">Code Review Insights</h2>
              <p><strong>Alcance:</strong> {(isTeam ? "Equipo completo" : developerEmail)}</p>
              <p><strong>Periodo:</strong> {from:yyyy-MM-dd} a {to:yyyy-MM-dd}</p>
              <hr/>
              <div style="background: #f6f8fa; border: 1px solid #d0d7de; border-radius: 6px; padding: 16px; overflow-x: auto;">
                <pre style="white-space: pre-wrap; word-wrap: break-word; font-family: 'Consolas', 'Monaco', monospace; font-size: 13px; line-height: 1.5; margin: 0; color: #1f2328;">{System.Net.WebUtility.HtmlEncode(insightsContent)}</pre>
              </div>
            </body>
            </html>
            """;

        var recipients = new List<string>();

        if (isTeam)
        {
            if (!string.IsNullOrWhiteSpace(this._ownerEmail))
            {
                recipients.Add(this._ownerEmail);
            }
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(developerEmail))
            {
                recipients.Add(developerEmail);
            }

            if (!string.IsNullOrWhiteSpace(this._ownerEmail) && this._ownerEmail != developerEmail)
            {
                recipients.Add(this._ownerEmail);
            }
        }

        if (recipients.Count > 0)
        {
            await emailService.SendRawAsync(recipients, subject, htmlBody);
        }
    }

    private string BuildInsightsPrompt(List<ReviewJob> jobs, string scope, string? email, DateTime from, DateTime to)
    {
        var isTeam = scope.Equals("team", StringComparison.OrdinalIgnoreCase);

        var sb = new StringBuilder();

        sb.AppendLine("You are analyzing code review reports to identify patterns and generate actionable insights.");
        sb.AppendLine("Respond entirely in Spanish.");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        // Load criteria from skill reference file
        sb.AppendLine("## ANALYSIS CRITERIA");
        sb.AppendLine();
        sb.AppendLine(this.ReadReference(isTeam ? "insights-team.md" : "insights-developer.md"));
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        // Context
        sb.AppendLine("## CONTEXT");
        sb.AppendLine();
        sb.AppendLine($"- **Scope:** {(isTeam ? "Team-wide analysis" : $"Individual developer: {email}")}");
        sb.AppendLine($"- **Period:** {from:yyyy-MM-dd} to {to:yyyy-MM-dd}");
        sb.AppendLine($"- **Total reviews analyzed:** {jobs.Count}");
        sb.AppendLine();

        // Compute max iteration per branch for context labels
        var maxIterationByBranch = jobs
            .GroupBy(j => $"{j.Project}/{j.Repository}/{j.Branch}")
            .ToDictionary(g => g.Key, g => g.Max(j => j.Iteration));

        // Summary statistics table
        sb.AppendLine("## REVIEW STATISTICS");
        sb.AppendLine();
        sb.AppendLine("| Developer | Repo | Branch | Iteration | Decision | Blockers | Improvements | Minor | Date |");
        sb.AppendLine("|-----------|------|--------|-----------|----------|----------|--------------|-------|------|");

        foreach (var job in jobs)
        {
            var branchKey = $"{job.Project}/{job.Repository}/{job.Branch}";
            var maxIter = maxIterationByBranch[branchKey];
            var iterLabel = maxIter > 1
                ? $"{job.Iteration}/{maxIter}{(job.Iteration == maxIter ? " (final)" : "")}"
                : "1/1";

            sb.AppendLine($"| {job.RequesterName} | {job.Repository} | {job.Branch} | {iterLabel} | {job.Decision} | {job.BlockerCount ?? 0} | {job.ImprovementCount ?? 0} | {job.MinorCount ?? 0} | {job.CompletedAt:yyyy-MM-dd} |");
        }

        sb.AppendLine();
        sb.AppendLine("## FULL REPORTS");
        sb.AppendLine();

        foreach (var job in jobs)
        {
            var content = job.ReportPath is not null ? reportService.ReadReport(job.ReportPath) : null;
            if (content is null)
            {
                continue;
            }

            var branchKey = $"{job.Project}/{job.Repository}/{job.Branch}";
            var maxIter = maxIterationByBranch[branchKey];
            var iterNote = "";

            if (maxIter > 1)
            {
                iterNote = job.Iteration == maxIter
                    ? $" [Iteracion {job.Iteration} de {maxIter} - FINAL]"
                    : $" [Iteracion {job.Iteration} de {maxIter} - hallazgos atendidos en iteraciones posteriores]";
            }

            sb.AppendLine($"### {job.Repository}/{job.Branch} — {job.RequesterName} ({job.CompletedAt:yyyy-MM-dd}){iterNote}");
            sb.AppendLine();

            if (content.Length > 30_000)
            {
                content = TruncateReportSmart(content, 30_000);
            }

            sb.AppendLine(content);
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
        }

        // Output template
        var outputTemplate = this.ReadAsset("output-template.md");
        if (!outputTemplate.StartsWith("[Asset not found"))
        {
            sb.AppendLine("## OUTPUT FORMAT");
            sb.AppendLine();
            sb.AppendLine("Use this template structure for your report:");
            sb.AppendLine();
            sb.AppendLine(outputTemplate
                .Replace("{scope}", isTeam ? "Equipo completo" : email ?? "")
                .Replace("{from_date}", from.ToString("yyyy-MM-dd"))
                .Replace("{to_date}", to.ToString("yyyy-MM-dd"))
                .Replace("{total_reviews}", jobs.Count.ToString())
                .Replace("{generated_date}", DateTime.UtcNow.ToString("yyyy-MM-dd")));
            sb.AppendLine();
        }

        sb.AppendLine("Generate the insights report now.");

        return sb.ToString();
    }

    private string ReadReference(string filename)
    {
        var path = Path.Combine(this._insightsDir, "references", filename);
        if (!File.Exists(path))
        {
            logger.LogWarning("Insights reference not found: {Path}", path);
            return $"[Reference not found: {filename}]";
        }
        return File.ReadAllText(path);
    }

    private string ReadAsset(string filename)
    {
        var path = Path.Combine(this._insightsDir, "assets", filename);
        if (!File.Exists(path))
        {
            logger.LogWarning("Insights asset not found: {Path}", path);
            return $"[Asset not found: {filename}]";
        }
        return File.ReadAllText(path);
    }

    /// <summary>
    /// Truncates a report preserving the Resumen Ejecutivo (top) and Decision/Checklist (bottom).
    /// Only the detailed Hallazgos section in the middle gets cut.
    /// </summary>
    private static string TruncateReportSmart(string content, int maxChars)
    {
        // Find key section boundaries
        var checklistIdx = content.IndexOf("## Checklist", StringComparison.OrdinalIgnoreCase);
        var decisionIdx = content.IndexOf("## Decision", StringComparison.OrdinalIgnoreCase);

        // Take the earliest tail section found
        var tailStart = (checklistIdx, decisionIdx) switch
        {
            ( >= 0, >= 0) => Math.Min(checklistIdx, decisionIdx),
            ( >= 0, _) => checklistIdx,
            (_, >= 0) => decisionIdx,
            _ => -1
        };

        // If no recognizable tail section, fall back to simple truncation
        if (tailStart < 0)
        {
            return content[..maxChars] + "\n\n[... reporte truncado ...]";
        }

        var tail = content[tailStart..];
        var headBudget = maxChars - tail.Length - 60; // 60 chars for the truncation marker

        if (headBudget < 500)
        {
            return content[..maxChars] + "\n\n[... reporte truncado ...]";
        }

        var head = content[..headBudget];

        // Try to cut at the last section boundary for a clean break
        var lastSection = head.LastIndexOf("\n## ", StringComparison.Ordinal);
        if (lastSection > head.Length / 2)
        {
            head = head[..lastSection];
        }

        return head + "\n\n[... hallazgos detallados truncados para insights ...]\n\n" + tail;
    }
}
