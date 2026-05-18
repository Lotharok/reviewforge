# AGENTS.md - Code Review Service

This file provides guidance for agentic coding agents operating in this repository.

## Project Overview

- **Project**: Code Review Service - API that automates code reviews using LLM CLIs (Claude, OpenCode, Qwen, Gemini) for Git projects (Azure DevOps supported; GitHub, GitLab, Bitbucket planned via `IGitProvider`)
- **Stack**: ASP.NET Core .NET 10, Dapper + SQLite, Hangfire, Serilog
- **Structure**: Main project (`CodeReview/`) with Controllers, Services, Data, Models, and Skills; Test project (`CodeReview.Tests/`)

## Build/Lint/Test Commands

### Build
```bash
# Build the project
dotnet build

# Build in Release mode
dotnet build -c Release

# Publish for deployment
dotnet publish -c Release -o <output-path>
```

### Run
```bash
# Run in Development mode
dotnet run --project CodeReview

# Run with specific URL
dotnet run --project CodeReview --urls "http://0.0.0.0:5050"
```

### Clean
```bash
# Clean build artifacts
dotnet clean

# Remove all bin/obj folders
Get-ChildItem -Recurse -Directory -Filter bin,obj | Remove-Item -Recurse -Force
```

### Test
```bash
# Run all tests
dotnet test

# Run a single test
dotnet test --filter "FullyQualifiedName~TestClassName.TestMethodName"

# Run tests with coverage
dotnet test --collect:"XPlat Code Coverage"
```

### Database
```bash
# SQLite database is created automatically on first run
# Location: configured in appsettings.json (Database:Path)
```

### Docker
Dockerfile and docker-compose support is planned. All configuration can be overridden via environment variables for containerized deployments.

## Code Style Guidelines

### General Style
- **C# Version**: 12+ (uses primary constructors, file-scoped namespaces, raw string literals)
- **Nullable**: Enabled (`<Nullable>enable</Nullable>` in csproj)
- **Implicit Usings**: Enabled
- **Target Framework**: net10.0

### File Structure
```
CodeReview/
├── Controllers/ # API endpoints (ReviewsController, AdminController)
├── Services/ # Business logic (ReviewProcessor, GitService, etc.)
├── Data/ # Repositories and database (JobRepository, ApiKeyRepository)
├── Models/ # DTOs, entities, enums (ReviewJob, Requests, Responses)
├── Program.cs # Application entry point and DI configuration
└── Skills/ # Code review skill definitions (prompt templates, criteria)
CodeReview.Tests/
├── Controllers/ # Controller tests (AdminControllerTests, ReviewsControllerTests)
└── Services/ # Service tests (ApiKeyServiceTests, ReportServiceTests, ReviewServiceTests)
```

### Naming Conventions
| Element | Convention | Example |
|---------|------------|---------|
| Class/Record | PascalCase | `ReviewJob`, `ApiKeyService` |
| Interface | IPascalCase | `IJobRepository`, `ILlmService` |
| Method | PascalCase | `GetByIdAsync`, `ProcessJobAsync` |
| Property | PascalCase | `DeveloperEmail`, `JobStatus` |
| Private field (traditional) | _camelCase | `_connectionFactory`, `_workDir` |
| Parameter | camelCase | `jobId`, `developerEmail` |
| Local variable | camelCase | `workDir`, `existingIterations` |
| Constant | PascalCase | `MaxRetryCount`, `DefaultBranch` |
| Enum member | PascalCase | `JobStatus.Queued` |

**Note:** Primary constructor parameters are used directly (no underscore prefix):
```csharp
// Primary constructor - parameters used directly in methods
public class ReviewProcessor(
    IConfiguration configuration,
    IJobRepository jobRepository,
    ILogger<ReviewProcessor> logger)
{
    public async Task ProcessJobAsync(string jobId)
    {
        var job = await jobRepository.GetByIdAsync(jobId); // ✅ Direct use
    }
}

// Traditional constructor - private fields with underscore
public class OldStyleService
{
    private readonly IJobRepository _jobRepository;
    public OldStyleService(IJobRepository jobRepository) => _jobRepository = jobRepository;
}

### File-Scoped Namespaces
```csharp
// ✅ Use file-scoped namespace
namespace CodeReview.Services;

public class MyService { }

// ❌ Don't use block-scoped namespace
namespace CodeReview.Services
{
    public class MyService { }
}
```

### Imports/Using Statements
```csharp
// Order imports by:
1. System namespaces (System, System.Collections.Generic, etc.)
2. Third-party (Hangfire, Serilog, Dapper, Microsoft)
// 3. Project namespaces (CodeReview, CodeReview.Data, CodeReview.Models, CodeReview.Services)

// ✅ Grouped and sorted
using System.ComponentModel.DataAnnotations;
using CodeReview.Data;
using CodeReview.Models;
using Hangfire;
using Microsoft.AspNetCore.Mvc;
```

### Async/Await
```csharp
// ✅ Always use async/await - never .Result or .Wait()
// ✅ Async methods should be named with Async suffix
public async Task<ReviewJob> GetByIdAsync(string jobId, CancellationToken ct)
{
    var job = await jobRepository.GetByIdAsync(jobId, ct);
    return job ?? throw new KeyNotFoundException($"Job {jobId} not found");
}

// ❌ NEVER do this - causes deadlock
var result = SomeAsyncMethod().Result;
```

### Null Safety
```csharp
// ✅ Use nullable reference types and pattern matching
if (job is null)
    return this.NotFound();

if (developer is not null)
{
    // developer is narrowed here
}

// ✅ Null-conditional operator
var name = user?.Address?.City?.Name;

// ✅ Check for null with is
if (existing is not null)
    return this.Conflict();
```

### Pattern Matching
```csharp
// ✅ Modern pattern matching
if (rating is not "positive" and not "negative")
    return BadRequest();

// ✅ Switch expression with pattern
var statusText = job.Status switch
{
    JobStatus.Queued => "Queued",
    JobStatus.Processing => "Processing",
    JobStatus.Completed => "Completed",
    JobStatus.Failed => "Failed",
    _ => throw new ArgumentOutOfRangeException(nameof(job.Status))
};
```

### String Handling
```csharp
// ✅ Raw string literals for multi-line strings
var html = """
    <html><body>
        <h1>Title</h1>
    </body></html>
    """;

// ✅ String interpolation with inline expressions
_logger.LogInformation("Job {JobId} completed: {Decision}", jobId, decision);

// ✅ String.IsNullOrWhiteSpace check
if (string.IsNullOrWhiteSpace(request.Branch))

// ✅ Use nameof() for property names
if (argument is null) throw new ArgumentNullException(nameof(argument));
```

### Error Handling
```csharp
// ✅ Log before re-throwing in background jobs
catch (Exception ex)
{
    _logger.LogError(ex, "Job {JobId} failed", jobId);
    // Re-throw so Hangfire marks job as Failed
    throw;
}

// ✅ Specific exception handling
catch (HttpRequestException ex)
{
    // Handle network errors
    _logger.LogWarning(ex, "Network error calling external API");
}
catch (InvalidOperationException ex)
{
    // Handle business logic errors
    return BadRequest(new ProblemDetails { Title = ex.Message });
}

// ✅ Try-catch in finally for cleanup (don't throw in finally)
finally
{
    if (workDir is not null)
        gitService.Cleanup(workDir);
}
```

### Logging Conventions
```csharp
// ✅ Use structured logging with message templates
_logger.LogInformation("Processing job {JobId}: {Collection}/{Repo}/{Branch}",
    jobId, job.Collection, job.Repository, job.Branch);

_logger.LogWarning(ex, "Could not send notification for {JobId}", jobId);

// ❌ Don't use string concatenation in logs
_logger.LogInformation("Job " + jobId + " failed"); // Hard to parse
```

### API Controller Patterns
```csharp
// ✅ Use primary constructor with controller
[ApiController]
[Route("api/reviews")]
public class ReviewsController(
    IJobRepository jobRepository,
    ApiKeyService apiKeyService) : ControllerBase
{
    // ✅ Use this.BadRequest(), this.NotFound() extension methods
    if (!this.ModelState.IsValid)
        return this.BadRequest(this.ModelState);
    
    return this.Accepted(response);
    return this.Ok(result);
}

// ✅ XML documentation for public APIs
/// <summary>
/// Retrieves a user by their unique identifier.
/// </summary>
/// <param name="jobId">The job's unique identifier.</param>
/// <returns>The job details if found.</returns>
[HttpGet("{jobId}")]
[ProducesResponseType<ReviewJobResponse>(200)]
[ProducesResponseType<ProblemDetails>(404)]
public async Task<IActionResult> GetStatus(string jobId)

// ✅ Use ProblemDetails for error responses
return this.NotFound(new ProblemDetails { Title = $"Job {jobId} not found." });
```

### HTTP Response Patterns
```csharp
// ✅ Return 202 Accepted for async operations
return this.Accepted(response);

// ✅ Return 201 Created with location
return this.Created($"/api/reviews/{jobId}/feedback", new { ... });

// ✅ Return 204 NoContent for void operations
return this.NoContent();

// ✅ Return proper status codes
return this.Unauthorized(new ProblemDetails { Title = "Invalid API key" });
return this.BadRequest(new ProblemDetails { Title = "Invalid input" });
```

### Resource Management
```csharp
// ✅ Always use using statements for IDisposable
using var connection = connectionFactory.Create();
await connection.ExecuteAsync(sql);

// ✅ File operations with using
await using var stream = new FileStream(path, FileMode.Open);
```

### Collection Patterns
```csharp
// ✅ Use collection expressions
var patterns = new[]
{
    "# Code Review Report",
    "# Code Review"
};

// ✅ Use HashSet for lookups
var validProfiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "multitenant", "api-netcore", "shared-library"
};

// ✅ Use ToList() to avoid multiple enumeration
var list = items.ToList();
foreach (var item in list) { }
```

### Database Access (Dapper)
```csharp
// ✅ Use parameterized queries - NEVER string concatenation
await connection.ExecuteAsync(
    "INSERT INTO ReviewJobs (Id, Collection, Repository) VALUES (@Id, @Collection, @Repository)",
    job);

// ✅ Raw SQL with string interpolation for schema (NOT user data)
await connection.ExecuteAsync("""
    CREATE TABLE IF NOT EXISTS ApiKeys (
        Id TEXT PRIMARY KEY,
        DeveloperName TEXT NOT NULL
    );
    """);
```

### Configuration
```csharp
// ✅ Use IConfiguration with indexer
var dbPath = builder.Configuration["Database:Path"] ?? "codereview.db";

// ✅ Use Options pattern for complex config sections
builder.Services.Configure<LlmProviderOptions>(
    LlmProviderNames.Claude,
    builder.Configuration.GetSection($"{LlmProviderOptions.SectionName}:{LlmProviderNames.Claude}"));
```

### Constants and Magic Values
```csharp
// ✅ Define constants for meaningful values
private const int MaxIterations = 3;
private const string DefaultBranch = "develop";

// ❌ Avoid magic numbers/strings
if (iteration >= 3)  // What does 3 mean?
if (role == "adm")  // What does "adm" mean?
```

## Code Review Criteria

The codebase uses a skill-based code review system. When reviewing C# code, apply criteria from:
- `CodeReview/Skills/code-review/references/base-csharp.md` - Base C# criteria (security, async patterns, null safety)
- `CodeReview/Skills/code-review/references/profile-api-netcore.md` - .NET Core API specific criteria

Key review areas:
- **BLOCKER**: SQL injection, hardcoded secrets, async deadlocks, empty catch blocks
- **IMPROVEMENT**: Missing validation, N+1 queries, performance issues, magic values
- **MINOR**: Naming, documentation, code style inconsistencies

## Common Patterns in This Codebase

### Background Job Processing (Hangfire)
```csharp
// Enqueue a background job
backgroundJobClient.Enqueue<ReviewProcessor>(p => p.ProcessJobAsync(job.Id, CancellationToken.None));

// Job processor pattern with try-catch-throw for failure tracking
public async Task ProcessJobAsync(string jobId, CancellationToken ct)
{
    try
    {
        // Process...
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Job {JobId} failed", jobId);
        await jobRepository.UpdateStatusAsync(jobId, JobStatus.Failed, ex.Message);
        throw; // Re-throw so Hangfire marks as Failed
    }
}
```

### Repository Pattern
```csharp
public interface IJobRepository
{
    Task<ReviewJob?> GetByIdAsync(string jobId);
    Task InsertAsync(ReviewJob job);
    Task UpdateStatusAsync(string jobId, JobStatus status, string? error = null);
}

public class JobRepository : IJobRepository
{
    private readonly IDbConnectionFactory _connectionFactory;
    public JobRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }
}
```

### Service Factory Pattern
```csharp
public interface ILlmServiceFactory
{
    ILlmCliService GetService(string provider);
}

public class LlmServiceFactory : ILlmServiceFactory
{
    private readonly Dictionary<string, Func<ILlmCliService>> _services;
    public LlmServiceFactory(
        ClaudeCliService claude,
        OpenCodeCliService openCode,
        QwenCliService qwen,
        GeminiCliService gemini)
    {
        _services = new Dictionary<string, Func<ILlmCliService>>(StringComparer.OrdinalIgnoreCase)
        {
            [LlmProviderNames.Claude] = () => claude,
            [LlmProviderNames.OpenCode] = () => openCode,
            // ...
        };
    }
}
```

## Git Conventions

- Branch names: `feature/JIRA-123-description` or `fix/bug-description`
- Commit messages: Imperative mood ("Add feature" not "Added feature")
- This project uses Hangfire for background processing, not GitHub Actions

## Deployment Notes

- IIS: Requires ASP.NET Core Hosting Bundle for .NET 10
- Application Pool identity needs Modify permissions on `data/`, `reports/`, `workdir/`, `logs/` directories
- SQLite database file needs write permissions
- See README.md for full deployment instructions (IIS, Docker, Windows Service)
