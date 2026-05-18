namespace CodeReview.Models;

/// <summary>
/// Represents an API key used for developer authentication.
/// Keys are hashed with SHA-256 and never stored in plain text.
/// </summary>
public class ApiKey
{
    /// <summary>Gets or sets the unique identifier for this API key record.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Gets or sets the display name of the developer.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>Gets or sets the email address of the developer (used as unique identifier).</summary>
    public string UserEmail { get; set; } = string.Empty;

    /// <summary>Gets or sets the chat handle for sending notifications (e.g., Rocket.Chat username).</summary>
    public string? ChatHandle { get; set; }

    /// <summary>Gets or sets the SHA-256 hash of the API key value.</summary>
    public string KeyHash { get; set; } = string.Empty;

    /// <summary>Gets or sets the timestamp when the key was created.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Gets or sets whether this API key is currently active and can be used.</summary>
    public bool IsActive { get; set; } = true;
}
