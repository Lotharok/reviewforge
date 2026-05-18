using CodeReview.Data;
using CodeReview.Models;
using CodeReview.Services;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CodeReview.Tests.Services;

public class ReviewServiceTests
{
    private readonly Mock<IJobRepository> _jobRepo = new();
    private readonly Mock<IApiKeyRepository> _apiKeyRepo = new();
    private readonly Mock<IReportService> _reportService = new();
    private readonly Mock<IEmailService> _emailService = new();
    private readonly Mock<IBackgroundJobClient> _backgroundJobs = new();
    private readonly Mock<IConfiguration> _configuration = new();
    private readonly Mock<ILogger<ReviewService>> _logger = new();

    private IReviewService CreateSut() => new ReviewService(
        _jobRepo.Object,
        _apiKeyRepo.Object,
        _reportService.Object,
        _emailService.Object,
        _backgroundJobs.Object,
        _configuration.Object,
        _logger.Object);

    [Fact]
    public async Task CreateReview_WhenIterationLimitReached_ReturnsFailure()
    {
        _jobRepo.Setup(r => r.CountIterationsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(3);

        var sut = CreateSut();
        var result = await sut.CreateReviewAsync(
            new CreateReviewRequest
            {
                Project = "proj",
                Repository = "repo",
                Branch = "feature/x"
            },
            requester: new ApiKey { Id = "1", UserEmail = "dev@test.com" });

        var failure = Assert.IsType<ReviewResult<ReviewJob>.Failure>(result);
        Assert.Equal(400, failure.StatusCode);
        Assert.Equal("Iteration limit reached.", failure.Title);
    }

    [Fact]
    public async Task CreateReview_WhenProfileInvalid_ReturnsFailure()
    {
        var sut = CreateSut();
        var result = await sut.CreateReviewAsync(
            new CreateReviewRequest
            {
                Project = "proj",
                Repository = "repo",
                Branch = "feature/x",
                Profile = "invalid-profile"
            },
            requester: new ApiKey { Id = "1", UserEmail = "dev@test.com" });

        var failure = Assert.IsType<ReviewResult<ReviewJob>.Failure>(result);
        Assert.Equal("Invalid profile.", failure.Title);
    }

    [Fact]
    public async Task CreateReview_WhenBranchEqualsTargetBranch_ReturnsFailure()
    {
        var sut = CreateSut();
        var result = await sut.CreateReviewAsync(
            new CreateReviewRequest
            {
                Project = "proj",
                Repository = "repo",
                Branch = "develop",
                TargetBranch = "develop"
            },
            requester: new ApiKey { Id = "1", UserEmail = "dev@test.com" });

        var failure = Assert.IsType<ReviewResult<ReviewJob>.Failure>(result);
        Assert.Contains("Branch cannot be empty or 'develop'", failure.Title);
    }

    [Fact]
    public async Task CreateReview_WhenValid_EnqueuesJobAndReturnsSuccess()
    {
        _jobRepo.Setup(r => r.CountIterationsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(0);
        _reportService.Setup(r => r.GetNextIteration(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns(1);
        _jobRepo.Setup(r => r.InsertAsync(It.IsAny<ReviewJob>()))
                .Returns(Task.FromResult(new ReviewJob()));

        var sut = CreateSut();
        var result = await sut.CreateReviewAsync(
            new CreateReviewRequest
            {
                Project = "proj",
                Repository = "repo",
                Branch = "feature/x"
            },
            requester: new ApiKey { Id = "1", UserEmail = "dev@test.com", UserName = "Dev", ChatHandle = "dev" });

        var success = Assert.IsType<ReviewResult<ReviewJob>.Success>(result);
        Assert.NotNull(success.Value);
        Assert.Equal("proj", success.Value.Project);
        Assert.Equal("repo", success.Value.Repository);
        Assert.Equal("feature/x", success.Value.Branch);
        Assert.Equal(1, success.Value.Iteration);
    }

    [Fact]
    public async Task CreateReview_WhenIteration3_SendsOwnerAlert()
    {
        _jobRepo.Setup(r => r.CountIterationsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(2);
        _reportService.Setup(r => r.GetNextIteration(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .Returns(3);
        _jobRepo.Setup(r => r.InsertAsync(It.IsAny<ReviewJob>()))
                .Returns(Task.FromResult(new ReviewJob()));
        _configuration.Setup(c => c["Email:OwnerEmail"]).Returns("owner@test.com");

        var sut = CreateSut();
        var result = await sut.CreateReviewAsync(
            new CreateReviewRequest
            {
                Project = "proj",
                Repository = "repo",
                Branch = "feature/x"
            },
            requester: new ApiKey { Id = "1", UserEmail = "dev@test.com", UserName = "Dev" });

        Assert.IsType<ReviewResult<ReviewJob>.Success>(result);

        _emailService.Verify(e => e.SendRawAsync(
            It.Is<IEnumerable<string>>(r => r.Contains("owner@test.com")),
            It.IsAny<string>(),
            It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task CreateReviewOnBehalf_WhenDeveloperNotFound_ReturnsFailure()
    {
        _apiKeyRepo.Setup(r => r.FindByChatHandleAsync(It.IsAny<string>()))
                .ReturnsAsync((ApiKey?)null);
        _apiKeyRepo.Setup(r => r.FindByEmailAsync(It.IsAny<string>()))
                .ReturnsAsync((ApiKey?)null);

        var sut = CreateSut();
        var result = await sut.CreateReviewOnBehalfAsync(new AdminReviewRequest
        {
            Project = "proj",
            Repository = "repo",
            Branch = "feature/x",
            ChatHandle = "nonexistent"
        });

        var failure = Assert.IsType<ReviewResult<ReviewJob>.Failure>(result);
        Assert.Equal(404, failure.StatusCode);
        Assert.Equal("Developer not found.", failure.Title);
    }
}
