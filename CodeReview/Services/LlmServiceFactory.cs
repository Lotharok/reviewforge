namespace CodeReview.Services;

/// <summary>
/// Factory interface for resolving LLM service instances by provider name.
/// Provides access to different LLM implementations (Claude, OpenCode, Qwen, Gemini).
/// </summary>
public interface ILlmServiceFactory
{
    /// <summary>Gets the LLM service instance for the specified provider.</summary>
    /// <param name="provider">The provider name (case-insensitive).</param>
    /// <returns>The LLM service implementation.</returns>
    ILlmService GetService(string provider);

    /// <summary>Gets a list of all available LLM provider names.</summary>
    /// <returns>Read-only list of provider names.</returns>
    IReadOnlyList<string> GetAvailableProviders();
}

/// <summary>
/// Concrete implementation of the LLM service factory.
/// Manages instances of all supported LLM providers and routes requests accordingly.
/// </summary>
public class LlmServiceFactory : ILlmServiceFactory
{
    private readonly Dictionary<string, ILlmService> _services;

    /// <summary>
    /// Initializes a new instance of the LLM service factory with all provider implementations.
    /// </summary>
    public LlmServiceFactory(IEnumerable<ILlmService> services)
    {
        _services = services.ToDictionary(s => s.ProviderName, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Resolves the LLM service for a specific provider.
    /// Provider matching is case-insensitive.
    /// </summary>
    /// <param name="provider">The provider name (e.g., "Claude", "OpenCode", "Qwen", "Gemini").</param>
    /// <returns>The corresponding LLM service implementation.</returns>
    /// <exception cref="ArgumentException">Thrown when the provider name is not recognized.</exception>
    public ILlmService GetService(string provider)
    {
        if (_services.TryGetValue(provider, out var service))
        {
            return service;
        }

        throw new ArgumentException($"Unknown LLM provider: {provider}. Available: {string.Join(", ", GetAvailableProviders())}");
    }

    /// <summary>
    /// Gets a list of all available LLM provider names.
    /// </summary>
    /// <returns>Read-only list containing all registered providers.</returns>
    public IReadOnlyList<string> GetAvailableProviders() => _services.Keys.ToList();
}
