using CodeReview.Controllers;
using CodeReview.Data;
using CodeReview.Models;
using CodeReview.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CodeReview.Tests.Controllers;

public class ReviewsControllerTests
{
    private readonly Mock<IJobRepository> _jobRepo = new();
    private readonly Mock<IReviewService> _reviewService = new();
    private readonly Mock<IReportService> _reportService = new();
    private readonly Mock<IAcknowledgmentRepository> _ackRepo = new();
    private readonly Mock<IAuthenticationService> _authService = new();
    private readonly Mock<ILogger<ReviewsController>> _logger = new();

    private ReviewsController CreateSut() => new(
        _jobRepo.Object,
        _reviewService.Object,
        _reportService.Object,
        _ackRepo.Object,
        _authService.Object,
        _logger.Object);

    [Fact]
    public async Task CreateReview_WhenNotAuthenticated_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
                .ReturnsAsync((ApiKey?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.CreateReview(new CreateReviewRequest
        {
            Project = "proj",
            Repository = "repo",
            Branch = "feature/x"
        });

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task CreateReview_WhenServiceReturnsSuccess_ReturnsAccepted()
    {
        var developer = new ApiKey { Id = "1", UserEmail = "dev@test.com", UserName = "Dev" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
                .ReturnsAsync(developer);
        _reviewService.Setup(r => r.CreateReviewAsync(It.IsAny<CreateReviewRequest>(), It.IsAny<ApiKey>()))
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

        var result = await sut.CreateReview(new CreateReviewRequest
        {
            Project = "proj",
            Repository = "repo",
            Branch = "feature/x"
        });

        var acceptedResult = Assert.IsType<AcceptedResult>(result);
        Assert.Equal(202, acceptedResult.StatusCode);
    }

    [Fact]
    public async Task CreateReview_WhenServiceReturnsFailure_ReturnsProblem()
    {
        var developer = new ApiKey { Id = "1", UserEmail = "dev@test.com", UserName = "Dev" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
                .ReturnsAsync(developer);
        _reviewService.Setup(r => r.CreateReviewAsync(It.IsAny<CreateReviewRequest>(), It.IsAny<ApiKey>()))
                .ReturnsAsync(new ReviewResult<ReviewJob>.Failure("Invalid profile.", "Valid profiles: auto", 400));

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.CreateReview(new CreateReviewRequest
        {
            Project = "proj",
            Repository = "repo",
            Branch = "feature/x",
            Profile = "invalid"
        });

        var problemResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(400, problemResult.StatusCode);
    }

    // ── Acknowledge endpoints ────────────────────────────────────────────────

    [Fact]
    public async Task GetAcknowledgments_WhenNotAuthenticated_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync((ApiKey?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.GetAcknowledgments("job-1");

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetAcknowledgments_WhenJobNotFound_ReturnsNotFound()
    {
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(new ApiKey { UserEmail = "dev@test.com" });
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync((ReviewJob?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.GetAcknowledgments("job-1");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetAcknowledgments_WhenJobExists_ReturnsOkWithItems()
    {
        var developer = new ApiKey { UserEmail = "dev@test.com" };
        var job = new ReviewJob { Id = "job-1", Project = "p", Repository = "r", Branch = "b" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);
        _ackRepo.Setup(r => r.GetActiveForBranchAsync("p", "r", "b"))
            .ReturnsAsync(new List<FindingAcknowledgment>
            {
                new() { Id = "ack-1", FindingTitle = "Titulo", Reason = "Motivo" }
            });

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.GetAcknowledgments("job-1");

        var ok = Assert.IsType<OkObjectResult>(result);
        var body = Assert.IsType<BranchAcknowledgments>(ok.Value);
        Assert.Single(body.Items);
    }

    [Fact]
    public async Task AddAcknowledgments_WhenNotAuthenticated_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync((ApiKey?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AddAcknowledgments("job-1", new AcknowledgeFindingsRequest());

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task AddAcknowledgments_WhenJobNotCompleted_ReturnsBadRequest()
    {
        var developer = new ApiKey { UserEmail = "dev@test.com" };
        var job = new ReviewJob { Id = "job-1", Status = JobStatus.Processing, RequesterEmail = "dev@test.com" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AddAcknowledgments("job-1", new AcknowledgeFindingsRequest());

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task AddAcknowledgments_WhenJobBelongsToOtherDeveloper_ReturnsBadRequest()
    {
        var developer = new ApiKey { UserEmail = "dev@test.com" };
        var job = new ReviewJob { Id = "job-1", Status = JobStatus.Completed, RequesterEmail = "other@test.com" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AddAcknowledgments("job-1",
            new AcknowledgeFindingsRequest { Findings = [new() { FindingTitle = "X", Reason = "Y" }] });

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task AddAcknowledgments_WhenValid_ReturnsCreated()
    {
        var developer = new ApiKey { UserEmail = "dev@test.com" };
        var job = new ReviewJob
        {
            Id = "job-1", Status = JobStatus.Completed, RequesterEmail = "dev@test.com",
            Project = "p", Repository = "r", Branch = "b"
        };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);
        _ackRepo.Setup(r => r.AddAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<IEnumerable<FindingAcknowledgment>>())).Returns(Task.CompletedTask);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.AddAcknowledgments("job-1",
            new AcknowledgeFindingsRequest { Findings = [new() { FindingTitle = "X", Reason = "Y" }] });

        Assert.IsType<CreatedResult>(result);
    }

    [Fact]
    public async Task RemoveAcknowledgment_WhenNotAuthenticated_ReturnsUnauthorized()
    {
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync((ApiKey?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.RemoveAcknowledgment("job-1", "ack-1");

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task RemoveAcknowledgment_WhenJobBelongsToOtherDeveloper_ReturnsBadRequest()
    {
        var developer = new ApiKey { UserEmail = "dev@test.com" };
        var job = new ReviewJob { Id = "job-1", RequesterEmail = "other@test.com" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.RemoveAcknowledgment("job-1", "ack-1");

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task RemoveAcknowledgment_WhenAckNotFound_ReturnsNotFound()
    {
        var developer = new ApiKey { UserEmail = "dev@test.com" };
        var job = new ReviewJob { Id = "job-1", RequesterEmail = "dev@test.com" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);
        _ackRepo.Setup(r => r.DeactivateAsync("ack-1", "dev@test.com", false)).ReturnsAsync(false);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.RemoveAcknowledgment("job-1", "ack-1");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task RemoveAcknowledgment_WhenValid_ReturnsNoContent()
    {
        var developer = new ApiKey { UserEmail = "dev@test.com" };
        var job = new ReviewJob { Id = "job-1", RequesterEmail = "dev@test.com" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
            .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1")).ReturnsAsync(job);
        _ackRepo.Setup(r => r.DeactivateAsync("ack-1", "dev@test.com", false)).ReturnsAsync(true);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await sut.RemoveAcknowledgment("job-1", "ack-1");

        Assert.IsType<NoContentResult>(result);
    }

    // ── Status endpoints ─────────────────────────────────────────────────────

    [Fact]
    public async Task GetStatus_WhenJobNotFound_ReturnsNotFound()
    {
        var developer = new ApiKey { Id = "1", UserEmail = "dev@test.com", UserName = "Dev" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
                .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync(It.IsAny<string>()))
                .ReturnsAsync((ReviewJob?)null);

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.GetStatus("nonexistent");

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetStatus_WhenJobExists_ReturnsOk()
    {
        var developer = new ApiKey { Id = "1", UserEmail = "dev@test.com", UserName = "Dev" };
        _authService.Setup(a => a.AuthenticateDeveloperAsync(It.IsAny<HttpContext>()))
                .ReturnsAsync(developer);
        _jobRepo.Setup(r => r.GetByIdAsync("job-1"))
                .ReturnsAsync(new ReviewJob
                {
                    Id = "job-1",
                    Project = "proj",
                    Repository = "repo",
                    Branch = "feature/x",
                    Status = JobStatus.Completed
                });

        var sut = CreateSut();
        sut.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        var result = await sut.GetStatus("job-1");

        var okResult = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(200, okResult.StatusCode);
    }
}
