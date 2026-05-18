namespace CodeReview.Models;

/// <summary>
/// Discriminated union for results of operations that can succeed or fail.
/// </summary>
/// <typeparam name="T">The type of the success value.</typeparam>
public abstract record ReviewResult<T>
{
    /// <summary>Represents a successful result with an associated value.</summary>
    /// <param name="Value">The result value.</param>
    public sealed record Success(T Value) : ReviewResult<T>;

    /// <summary>Represents a failed result with error details.</summary>
    /// <param name="Title">A brief description of the error.</param>
    /// <param name="Detail">Optional detailed explanation of the error.</param>
    /// <param name="StatusCode">The HTTP status code to return (default: 400).</param>
    public sealed record Failure(string Title, string? Detail = null, int StatusCode = 400) : ReviewResult<T>;
}
