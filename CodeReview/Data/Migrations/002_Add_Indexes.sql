-- 002_Add_Indexes.sql
-- Performance indexes for common query patterns

-- Index for querying jobs by project/repository/branch
CREATE INDEX IF NOT EXISTS idx_jobs_project_repo_branch
    ON ReviewJobs (Project, Repository, Branch);

-- Index for querying jobs by status and requested date (for queue management)
CREATE INDEX IF NOT EXISTS idx_jobs_status_requested
    ON ReviewJobs (Status, RequestedAt DESC);

-- Index for querying feedback by job (for displaying feedback with job details)
CREATE INDEX IF NOT EXISTS idx_feedback_job
    ON ReviewFeedback (JobId);
