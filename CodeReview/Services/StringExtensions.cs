namespace CodeReview.Services;

/// <summary>
/// Provides extension methods for string operations.
/// </summary>
internal static class StringExtensions
{
    /// <summary>
    /// Truncates a string to the specified maximum length.
    /// Appends ellipsis (...) if truncation occurs.
    /// </summary>
    /// <param name="value">The string to truncate.</param>
    /// <param name="maxLength">The maximum number of characters to keep.</param>
    /// <returns>The truncated string with ellipsis if needed, or the original string if within limit.</returns>
    public static string Truncate(this string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength] + "...";
}
