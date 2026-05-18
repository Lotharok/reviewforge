using System.Text;
using System.Text.Json;
using CodeReview.Models;

namespace CodeReview.Services;

/// <summary>
/// Sends notifications to Rocket.Chat or similar chat platforms.
/// Supports direct messages for review completion and error alerts.
/// </summary>
public class RocketChatService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<RocketChatService> logger) : IChatNotificationService
{
    private readonly HttpClient _httpClient = httpClient;
    private readonly string _baseUrl = (configuration["RocketChat:BaseUrl"] ?? string.Empty).TrimEnd('/');
    private readonly string _authToken = configuration["RocketChat:AuthToken"] ?? string.Empty;
    private readonly string _userId = configuration["RocketChat:UserId"] ?? string.Empty;
    private readonly string? _ownerUsername = configuration["RocketChat:OwnerUsername"];
    private readonly List<string> _channels = configuration.GetSection("RocketChat:Channels").Get<List<string>>() ?? [];

    private const string ReviewCompletedTemplate =
        "{0} *Code Review completado* {9}\n" +
        "*Repo:* `{1}` / `{2}`\n" +
        "*Decision:* {3}\n" +
        "*Hallazgos:* {4} bloqueantes, {5} mejoras, {6} menores\n" +
        "*Iteracion:* #{7}\n" +
        "*Job ID:* `{8}`";

    private const string ReviewFailedTemplate =
        ":warning: *Code Review fallo*\n" +
        "*Repo:* `{0}` / `{1}`\n" +
        "*Developer:* {2} ({3})\n" +
        "*Error:* {4}\n" +
        "*Job ID:* `{5}`";

    /// <summary>
    /// Gets whether the Rocket.Chat service is properly configured.
    /// </summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(this._baseUrl)
                             && !string.IsNullOrWhiteSpace(this._authToken);

    /// <summary>
    /// Sends a notification to the developer when their code review completes.
    /// Delivers to the developer's chat handle (if any) and all configured channels.
    /// </summary>
    /// <param name="job">The completed review job.</param>
    public async Task NotifyReviewCompletedAsync(ReviewJob job)
    {
        if (!this.IsConfigured)
        {
            return;
        }

        var icon = job.Decision switch
        {
            ReviewDecisions.Approved => ":white_check_mark:",
            ReviewDecisions.RequiresDiscussion => ":speech_balloon:",
            _ => ":red_circle:"
        };

        var userMention = string.IsNullOrWhiteSpace(job.ChatHandle) ? "" : $"-> @{job.ChatHandle}";
        var text = string.Format(ReviewCompletedTemplate,
            icon,
            job.Repository,
            job.Branch,
            job.Decision,
            job.BlockerCount ?? 0,
            job.ImprovementCount ?? 0,
            job.MinorCount ?? 0,
            job.Iteration,
            job.Id,
            userMention);

        var targets = this.GetTargets(job.ChatHandle);
        foreach (var target in targets)
        {
            await this.SendMessageAsync(target, text);
        }
    }

    private List<string> GetTargets(string? chatHandle)
    {
        var targets = new List<string>();

        if (!string.IsNullOrWhiteSpace(chatHandle))
        {
            targets.Add($"@{chatHandle}");
        }

        foreach (var channel in this._channels)
        {
            if (!string.IsNullOrWhiteSpace(channel))
            {
                var target = channel.StartsWith('#') ? channel : $"#{channel}";
                targets.Add(target);
            }
        }

        return targets;
    }

    /// <summary>
    /// Sends an alert to the owner when a code review job fails.
    /// Includes error details for troubleshooting.
    /// </summary>
    /// <param name="job">The failed review job.</param>
    /// <param name="error">The error message describing what went wrong.</param>
    public async Task NotifyReviewFailedAsync(ReviewJob job, string error)
    {
        if (!this.IsConfigured || string.IsNullOrWhiteSpace(this._ownerUsername))
        {
            return;
        }

        var text = string.Format(ReviewFailedTemplate,
            job.Repository,
            job.Branch,
            job.RequesterName,
            job.RequesterEmail,
            error,
            job.Id);

        await this.SendMessageAsync($"@{this._ownerUsername}", text);
    }

    /// <summary>
    /// Sends a message to a specific user or channel on Rocket.Chat.
    /// Uses the Rocket.Chat REST API with authentication headers.
    /// </summary>
    /// <param name="target">The target to send to - use "@username" for DMs or "#channel" for channels.</param>
    /// <param name="text">The message text to send.</param>
    private async Task SendMessageAsync(string target, string text)
    {
        var payload = new { channel = target, text };
        var json = JsonSerializer.Serialize(payload);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{this._baseUrl}/api/v1/chat.postMessage");
        request.Content = content;
        request.Headers.Add("X-Auth-Token", this._authToken);
        request.Headers.Add("X-User-Id", this._userId);

        try
        {
            using var response = await _httpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
            {
                logger.LogDebug("Rocket.Chat message sent to {Target}", target);
            }
            else
            {
                logger.LogWarning("Failed to send Rocket.Chat message: {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error sending Rocket.Chat message");
        }
    }
}
