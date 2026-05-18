using CodeReview.Models;
using Dapper;

namespace CodeReview.Data;

/// <summary>
/// Manages persistence of finding acknowledgments.
/// </summary>
public interface IAcknowledgmentRepository
{
    /// <summary>
    /// Appends new developer acknowledgments to the branch. Does not affect existing ones.
    /// </summary>
    Task AddAsync(string jobId, string project, string repository, string branch,
        IEnumerable<FindingAcknowledgment> items);

    /// <summary>
    /// Soft-deletes an acknowledgment by setting IsActive = 0.
    /// Returns false if the record does not exist or is admin-approved (cannot be deactivated by developer).
    /// </summary>
    Task<bool> DeactivateAsync(string id, string owner, bool allowAdminApproved = false);

    /// <summary>
    /// Inserts admin-approved acknowledgments for a branch.
    /// These are permanent and will not be deactivated by future developer submissions.
    /// </summary>
    Task AddAdminApprovedAsync(string jobId, string project, string repository, string branch,
        IEnumerable<FindingAcknowledgment> items, string adminEmail);

    /// <summary>
    /// Returns all active acknowledgments for a branch:
    /// active developer submissions + all admin-approved records.
    /// </summary>
    Task<IReadOnlyList<FindingAcknowledgment>> GetActiveForBranchAsync(
        string project, string repository, string branch);

    /// <summary>
    /// Returns all acknowledgments for a branch — active, inactive (superseded), and admin-approved.
    /// Intended for admin audit views.
    /// </summary>
    Task<IReadOnlyList<FindingAcknowledgment>> GetAllForBranchAsync(
        string project, string repository, string branch);

    /// <summary>
    /// Returns all acknowledgments (active and historic) for a specific job.
    /// </summary>
    Task<IReadOnlyList<FindingAcknowledgment>> GetByJobIdAsync(string jobId);
}

/// <summary>
/// Dapper-based implementation of IAcknowledgmentRepository using SQLite.
/// </summary>
public class AcknowledgmentRepository(IDbConnectionFactory connectionFactory) : IAcknowledgmentRepository
{
    public async Task AddAsync(string jobId, string project, string repository, string branch,
        IEnumerable<FindingAcknowledgment> items)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();

        // Fetch active titles to avoid inserting duplicates
        var activeTitles = (await conn.QueryAsync<string>("""
            SELECT FindingTitle FROM FindingAcknowledgments
            WHERE Project = @Project AND Repository = @Repository AND Branch = @Branch AND IsActive = 1
        """, new { Project = project, Repository = repository, Branch = branch }, tx))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items.Where(i => !activeTitles.Contains(i.FindingTitle)))
        {
            await conn.ExecuteAsync("""
                INSERT INTO FindingAcknowledgments
                    (Id, JobId, Project, Repository, Branch, FindingTitle, Reason, Category,
                     AcknowledgedBy, AcknowledgedAt, IsActive, AdminApproved, ApprovedBy, ApprovedAt)
                VALUES
                    (@Id, @JobId, @Project, @Repository, @Branch, @FindingTitle, @Reason, @Category,
                     @AcknowledgedBy, @AcknowledgedAt, 1, 0, NULL, NULL)
            """, new
            {
                item.Id,
                JobId = jobId,
                Project = project,
                Repository = repository,
                Branch = branch,
                item.FindingTitle,
                item.Reason,
                item.Category,
                item.AcknowledgedBy,
                AcknowledgedAt = item.AcknowledgedAt.ToString("O")
            }, tx);
        }

        tx.Commit();
    }

    public async Task<bool> DeactivateAsync(string id, string owner, bool allowAdminApproved = false)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();

        var sql = allowAdminApproved
            ? "UPDATE FindingAcknowledgments SET IsActive = 0 WHERE Id = @Id AND IsActive = 1"
            : "UPDATE FindingAcknowledgments SET IsActive = 0 WHERE Id = @Id AND IsActive = 1 AND AdminApproved = 0 AND AcknowledgedBy = @Owner";

        var affected = await conn.ExecuteAsync(sql, new { Id = id, Owner = owner });
        return affected > 0;
    }

    public async Task AddAdminApprovedAsync(string jobId, string project, string repository, string branch,
        IEnumerable<FindingAcknowledgment> items, string adminEmail)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();
        using var tx = conn.BeginTransaction();

        var now = DateTime.UtcNow.ToString("O");

        foreach (var item in items)
        {
            await conn.ExecuteAsync("""
                INSERT INTO FindingAcknowledgments
                    (Id, JobId, Project, Repository, Branch, FindingTitle, Reason, Category,
                     AcknowledgedBy, AcknowledgedAt, IsActive, AdminApproved, ApprovedBy, ApprovedAt)
                VALUES
                    (@Id, @JobId, @Project, @Repository, @Branch, @FindingTitle, @Reason, @Category,
                     @AcknowledgedBy, @AcknowledgedAt, 1, 1, @ApprovedBy, @ApprovedAt)
            """, new
            {
                item.Id,
                JobId = jobId,
                Project = project,
                Repository = repository,
                Branch = branch,
                item.FindingTitle,
                item.Reason,
                item.Category,
                AcknowledgedBy = item.AcknowledgedBy,
                AcknowledgedAt = item.AcknowledgedAt.ToString("O"),
                ApprovedBy = adminEmail,
                ApprovedAt = now
            }, tx);
        }

        tx.Commit();
    }

    public async Task<IReadOnlyList<FindingAcknowledgment>> GetActiveForBranchAsync(
        string project, string repository, string branch)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();

        var rows = await conn.QueryAsync<dynamic>("""
            SELECT * FROM FindingAcknowledgments
            WHERE Project = @Project
              AND Repository = @Repository
              AND Branch = @Branch
              AND IsActive = 1
            ORDER BY AdminApproved DESC, AcknowledgedAt DESC
        """, new { Project = project, Repository = repository, Branch = branch });

        return rows.Select(MapRow).ToList();
    }

    public async Task<IReadOnlyList<FindingAcknowledgment>> GetAllForBranchAsync(
        string project, string repository, string branch)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();

        var rows = await conn.QueryAsync<dynamic>("""
            SELECT * FROM FindingAcknowledgments
            WHERE Project = @Project
              AND Repository = @Repository
              AND Branch = @Branch
            ORDER BY AdminApproved DESC, AcknowledgedAt DESC
        """, new { Project = project, Repository = repository, Branch = branch });

        return rows.Select(MapRow).ToList();
    }

    public async Task<IReadOnlyList<FindingAcknowledgment>> GetByJobIdAsync(string jobId)
    {
        using var conn = connectionFactory.Create();
        await conn.OpenAsync();

        var rows = await conn.QueryAsync<dynamic>(
            "SELECT * FROM FindingAcknowledgments WHERE JobId = @JobId ORDER BY AcknowledgedAt",
            new { JobId = jobId });

        return rows.Select(MapRow).ToList();
    }

    private static FindingAcknowledgment MapRow(dynamic row) => new()
    {
        Id = row.Id,
        JobId = row.JobId,
        Project = row.Project,
        Repository = row.Repository,
        Branch = row.Branch,
        FindingTitle = row.FindingTitle,
        Reason = row.Reason,
        Category = row.Category,
        AcknowledgedBy = row.AcknowledgedBy,
        AcknowledgedAt = DateTime.Parse((string)row.AcknowledgedAt),
        IsActive = (int)row.IsActive == 1,
        AdminApproved = (int)row.AdminApproved == 1,
        ApprovedBy = row.ApprovedBy,
        ApprovedAt = row.ApprovedAt is null ? null : DateTime.Parse((string)row.ApprovedAt)
    };
}
