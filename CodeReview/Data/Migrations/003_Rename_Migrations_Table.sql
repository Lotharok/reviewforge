-- 003_Rename_Migrations_Table.sql
-- Rename migrations history table to avoid collision with EF Core
-- Changes __EFMigrationsHistory to __MigrationsHistory

-- Step 1: Create new table with same structure
CREATE TABLE IF NOT EXISTS __MigrationsHistory (
    MigrationId TEXT PRIMARY KEY,
    AppliedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

-- Step 2: Copy existing data (IGNORE duplicates for idempotency)
INSERT OR IGNORE INTO __MigrationsHistory (MigrationId, AppliedAt)
SELECT MigrationId, AppliedAt FROM __EFMigrationsHistory;

-- Step 3: Drop old table
DROP TABLE IF EXISTS __EFMigrationsHistory;
