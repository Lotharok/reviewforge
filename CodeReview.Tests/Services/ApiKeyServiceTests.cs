using CodeReview.Data;
using CodeReview.Models;
using CodeReview.Services;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CodeReview.Tests.Services;

public class ApiKeyServiceTests
{
    private readonly Mock<IApiKeyRepository> _repository;
    private readonly Mock<ILogger<ApiKeyService>> _logger;
    private readonly ApiKeyService _service;

    public ApiKeyServiceTests()
    {
        _repository = new Mock<IApiKeyRepository>();
        _logger = new Mock<ILogger<ApiKeyService>>();
        _service = new ApiKeyService(_repository.Object, _logger.Object);
    }

    [Fact]
    public void Constructor_WithValidDependencies_CreatesInstance()
    {
        Assert.NotNull(_service);
    }

    [Fact]
    public async Task ValidateAsync_WhenKeyNotFound_ReturnsNull()
    {
        // Arrange
        var hash = ComputeHash("unknown-key");
        _repository.Setup(r => r.FindByHashAsync(hash)).ReturnsAsync((ApiKey?)null);

        // Act
        var result = await _service.ValidateAsync("unknown-key");

        // Assert
        Assert.Null(result);
        _repository.Verify(r => r.FindByHashAsync(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ValidateAsync_WhenKeyIsActive_ReturnsApiKey()
    {
        // Arrange
        var plainKey = "cr_test123";
        var hash = ComputeHash(plainKey);
        var key = new ApiKey
        {
            Id = "test-key",
            UserName = "Test User",
            UserEmail = "test@example.com",
            KeyHash = hash,
            IsActive = true
        };
        _repository.Setup(r => r.FindByHashAsync(hash)).ReturnsAsync(key);

        // Act
        var result = await _service.ValidateAsync(plainKey);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("test@example.com", result.UserEmail);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task ValidateAsync_WhenKeyIsInactive_ReturnsNull()
    {
        // Arrange
        var plainKey = "cr_inactive";
        var hash = ComputeHash(plainKey);

        // Note: FindByHashAsync only returns active keys (IsActive = 1)
        // So when a key exists but is inactive, the repository returns null
        _repository.Setup(r => r.FindByHashAsync(hash)).ReturnsAsync((ApiKey?)null);

        // Act
        var result = await _service.ValidateAsync(plainKey);

        // Assert
        Assert.Null(result);
    }

    private static string ComputeHash(string key)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var bytes = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(bytes).ToLower();
    }
}
