-- 004_Add_Finding_Acknowledgments.sql
-- Stores developer and admin acknowledgments for code review findings.
-- Developer acknowledgments (AdminApproved = 0) can be superseded by new submissions (IsActive = 0).
-- Admin acknowledgments (AdminApproved = 1) are permanent and never superseded.

CREATE TABLE IF NOT EXISTS FindingAcknowledgments (
    Id              TEXT PRIMARY KEY,
    JobId           TEXT NOT NULL,
    Project         TEXT NOT NULL,
    Repository      TEXT NOT NULL,
    Branch          TEXT NOT NULL,
    FindingTitle    TEXT NOT NULL,
    Reason          TEXT NOT NULL,
    Category        TEXT,
    AcknowledgedBy  TEXT NOT NULL,
    AcknowledgedAt  TEXT NOT NULL,
    IsActive        INTEGER NOT NULL DEFAULT 1,
    AdminApproved   INTEGER NOT NULL DEFAULT 0,
    ApprovedBy      TEXT,
    ApprovedAt      TEXT,
    FOREIGN KEY (JobId) REFERENCES ReviewJobs(Id)
);

CREATE INDEX IF NOT EXISTS IX_FindingAcknowledgments_Branch
    ON FindingAcknowledgments (Project, Repository, Branch, IsActive, AdminApproved);

CREATE INDEX IF NOT EXISTS IX_FindingAcknowledgments_JobId
    ON FindingAcknowledgments (JobId);
