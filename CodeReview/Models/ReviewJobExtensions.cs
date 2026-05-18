namespace CodeReview.Models;

public static class ReviewJobExtensions
{
    public static ReviewJobResponse ToResponse(this ReviewJob job) => new()
    {
        JobId = job.Id,
        Status = job.Status.ToString(),
        Project = job.Project,
        Repository = job.Repository,
        Branch = job.Branch,
        TargetBranch = job.TargetBranch,
        Profile = job.Profile,
        RequestedAt = job.RequestedAt,
        CompletedAt = job.CompletedAt,
        ErrorMessage = job.ErrorMessage,
        BlockerCount = job.BlockerCount,
        ImprovementCount = job.ImprovementCount,
        MinorCount = job.MinorCount,
        Decision = job.Decision,
        Iteration = job.Iteration,
        IsFormal = job.IsFormal,
        Provider = job.Provider,
        Model = job.Model
    };

    public static AdminReviewJobResponse ToAdminResponse(this ReviewJob job) => new()
    {
        JobId = job.Id,
        Status = job.Status.ToString(),
        Project = job.Project,
        Repository = job.Repository,
        Branch = job.Branch,
        TargetBranch = job.TargetBranch,
        Profile = job.Profile,
        RequestedAt = job.RequestedAt,
        CompletedAt = job.CompletedAt,
        ErrorMessage = job.ErrorMessage,
        BlockerCount = job.BlockerCount,
        ImprovementCount = job.ImprovementCount,
        MinorCount = job.MinorCount,
        Decision = job.Decision,
        Iteration = job.Iteration,
        IsFormal = job.IsFormal,
        Provider = job.Provider,
        Model = job.Model,
        RequestedById = job.RequestedById,
        RequesterEmail = job.RequesterEmail,
        RequesterName = job.RequesterName,
        ChatHandle = job.ChatHandle,
        ReportPath = job.ReportPath
    };
}
