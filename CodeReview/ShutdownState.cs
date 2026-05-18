namespace CodeReview;

/// <summary>
/// Tracks application shutdown state to reject new requests during graceful shutdown.
/// </summary>
public class ShutdownState
{
    private volatile bool _isShuttingDown;

    /// <summary>
    /// True when application is shutting down (after ApplicationStopping is fired).
    /// </summary>
    public bool IsShuttingDown
    {
        get => _isShuttingDown;
        set => _isShuttingDown = value;
    }
}
