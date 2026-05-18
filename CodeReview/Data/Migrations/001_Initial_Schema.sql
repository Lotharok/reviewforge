-- 001_Initial_Schema.sql
-- Initial database schema for Code Review Service
-- Creates core tables: ApiKeys, ReviewJobs, ReviewFeedback

-- ApiKeys table - stores API key information for authentication
CREATE TABLE IF NOT EXISTS ApiKeys (
    Id          TEXT PRIMARY KEY,
    UserName    TEXT NOT NULL,
    UserEmail   TEXT NOT NULL,
    KeyHash     TEXT NOT NULL UNIQUE,
    ChatHandle  TEXT,
    CreatedAt   TEXT NOT NULL,
    IsActive    INTEGER NOT NULL DEFAULT 1
);

-- ReviewJobs table - main table for tracking code review requests
CREATE TABLE IF NOT EXISTS ReviewJobs (
    Id                TEXT PRIMARY KEY,
    Project           TEXT NOT NULL,
    Repository        TEXT NOT NULL,
    Branch            TEXT NOT NULL,
    TargetBranch      TEXT NOT NULL DEFAULT 'develop',
    Profile           TEXT NOT NULL,
    Status            TEXT NOT NULL DEFAULT 'Queued',
    RequestedById     TEXT NOT NULL,
    RequesterEmail    TEXT NOT NULL,
    RequesterName     TEXT NOT NULL,
    ChatHandle        TEXT,
    RequestedAt       TEXT NOT NULL,
    CompletedAt       TEXT,
    ErrorMessage      TEXT,
    ReportPath        TEXT,
    BlockerCount      INTEGER,
    ImprovementCount  INTEGER,
    MinorCount        INTEGER,
    Decision          TEXT,
    Iteration         INTEGER NOT NULL DEFAULT 1,
    IsFormal          INTEGER NOT NULL DEFAULT 1,
    Provider          TEXT,
    Model             TEXT,
    FOREIGN KEY (RequestedById) REFERENCES ApiKeys(Id)
);

-- ReviewFeedback table - stores user feedback on completed reviews
CREATE TABLE IF NOT EXISTS ReviewFeedback (
    Id              TEXT PRIMARY KEY,
    JobId           TEXT NOT NULL,
    UserEmail       TEXT NOT NULL,
    Rating          TEXT NOT NULL,
    Comment         TEXT,
    CreatedAt       TEXT NOT NULL,
    FOREIGN KEY (JobId) REFERENCES ReviewJobs(Id)
);
