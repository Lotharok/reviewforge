namespace CodeReview.Services.GitProviders;

/// <summary>
/// Git provider implementation for Azure DevOps (cloud and on-premise/TFS).
/// Supports both cloud format (dev.azure.com) and on-premise servers.
/// </summary>
public class AzureDevOpsGitProvider : IGitProvider
{
    private readonly string _baseUrl;
    private readonly string _organization;
    private readonly string _defaultCollection;
    private readonly string _username;
    private readonly string _pat;

    /// <summary>
    /// Gets the name of the Git provider.
    /// </summary>
    public string Name => "AzureDevOps";

    /// <summary>
    /// Gets whether this is an on-premise Azure DevOps Server (TFS) deployment.
    /// Returns false for cloud deployments (dev.azure.com or visualstudio.com).
    /// </summary>
    private bool IsOnPremise => !_baseUrl.Contains("dev.azure.com") && !_baseUrl.Contains("visualstudio.com");

    /// <summary>
    /// Initializes a new instance of the Azure DevOps Git provider.
    /// Reads configuration for base URL, organization, collection, username, and PAT.
    /// </summary>
    /// <param name="configuration">Application configuration containing Git provider settings.</param>
    public AzureDevOpsGitProvider(IConfiguration configuration)
    {
        _baseUrl = (configuration["GitProviders:AzureDevOps:BaseUrl"] ?? "https://dev.azure.com").TrimEnd('/');
        _organization = configuration["GitProviders:AzureDevOps:Organization"] ?? string.Empty;
        _defaultCollection = configuration["GitProviders:AzureDevOps:DefaultCollection"] ?? "DefaultCollection";
        _username = configuration["GitProviders:AzureDevOps:Username"] ?? string.Empty;
        _pat = configuration["GitProviders:AzureDevOps:Pat"] ?? string.Empty;
    }

    /// <summary>
    /// Builds the clone URL for an Azure DevOps repository.
    /// Supports cloud (dev.azure.com), legacy cloud (visualstudio.com), and on-premise formats.
    /// </summary>
    /// <param name="project">The project name within the organization.</param>
    /// <param name="repository">The repository name within the project.</param>
    /// <returns>The full HTTPS clone URL with authentication credentials embedded.</returns>
    public Task<string> BuildCloneUrlAsync(string project, string repository)
    {
        var host = _baseUrl.Replace("https://", "").Replace("http://", "").TrimEnd('/');
        var url = BuildCloneUrlInternal(host, project, repository);
        return Task.FromResult(url);
    }

    /// <summary>
    /// Validates the connection to Azure DevOps by checking required credentials.
    /// For on-premise servers, also validates that username is provided.
    /// </summary>
    /// <returns>True if the connection is valid with proper credentials.</returns>
    public Task<bool> ValidateConnectionAsync()
    {
        // Basic validation - check if we have required credentials
        var isValid = !string.IsNullOrWhiteSpace(_pat);

        // For on-premise, also require username
        if (IsOnPremise)
        {
            isValid = isValid && !string.IsNullOrWhiteSpace(_username);
        }

        return Task.FromResult(isValid);
    }

    private string BuildCloneUrlInternal(string host, string project, string repository)
    {
        // Azure DevOps Services (cloud): https://dev.azure.com/org/project/_git/repo
        if (host.Contains("dev.azure.com"))
        {
            var encodedUser = Uri.EscapeDataString(_username);
            var encodedPat = Uri.EscapeDataString(_pat);
            return $"https://{encodedUser}:{encodedPat}@{host}/{_organization}/{project}/_git/{repository}";
        }

        // Old cloud format: https://org.visualstudio.com/project/_git/repo
        if (host.Contains("visualstudio.com"))
        {
            var encodedUser = Uri.EscapeDataString(_username);
            var encodedPat = Uri.EscapeDataString(_pat);
            return $"https://{encodedUser}:{encodedPat}@{_organization}.visualstudio.com/{project}/_git/{repository}";
        }

        // On-premise (TFS / Azure DevOps Server): https://server/DefaultCollection/project/_git/repo
        // Authentication via http.extraHeader (more reliable than embedding credentials in URL for on-premise)
        return $"{_baseUrl}/{_defaultCollection}/{project}/_git/{repository}";
    }

    /// <summary>
    /// Gets the extra HTTP header for authentication.
    /// Used primarily for on-premise deployments where URL-embedded credentials may not work.
    /// </summary>
    public string? GetAuthHeader()
    {
        if (!IsOnPremise || string.IsNullOrWhiteSpace(_pat))
        {
            return null;
        }

        var credentials = $":{_pat}";
        return $"Authorization: Basic {Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(credentials))}";
    }
}
