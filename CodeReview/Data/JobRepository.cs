using System.Text;
using CodeReview.Models;
using Dapper;

namespace CodeReview.Data;

/// <summary>
/// Repository interface for managing code review jobs in the database.
/// Provides CRUD operations and query methods for ReviewJob entities.
/// </summary>
public interface IJobRepository
{
    /// <summary>Inserts a new review job into the database.</summary>
    Task<ReviewJob> InsertAsync(ReviewJob job);

    /// <summary>Retrieves a review job by its unique identifier.</summary>
    Task<ReviewJob?> GetByIdAsync(string id);

    /// <summary>Gets the latest completed review for a specific branch.</summary>
    Task<ReviewJob?> GetLatestAsync(string project, string repository, string branch);

    /// <summary>Updates the status of a review job.</summary>
    Task UpdateStatusAsync(string id, JobStatus status, string? errorMessage = null);

    /// <summary>Updates a job as completed with report details.</summary>
    Task UpdateCompletedAsync(ReviewJob job);

    /// <summary>Gets recent jobs for a specific developer email.</summary>
    Task<IEnumerable<ReviewJob>> GetByEmailAsync(string email, int limit = 20);

    /// <summary>Gets jobs for a developer with pagination and filters.</summary>
    Task<(IReadOnlyList<ReviewJob> Jobs, int Total)> GetByDeveloperAsync(
        string email, string? repository, string? branch, int page, int pageSize);

    /// <summary>Gets all jobs with admin-level details and filters.</summary>
    Task<(IReadOnlyList<ReviewJob> Jobs, int Total)> GetAdminReviewsAsync(
        string? repository, string? branch, string? requesterEmail, string? chatHandle, int page, int pageSize);

    /// <summary>Gets completed jobs within a date range for reporting.</summary>
    Task<IEnumerable<ReviewJob>> GetCompletedAsync(DateTime from, DateTime to, string? email = null);

    /// <summary>Counts the number of iterations for a specific branch.</summary>
    Task<int> CountIterationsAsync(string project, string repository, string branch);

    /// <summary>Gets aggregated statistics for a developer.</summary>
    Task<DeveloperStatsResponse> GetDeveloperStatsAsync(string email);

    /// <summary>Gets feedback submitted for a specific job.</summary>
    Task<ReviewFeedback?> GetFeedbackAsync(string jobId);

    /// <summary>Inserts feedback for a review job.</summary>
    Task InsertFeedbackAsync(ReviewFeedback feedback);
}

/// <summary>
/// Concrete implementation of IJobRepository using Dapper with SQLite.
/// Handles all data access operations for review jobs.
/// </summary>
public class JobRepository(IDbConnectionFactory connectionFactory) : IJobRepository
{
    public async Task<ReviewJob> InsertAsync(ReviewJob job)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            INSERT INTO ReviewJobs (
                Id, Project, Repository, Branch, TargetBranch, Profile, Status,
                RequestedById, RequesterEmail, RequesterName, ChatHandle,
                RequestedAt, Iteration, IsFormal, Provider, Model
            ) VALUES (
                @Id, @Project, @Repository, @Branch, @TargetBranch, @Profile, @Status,
                @RequestedById, @RequesterEmail, @RequesterName, @ChatHandle,
                @RequestedAt, @Iteration, @IsFormal, @Provider, @Model
            )
        """, new
        {
            job.Id,
            job.Project,
            job.Repository,
            job.Branch,
            job.TargetBranch,
            job.Profile,
            Status = job.Status.ToString(),
            job.RequestedById,
            job.RequesterEmail,
            job.RequesterName,
            job.ChatHandle,
            RequestedAt = job.RequestedAt.ToString("O"),
            job.Iteration,
            IsFormal = job.IsFormal ? 1 : 0,
            job.Provider,
            job.Model
        });
        return job;
    }

    public async Task<ReviewJob?> GetByIdAsync(string id)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        var row = await conn.QueryFirstOrDefaultAsync<dynamic>(
            "SELECT * FROM ReviewJobs WHERE Id = @Id",
            new { Id = id });
        return row is null ? null : MapRow(row);
    }

    public async Task<ReviewJob?> GetLatestAsync(string project, string repository, string branch)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        var row = await conn.QueryFirstOrDefaultAsync<dynamic>("""
            SELECT * FROM ReviewJobs
            WHERE Project = @Project
              AND Repository = @Repository
              AND Branch = @Branch
              AND Status = 'Completed'
            ORDER BY RequestedAt DESC
            LIMIT 1
        """, new { Project = project, Repository = repository, Branch = branch });
        return row is null ? null : MapRow(row);
    }

    public async Task UpdateStatusAsync(string id, JobStatus status, string? errorMessage = null)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            UPDATE ReviewJobs
            SET Status = @Status, ErrorMessage = @ErrorMessage
            WHERE Id = @Id
        """, new { Id = id, Status = status.ToString(), ErrorMessage = errorMessage });
    }

    public async Task UpdateCompletedAsync(ReviewJob job)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            UPDATE ReviewJobs SET
                Status = 'Completed',
                CompletedAt = @CompletedAt,
                ReportPath = @ReportPath,
                BlockerCount = @BlockerCount,
                ImprovementCount = @ImprovementCount,
                MinorCount = @MinorCount,
                Decision = @Decision,
                Model = @Model
            WHERE Id = @Id
        """, new
        {
            job.Id,
            CompletedAt = job.CompletedAt?.ToString("O"),
            job.ReportPath,
            job.BlockerCount,
            job.ImprovementCount,
            job.MinorCount,
            job.Decision,
            job.Model
        });
    }

    public async Task<IEnumerable<ReviewJob>> GetByEmailAsync(string email, int limit = 20)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        var rows = await conn.QueryAsync<dynamic>("""
            SELECT * FROM ReviewJobs
            WHERE RequesterEmail = @Email
            ORDER BY RequestedAt DESC
            LIMIT @Limit
        """, new { Email = email, Limit = limit });
        return rows.Select(MapRow);
    }

    public async Task<(IReadOnlyList<ReviewJob> Jobs, int Total)> GetByDeveloperAsync(
        string email, string? repository, string? branch, int page, int pageSize)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();

        var parameters = new DynamicParameters();
        parameters.Add("Email", email);

        var whereClause = new StringBuilder("WHERE RequesterEmail = @Email");

        if (!string.IsNullOrWhiteSpace(repository))
        {
            whereClause.Append(" AND Repository = @Repository");
            parameters.Add("Repository", repository.Trim());
        }

        if (!string.IsNullOrWhiteSpace(branch))
        {
            whereClause.Append(" AND Branch = @Branch");
            parameters.Add("Branch", branch.Trim());
        }

        var total = await conn.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) FROM ReviewJobs {whereClause}",
            parameters);

        parameters.Add("Limit", pageSize);
        parameters.Add("Offset", (page - 1) * pageSize);

        var rows = await conn.QueryAsync<dynamic>($"""
            SELECT * FROM ReviewJobs
            {whereClause}
            ORDER BY RequestedAt DESC
            LIMIT @Limit OFFSET @Offset
        """, parameters);

        return (rows.Select(MapRow).ToList(), total);
    }

    public async Task<(IReadOnlyList<ReviewJob> Jobs, int Total)> GetAdminReviewsAsync(
        string? repository, string? branch, string? requesterEmail, string? chatHandle, int page, int pageSize)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();

        var parameters = new DynamicParameters();
        var whereClause = new StringBuilder("WHERE 1 = 1");

        if (!string.IsNullOrWhiteSpace(repository))
        {
            whereClause.Append(" AND Repository = @Repository");
            parameters.Add("Repository", repository.Trim());
        }

        if (!string.IsNullOrWhiteSpace(branch))
        {
            whereClause.Append(" AND Branch = @Branch");
            parameters.Add("Branch", branch.Trim());
        }

        if (!string.IsNullOrWhiteSpace(requesterEmail))
        {
            whereClause.Append(" AND RequesterEmail = @RequesterEmail");
            parameters.Add("RequesterEmail", requesterEmail.Trim());
        }

        if (!string.IsNullOrWhiteSpace(chatHandle))
        {
            whereClause.Append(" AND ChatHandle = @ChatHandle");
            parameters.Add("ChatHandle", chatHandle.Trim());
        }

        var total = await conn.ExecuteScalarAsync<int>(
            $"SELECT COUNT(*) FROM ReviewJobs {whereClause}",
            parameters);

        parameters.Add("Limit", pageSize);
        parameters.Add("Offset", (page - 1) * pageSize);

        var rows = await conn.QueryAsync<dynamic>($"""
            SELECT * FROM ReviewJobs
            {whereClause}
            ORDER BY RequestedAt DESC
            LIMIT @Limit OFFSET @Offset
        """, parameters);

        return (rows.Select(MapRow).ToList(), total);
    }

    public async Task<IEnumerable<ReviewJob>> GetCompletedAsync(DateTime from, DateTime to, string? email = null)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        var sql = """
            SELECT * FROM ReviewJobs
            WHERE Status = 'Completed'
              AND IsFormal = 1
              AND CompletedAt >= @From
              AND CompletedAt <= @To
        """;

        if (!string.IsNullOrWhiteSpace(email))
        {
            sql += " AND RequesterEmail = @Email";
        }

        sql += " ORDER BY CompletedAt DESC";

        var rows = await conn.QueryAsync<dynamic>(sql, new
        {
            From = from.ToString("O"),
            To = to.ToString("O"),
            Email = email
        });
        return rows.Select(MapRow);
    }

    public async Task<int> CountIterationsAsync(string project, string repository, string branch)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        return await conn.ExecuteScalarAsync<int>("""
            SELECT COUNT(*) FROM ReviewJobs
            WHERE Project = @Project
              AND Repository = @Repository
              AND Branch = @Branch
              AND IsFormal = 1
              AND Status IN ('Completed', 'Processing', 'Queued')
        """, new { Project = project, Repository = repository, Branch = branch });
    }

    private record ReviewStatsRow(
        string? Decision, int? BlockerCount, int? ImprovementCount,
        int? MinorCount, string Project, string Repository,
        string Branch, int Iteration);

    private record FeedbackStatsRow(int Total, int Positive, int Negative);

    public async Task<DeveloperStatsResponse> GetDeveloperStatsAsync(string email)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();

        var jobs = (await conn.QueryAsync<ReviewStatsRow>("""
            SELECT Decision, BlockerCount, ImprovementCount, MinorCount, Project, Repository, Branch, Iteration
            FROM ReviewJobs
            WHERE RequesterEmail = @Email AND Status = 'Completed' AND IsFormal = 1
        """, new { Email = email })).ToList();

        var total = jobs.Count;
        var approved = jobs.Count(j => j.Decision == ReviewDecisions.Approved);
        var requiresChanges = jobs.Count(j => (j.Decision ?? "").Contains("cambios", StringComparison.OrdinalIgnoreCase));
        var requiresDiscussion = jobs.Count(j => (j.Decision ?? "").Contains("discusi", StringComparison.OrdinalIgnoreCase));

        // Branches that reached iteration 3
        var branchesAtLimit = jobs
            .GroupBy(j => $"{j.Project}/{j.Repository}/{j.Branch}")
            .Count(g => g.Max(j => j.Iteration) >= 3);

        // Feedback stats
        var feedbackStats = await conn.QueryFirstOrDefaultAsync<FeedbackStatsRow>("""
            SELECT
                COUNT(*) as Total,
                SUM(CASE WHEN Rating = 'positive' THEN 1 ELSE 0 END) as Positive,
                SUM(CASE WHEN Rating = 'negative' THEN 1 ELSE 0 END) as Negative
            FROM ReviewFeedback
            WHERE UserEmail = @Email
        """, new { Email = email });

        return new DeveloperStatsResponse
        {
            UserName = "", // Will be populated by caller
            UserEmail = email,
            TotalReviews = total,
            Approved = approved,
            RequiresChanges = requiresChanges,
            RequiresDiscussion = requiresDiscussion,
            ApprovalRate = total > 0 ? Math.Round((double)approved / total * 100, 1) : 0,
            AvgBlockers = total > 0 ? Math.Round(jobs.Average(j => (double)(j.BlockerCount ?? 0)), 1) : 0,
            AvgImprovements = total > 0 ? Math.Round(jobs.Average(j => (double)(j.ImprovementCount ?? 0)), 1) : 0,
            AvgMinor = total > 0 ? Math.Round(jobs.Average(j => (double)(j.MinorCount ?? 0)), 1) : 0,
            BranchesAtIterationLimit = branchesAtLimit,
            TotalFeedbackGiven = feedbackStats?.Total ?? 0,
            PositiveFeedback = feedbackStats?.Positive ?? 0,
            NegativeFeedback = feedbackStats?.Negative ?? 0
        };
    }

    public async Task<ReviewFeedback?> GetFeedbackAsync(string jobId)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        return await conn.QueryFirstOrDefaultAsync<ReviewFeedback>(
            "SELECT * FROM ReviewFeedback WHERE JobId = @JobId",
            new { JobId = jobId });
    }

    public async Task InsertFeedbackAsync(ReviewFeedback feedback)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        await conn.ExecuteAsync("""
            INSERT INTO ReviewFeedback (Id, JobId, UserEmail, Rating, Comment, CreatedAt)
            VALUES (@Id, @JobId, @UserEmail, @Rating, @Comment, @CreatedAt)
        """, new
        {
            feedback.Id,
            feedback.JobId,
            feedback.UserEmail,
            feedback.Rating,
            feedback.Comment,
            CreatedAt = feedback.CreatedAt.ToString("O")
        });
    }

    private static ReviewJob MapRow(dynamic row) => new()
    {
        Id = row.Id,
        Project = row.Project,
        Repository = row.Repository,
        Branch = row.Branch,
        TargetBranch = row.TargetBranch ?? "develop",
        Profile = row.Profile,
        Status = Enum.Parse<JobStatus>((string)row.Status),
        RequestedById = row.RequestedById,
        RequesterEmail = row.RequesterEmail,
        RequesterName = row.RequesterName,
        ChatHandle = row.ChatHandle,
        RequestedAt = DateTime.Parse((string)row.RequestedAt),
        CompletedAt = row.CompletedAt is null ? null : DateTime.Parse((string)row.CompletedAt),
        ErrorMessage = row.ErrorMessage,
        ReportPath = row.ReportPath,
        BlockerCount = (int?)row.BlockerCount,
        ImprovementCount = (int?)row.ImprovementCount,
        MinorCount = (int?)row.MinorCount,
        Decision = row.Decision,
        Iteration = (int)row.Iteration,
        IsFormal = (row.IsFormal is null) || (int)row.IsFormal == 1,
        Provider = row.Provider,
        Model = row.Model
    };
}
