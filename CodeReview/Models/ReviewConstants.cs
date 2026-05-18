namespace CodeReview.Models;

/// <summary>
/// Provides valid review profile names for code review categorization.
/// Profiles define specific criteria and rules for different project types.
/// </summary>
public static class ReviewProfiles
{
    /// <summary>Gets the set of valid profile names (case-insensitive).</summary>
    public static readonly HashSet<string> Valid = new(StringComparer.OrdinalIgnoreCase)
    {
        "multitenant", "api-netcore", "shared-library", "legacy",
        "vue-frontend", "vue-library", "vue-webcomponent"
    };
}

/// <summary>
/// Provides constant values for code review decisions.
/// Used for parsing reports and comparing review outcomes.
/// </summary>
public static class ReviewDecisions
{
    /// <summary>Decision indicating the code was approved without issues.</summary>
    public const string Approved = "Aprobado";

    /// <summary>Decision indicating the code requires changes before approval.</summary>
    public const string RequiresChanges = "Requiere cambios";

    /// <summary>Decision indicating the code requires team discussion before proceeding.</summary>
    public const string RequiresDiscussion = "Requiere discusion";
}

/// <summary>
/// Provides helper methods for file path operations.
/// Handles sanitization of directory and file names.
/// </summary>
internal static class PathHelper
{
    private static readonly HashSet<char> InvalidChars = new(Path.GetInvalidFileNameChars());

    /// <summary>
    /// Sanitizes a string by replacing invalid filename characters with underscores.
    /// Safe for use in file and directory paths.
    /// </summary>
    /// <param name="name">The string to sanitize.</param>
    /// <returns>The sanitized string with invalid characters replaced.</returns>
    public static string Sanitize(string name) =>
        string.Concat(name.Select(c => InvalidChars.Contains(c) ? '_' : c));
}
