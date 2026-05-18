using System.Text;
using System.Text.Json;
using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Sends email notifications for code review events.
/// Supports HTML emails with formatted reports and error notifications.
/// </summary>
public class EmailService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<EmailService> logger) : IEmailService
{
    private readonly string _apiUrl = configuration["Email:ApiUrl"] ?? string.Empty;
    private readonly string _fromEmail = configuration["Email:FromEmail"] ?? "codereview@company.com";
    private readonly string _fromName = configuration["Email:FromName"] ?? "Code Review Bot";
    private readonly string _ownerEmail = configuration["Email:OwnerEmail"] ?? string.Empty;

    /// <summary>
    /// Sends a code review report email to the developer and optionally to the owner.
    /// Includes formatted summary with blockers, improvements, and decision.
    /// </summary>
    /// <param name="job">The review job containing metadata and counts.</param>
    /// <param name="reportContent">The full markdown report content to include.</param>
    public async Task SendReviewReportAsync(ReviewJob job, string reportContent)
    {
        var subject = this.BuildSubject(job);
        var body = this.BuildBody(job, reportContent);

        var recipients = new List<string> { job.RequesterEmail };
        if (!string.IsNullOrWhiteSpace(this._ownerEmail) && this._ownerEmail != job.RequesterEmail)
        {
            recipients.Add(this._ownerEmail);
        }

        await this.SendAsync(recipients, subject, body);
    }

    /// <summary>
    /// Sends an error notification email to the owner when a review job fails.
    /// Includes job details and error message for troubleshooting.
    /// </summary>
    /// <param name="job">The failed review job.</param>
    /// <param name="error">The error message describing what went wrong.</param>
    public async Task SendErrorNotificationAsync(ReviewJob job, string error)
    {
        if (string.IsNullOrWhiteSpace(this._ownerEmail))
        {
            return;
        }

        var subject = $"[Code Review] Error processing {job.Repository}/{job.Branch}";
        var body = $"""
            <h2>Code Review Error</h2>
            <p>Could not complete code review for:</p>
            <ul>
              <li><strong>Repository:</strong> {job.Repository}</li>
              <li><strong>Branch:</strong> {job.Branch}</li>
              <li><strong>Project:</strong> {job.Project}</li>
              <li><strong>Developer:</strong> {HtmlEncode(job.RequesterName)} ({HtmlEncode(job.RequesterEmail)})</li>
            </ul>
            <p><strong>Error:</strong></p>
            <pre>{HtmlEncode(error)}</pre>
            <p>Job ID: <code>{job.Id}</code></p>
            """;

        await this.SendAsync([this._ownerEmail], subject, body);
    }

    private string BuildSubject(ReviewJob job)
    {
        var icon = job.Decision switch
        {
            ReviewDecisions.Approved => "✅",
            ReviewDecisions.RequiresDiscussion => "💬",
            _ => "🔴"
        };

        return $"{icon} [Code Review] {job.Repository}/{job.Branch} — {job.Decision} " +
               $"({job.BlockerCount} blockers) — Iteration {job.Iteration}";
    }

    private string BuildBody(ReviewJob job, string reportContent)
    {
        var decisionColor = job.Decision switch
        {
            ReviewDecisions.Approved => "#28a745",
            ReviewDecisions.RequiresDiscussion => "#ffc107",
            _ => "#dc3545"
        };

        return $"""
            <html>
            <body style="font-family: Arial, sans-serif; max-width: 700px; margin: 0 auto;">
              <h2 style="color: #333;">Code Review: {HtmlEncode(job.Repository)} / {HtmlEncode(job.Branch)}</h2>

              <table style="border-collapse: collapse; width: 100%; margin-bottom: 20px;">
                <tr style="background: #f5f5f5;">
                  <td style="padding: 8px 12px; font-weight: bold; border: 1px solid #ddd;">Repository</td>
                  <td style="padding: 8px 12px; border: 1px solid #ddd;">{HtmlEncode(job.Repository)}</td>
                </tr>
                <tr>
                  <td style="padding: 8px 12px; font-weight: bold; border: 1px solid #ddd;">Branch</td>
                  <td style="padding: 8px 12px; border: 1px solid #ddd;"><code>{HtmlEncode(job.Branch)}</code></td>
                </tr>
                <tr style="background: #f5f5f5;">
                  <td style="padding: 8px 12px; font-weight: bold; border: 1px solid #ddd;">Project</td>
                  <td style="padding: 8px 12px; border: 1px solid #ddd;">{HtmlEncode(job.Project)}</td>
                </tr>
                <tr>
                  <td style="padding: 8px 12px; font-weight: bold; border: 1px solid #ddd;">Profile</td>
                  <td style="padding: 8px 12px; border: 1px solid #ddd;">{HtmlEncode(job.Profile)}</td>
                </tr>
                <tr style="background: #f5f5f5;">
                  <td style="padding: 8px 12px; font-weight: bold; border: 1px solid #ddd;">Iteration</td>
                  <td style="padding: 8px 12px; border: 1px solid #ddd;">#{job.Iteration}</td>
                </tr>
                <tr>
                  <td style="padding: 8px 12px; font-weight: bold; border: 1px solid #ddd;">Requested by</td>
                  <td style="padding: 8px 12px; border: 1px solid #ddd;">{HtmlEncode(job.RequesterName)}</td>
                </tr>
              </table>

              <h3>Summary</h3>
              <table style="border-collapse: collapse; width: 100%;">
                <tr>
                  <td style="padding: 10px; text-align: center; background: #dc3545; color: white; border-radius: 4px; margin: 4px;">
                    <div style="font-size: 28px; font-weight: bold;">{job.BlockerCount ?? 0}</div>
                    <div>🔴 Blockers</div>
                  </td>
                  <td style="width: 8px;"></td>
                  <td style="padding: 10px; text-align: center; background: #ffc107; color: #333; border-radius: 4px;">
                    <div style="font-size: 28px; font-weight: bold;">{job.ImprovementCount ?? 0}</div>
                    <div>🟡 Improvements</div>
                  </td>
                  <td style="width: 8px;"></td>
                  <td style="padding: 10px; text-align: center; background: #17a2b8; color: white; border-radius: 4px;">
                    <div style="font-size: 28px; font-weight: bold;">{job.MinorCount ?? 0}</div>
                    <div>🔵 Minor</div>
                  </td>
                </tr>
              </table>

              <br/>
              <div style="padding: 16px; background: {decisionColor}; color: white; border-radius: 6px; text-align: center; font-size: 18px; font-weight: bold;">
                Decision: {job.Decision}
              </div>

              <h3>Full Report</h3>
              <div style="background: #f9f9f9; padding: 16px; border-radius: 6px; border-left: 4px solid {decisionColor};">
                {reportContent}
              </div>

              <hr style="border: none; border-top: 1px solid #ddd; margin-top: 20px;"/>
              <p style="color: #666; font-size: 12px;">
                This email was automatically sent by the Code Review service.
                Job ID: <code>{job.Id}</code>
              </p>
            </body>
            </html>
            """;
    }

    private async Task SendAsync(IEnumerable<string> recipients, string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(this._apiUrl))
        {
            logger.LogWarning("Email API URL not configured. Skipping email send.");
            return;
        }

        var payload = new
        {
            from = new { email = this._fromEmail, name = this._fromName },
            to = recipients.Select(r => new { email = r }).ToList(),
            subject,
            html = body
        };

        try
        {
            var json = JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await httpClient.PostAsync(this._apiUrl, content);

            if (response.IsSuccessStatusCode)
            {
                logger.LogInformation("Email sent to {Recipients}", string.Join(", ", recipients));
            }
            else
            {
                logger.LogWarning("Failed to send email: {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending email");
        }
    }

    /// <summary>
    /// Sends a raw email with custom subject and body.
    /// Used for ad-hoc notifications like iteration alerts.
    /// </summary>
    /// <param name="recipients">The email addresses to send to.</param>
    /// <param name="subject">The email subject line.</param>
    /// <param name="body">The HTML body content.</param>
    public async Task SendRawAsync(IEnumerable<string> recipients, string subject, string body)
    {
        await SendAsync(recipients, subject, body);
    }

    private static string HtmlEncode(string? input) =>
        string.IsNullOrEmpty(input) ? string.Empty : System.Net.WebUtility.HtmlEncode(input);
}
