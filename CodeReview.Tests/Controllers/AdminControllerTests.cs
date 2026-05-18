using CodeReview.Controllers;
using CodeReview.Data;
using CodeReview.Models;
using CodeReview.Services;
using Hangfire;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CodeReview.Tests.Controllers;

public class AdminControllerTests
{
    private readonly ApiKeyService _apiKeyService;
    private readonly Mock<IApiKeyRepository> _apiKeyRepo = new();
    private readonly Mock<IJobRepository> _jobRepo = new();
    private readonly Mock<IAcknowledgmentRepository> _ackRepo = new();
    private readonly Mock<IReviewService> _reviewService = new();
    private readonly Mock<IAuthenticationService> _authService = new();
    private readonly Mock<IBackgroundJobClient> _backgroundJobs = new();
    private readonly Mock<IHostApplicationLifetime> _lifetime = new();
    private readonly Mock<IConfiguration> _configuration = new();

    public AdminControllerTests()
    {
        _apiKeyService = new ApiKeyService(_apiKeyRepo.Object, Mock.Of<ILogger<ApiKeyService>>());
        _configuration.Setup(c => c["Admin:AdminEmail"]).Returns("admin@test.com");
    }

    private AdminController CreateSut()
    {
        return new AdminController(
            _apiKeyService,
            _apiKeyRepo.Object,
            _jobRepo.Object,
            _ackRepo.Object,
            _reviewService.Object,
            _authService.Object,
            _backgroundJobs.Object,
            _lifetime.Object,
            _configuration.Object);
    }

    [Fact]
    public async Task CreateReviewOnBehalf_WhenNotAdmin_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>()))
                .Returns(false);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.CreateReviewOnBehalf(new AdminReviewRequest
        {
            Project = "proj",
            Repository = "repo",
            Branch = "feature/x"
        });

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task CreateReviewOnBehalf_WhenServiceReturnsSuccess_ReturnsAccepted()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>()))
                .Returns(true);
        _reviewService.Setup(r => r.CreateReviewOnBehalfAsync(It.IsAny<AdminReviewRequest>()))
                .ReturnsAsync(new ReviewResult<ReviewJob>.Success(new ReviewJob
                {
                    Id = "job-1",
                    Project = "proj",
                    Repository = "repo",
                    Branch = "feature/x"
                }));

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.CreateReviewOnBehalf(new AdminReviewRequest
        {
            Project = "proj",
            Repository = "repo",
            Branch = "feature/x",
            DeveloperEmail = "dev@test.com"
        });

        var acceptedResult = Assert.IsType<AcceptedResult>(result);
        Assert.Equal(202, acceptedResult.StatusCode);
    }

    [Fact]
    public async Task CreateReviewOnBehalf_WhenDeveloperNotFound_ReturnsNotFound()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>()))
                .Returns(true);
        _reviewService.Setup(r => r.CreateReviewOnBehalfAsync(It.IsAny<AdminReviewRequest>()))
                .ReturnsAsync(new ReviewResult<ReviewJob>.Failure(
                    "Developer not found.",
                    "No active API key found for 'nonexistent@test.com'.",
                    404));

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.CreateReviewOnBehalf(new AdminReviewRequest
        {
            Project = "proj",
            Repository = "repo",
            Branch = "feature/x",
            DeveloperEmail = "nonexistent@test.com"
        });

        var problemResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(404, problemResult.StatusCode);
    }

    [Fact]
    public async Task GetReviewById_WhenNotAdmin_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>()))
                .Returns(false);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.GetReviewById("job-1");

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    // ── Acknowledge endpoints (admin) ────────────────────────────────────────

    [Fact]
    public async Task GetAcknowledgments_WhenNotAdmin_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(false);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.GetAcknowledgments("job-1");

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetAcknowledgments_WhenJobNotFound_ReturnsNotFound()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(true);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync((ReviewJob?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.GetAcknowledgments("job-1");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetAcknowledgments_WhenJobExists_ReturnsOkWithFullHistory()
    {
        var job = new ReviewJob { Id = "job-1", Project = "p", Repository = "r", Branch = "b" };
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(true);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);
        _ackRepo.Setup(r => r.GetAllForBranchAsync("p", "r", "b"))
            .ReturnsAsync(new List<FindingAcknowledgment>
            {
                new() { Id = "ack-1", FindingTitle = "Titulo", IsActive = false },
                new() { Id = "ack-2", FindingTitle = "Titulo", IsActive = true }
            });

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.GetAcknowledgments("job-1");

        var ok = Assert.IsType<OkObjectResult>(result);
        var items = Assert.IsAssignableFrom<IReadOnlyList<FindingAcknowledgment>>(ok.Value);
        Assert.Equal(2, items.Count);
    }

    [Fact]
    public async Task AdminAcknowledge_WhenNotAdmin_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(false);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AdminAcknowledge("job-1", new AcknowledgeFindingsRequest());

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task AdminAcknowledge_WhenJobNotFound_ReturnsNotFound()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(true);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync((ReviewJob?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AdminAcknowledge("job-1", new AcknowledgeFindingsRequest());

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task AdminAcknowledge_WhenJobNotCompleted_ReturnsBadRequest()
    {
        var job = new ReviewJob { Id = "job-1", Status = JobStatus.Processing };
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(true);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AdminAcknowledge("job-1", new AcknowledgeFindingsRequest());

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task AdminAcknowledge_WhenValid_ReturnsCreated()
    {
        var job = new ReviewJob
        {
            Id = "job-1", Status = JobStatus.Completed,
            Project = "p", Repository = "r", Branch = "b"
        };
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(true);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);
        _ackRepo.Setup(r => r.AddAdminApprovedAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<IEnumerable<FindingAcknowledgment>>(), It.IsAny<string>()))
            .Returns(Task.CompletedTask);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AdminAcknowledge("job-1",
            new AcknowledgeFindingsRequest { Findings = [new() { FindingTitle = "X", Reason = "Y" }] });

        Assert.IsType<CreatedResult>(result);
    }

    [Fact]
    public async Task AdminRemoveAcknowledgment_WhenNotAdmin_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(false);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.RemoveAcknowledgment("job-1", "ack-1");

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task AdminRemoveAcknowledgment_WhenAckNotFound_ReturnsNotFound()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(true);
        _ackRepo.Setup(r => r.DeactivateAsync("ack-1", It.IsAny<string>(), true)).ReturnsAsync(false);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.RemoveAcknowledgment("job-1", "ack-1");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task AdminRemoveAcknowledgment_WhenValid_ReturnsNoContent()
    {
        _authService.Setup(a => a.AuthenticateAdmin(It.IsAny<HttpContext>())).Returns(true);
        _ackRepo.Setup(r => r.DeactivateAsync("ack-1", It.IsAny<string>(), true)).ReturnsAsync(true);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.RemoveAcknowledgment("job-1", "ack-1");

        Assert.IsType<NoContentResult>(result);
    }
}
