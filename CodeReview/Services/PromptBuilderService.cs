namespace CodeReview.Services;

/// <summary>
/// Builds prompts for LLM-based code reviews.
/// Constructs minimal prompts with references to working directory files.
/// </summary>
public class PromptBuilderService(
    IConfiguration configuration,
    ILogger<PromptBuilderService> logger) : IPromptBuilderService
{
    private readonly string _reviewDir = Path.Combine(
        configuration["Skills:Directory"] ?? Path.Combine(AppContext.BaseDirectory, "Skills"),
        "code-review");

    private readonly int _maxChunkChars = configuration.GetValue<int>("Review:MaxChunkChars", 250_000);

    private static readonly HashSet<string> VueProfiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "vue-frontend", "vue-library", "vue-webcomponent"
    };

    // ── Public API ───────────────────────────────────────────────────────────

    /// <summary>
    /// Builds one or more prompts to be passed to Claude.
    /// If the diff fits in a single chunk, returns one prompt.
    /// If it exceeds the threshold, returns multiple chunk prompts (without global scan — that's handled by the caller).
    /// </summary>
    public IReadOnlyList<string> BuildChunks(string profile, string branch, string baseBranch, string diff, string? previousReportContent = null)
    {
        var header = BuildCriteriaHeader(profile, branch, baseBranch, diff, previousReportContent);
        var diffChunks = SplitDiffIntoChunks(diff, this._maxChunkChars);

        if (diffChunks.Count == 1)
        {
            var prompt = header
                + "```diff\n" + diffChunks[0] + "\n```\n\n"
                + "Generate the complete code review report now.\n";
            return new List<string> { prompt };
        }

        // Multi-chunk fallback (used when caller doesn't do two-pass)
        var globalManifest = BuildGlobalFileManifest(diff);
        var chunkTemplate = ReadPrompt("chunk-context.md");
        var prompts = new List<string>(diffChunks.Count);

        for (int i = 0; i < diffChunks.Count; i++)
        {
            var chunkCtx = chunkTemplate
                .Replace("{chunk_number}", (i + 1).ToString())
                .Replace("{chunk_total}", diffChunks.Count.ToString())
                .Replace("{global_manifest}", globalManifest);

            var prompt = header + chunkCtx + "\n"
                + "```diff\n" + diffChunks[i] + "\n```\n\n"
                + "Generate the code review report for this chunk now. Focus on the files above but note any cross-file concerns you can infer from the global manifest.\n";
            prompts.Add(prompt);
        }

        return prompts;
    }

    /// <summary>
    /// Builds a quick-scan prompt for the first pass in the two-pass approach.
    /// Analyzes the full diff at a high level to detect cross-file concerns.
    /// </summary>
    public string BuildGlobalScanPrompt(string profile, string branch, string baseBranch, string diff)
    {
        var scanDiff = diff.Length > 500_000
            ? diff[..500_000] + "\n\n[... diff truncado para escaneo rapido ...]"
            : diff;

        return ReadPrompt("global-scan.md")
            .Replace("{branch}", branch)
            .Replace("{baseBranch}", baseBranch)
            .Replace("{profile}", profile)
            .Replace("{diff}", scanDiff);
    }

    /// <summary>
    /// Builds chunk prompts enriched with global scan observations (second pass of two-pass approach).
    /// </summary>
    public IReadOnlyList<string> BuildChunksWithGlobalContext(
        string profile, string branch, string baseBranch, string diff,
        string globalScanObservations, string? previousReportContent = null)
    {
        var header = BuildCriteriaHeader(profile, branch, baseBranch, diff, previousReportContent);
        var diffChunks = SplitDiffIntoChunks(diff, this._maxChunkChars);
        var globalManifest = BuildGlobalFileManifest(diff);

        var chunkTemplate = ReadPrompt("chunk-context.md");
        var observationsTemplate = ReadPrompt("chunk-global-observations.md");

        var prompts = new List<string>(diffChunks.Count);

        for (int i = 0; i < diffChunks.Count; i++)
        {
            var chunkCtx = chunkTemplate
                .Replace("{chunk_number}", (i + 1).ToString())
                .Replace("{chunk_total}", diffChunks.Count.ToString())
                .Replace("{global_manifest}", globalManifest);

            var obsCtx = observationsTemplate
                .Replace("{global_observations}", globalScanObservations);

            var prompt = header + chunkCtx + "\n" + obsCtx + "\n"
                + "```diff\n" + diffChunks[i] + "\n```\n\n"
                + "Generate the code review report for this chunk now.\n";
            prompts.Add(prompt);
        }

        return prompts;
    }

    /// <summary>
    /// Builds the consolidation prompt to merge multiple chunk reports into one.
    /// </summary>
    public string BuildConsolidator(IReadOnlyList<string> chunkReports, string branch, string baseBranch, string profile)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < chunkReports.Count; i++)
        {
            sb.AppendLine($"### --- BEGIN REPORT CHUNK {i + 1} ---");
            sb.AppendLine(chunkReports[i]);
            sb.AppendLine($"### --- END REPORT CHUNK {i + 1} ---");
            sb.AppendLine();
        }

        return ReadPrompt("consolidator.md")
            .Replace("{chunks}", sb.ToString());
    }

    /// <summary>
    /// Builds a minimal prompt that instructs the agent to follow instructions.md.
    /// All context (diff, criteria, iteration) is in files in the working directory.
    /// </summary>
    public string BuildMinimalPrompt(string profile, string branch, string baseBranch, int iteration = 1)
    {
        return $"""
Follow the instructions in `instructions.md` to perform the code review.

Read `diff.patch` for changes and `Skills/code-review/SKILL.md` for criteria.
Output the complete report to stdout.
""";
    }

    // ── Header assembly ──────────────────────────────────────────────────────

    private string BuildCriteriaHeader(string profile, string branch, string baseBranch, string diff, string? previousReportContent = null)
    {
        var isAuto = string.Equals(profile, "auto", StringComparison.OrdinalIgnoreCase);
        var isVue = !isAuto && VueProfiles.Contains(profile);
        var needsAppSettings = !isVue && ContainsAppSettingsChanges(diff);

        var sb = new System.Text.StringBuilder();

        // System role + instructions (from template)
        var systemHeader = ReadPrompt("system-header.md")
            .Replace("{branch}", branch)
            .Replace("{baseBranch}", baseBranch)
            .Replace("{profile}", profile)
            .Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd"));

        sb.AppendLine(systemHeader);
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        // Criteria blocks (based on profile type)
        if (isAuto)
        {
            sb.AppendLine("## BASE CRITERIA (C# projects)");
            sb.AppendLine();
            sb.AppendLine(ReadReference("base-csharp.md"));
            sb.AppendLine();
            sb.AppendLine("## BASE CRITERIA (Vue projects)");
            sb.AppendLine();
            sb.AppendLine(ReadReference("base-vue.md"));

            if (needsAppSettings)
            {
                AppendAppSettingsCriteria(sb, "Apply if the diff includes appsettings*.json or *Options.cs files");
            }

            sb.AppendLine();
            sb.AppendLine(ReadPrompt("profile-detection.md"));
        }
        else if (isVue)
        {
            sb.AppendLine("## BASE CRITERIA (applies to all Vue projects)");
            sb.AppendLine();
            sb.AppendLine(ReadReference("base-vue.md"));
        }
        else
        {
            sb.AppendLine("## BASE CRITERIA (applies to all C# projects)");
            sb.AppendLine();
            sb.AppendLine(ReadReference("base-csharp.md"));

            if (needsAppSettings)
            {
                AppendAppSettingsCriteria(sb, "Apply because the diff includes appsettings*.json or *Options.cs files");
            }
        }

        // Profile-specific criteria
        if (!isAuto)
        {
            sb.AppendLine();
            sb.AppendLine($"## PROFILE CRITERIA ({profile})");
            sb.AppendLine();
            sb.AppendLine(ReadReference($"profile-{profile.ToLower()}.md"));
        }

        // Output format template
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## OUTPUT FORMAT");
        sb.AppendLine();
        sb.AppendLine("Use exactly this template to generate your report:");
        sb.AppendLine();
        sb.AppendLine(ReadAsset("output-template.md"));

        // Previous iteration context (if applicable)
        if (!string.IsNullOrWhiteSpace(previousReportContent))
        {
            sb.AppendLine();
            sb.AppendLine(ReadPrompt("iteration-context.md")
                .Replace("{previous_report}", previousReportContent));
        }

        // Diff header
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## GIT DIFF TO REVIEW");
        sb.AppendLine();
        sb.AppendLine($"**Branch:** `{branch}` vs `{baseBranch}`");
        sb.AppendLine();

        return sb.ToString();
    }

    private void AppendAppSettingsCriteria(System.Text.StringBuilder sb, string reason)
    {
        sb.AppendLine();
        sb.AppendLine("## APPSETTINGS / OPTIONS PATTERN CRITERIA");
        sb.AppendLine($"({reason})");
        sb.AppendLine();
        sb.AppendLine(ReadReference("base-appsettings.md"));
    }

    // ── File readers ─────────────────────────────────────────────────────────

    private string ReadPrompt(string filename)
    {
        var path = Path.Combine(this._reviewDir, "prompts", filename);
        if (!File.Exists(path))
        {
            logger.LogWarning("Prompt template not found: {Path}", path);
            return $"[Prompt not found: {filename}]";
        }
        return File.ReadAllText(path);
    }

    private string ReadReference(string filename)
    {
        var path = Path.Combine(this._reviewDir, "references", filename);
        if (!File.Exists(path))
        {
            logger.LogWarning("Skill reference not found: {Path}", path);
            return $"[Reference not found: {filename}]";
        }
        return File.ReadAllText(path);
    }

    private string ReadAsset(string filename)
    {
        var path = Path.Combine(this._reviewDir, "assets", filename);
        if (!File.Exists(path))
        {
            logger.LogWarning("Skill asset not found: {Path}", path);
            return $"[Asset not found: {filename}]";
        }
        return File.ReadAllText(path);
    }

    // ── Diff utilities ───────────────────────────────────────────────────────

    private static bool ContainsAppSettingsChanges(string diff)
    {
        return diff.Contains("appsettings", StringComparison.OrdinalIgnoreCase)
            || diff.Contains("Options.cs", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Builds a markdown table with all files in the diff, their line counts, and change type.
    /// </summary>
    internal static string BuildGlobalFileManifest(string diff)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("### GLOBAL FILE MANIFEST (all files in the complete diff)");
        sb.AppendLine();
        sb.AppendLine("| # | File | Lines + | Lines - | Summary |");
        sb.AppendLine("|---|------|---------|---------|---------|");

        var blockDivider = "diff --git ";
        var fileBlocks = diff.Split(new[] { blockDivider }, StringSplitOptions.RemoveEmptyEntries);
        int fileNum = 0;

        foreach (var block in fileBlocks)
        {
            fileNum++;
            var filePath = ExtractFilePath(block);
            var (added, removed) = CountDiffLines(block);
            var summary = InferChangeSummary(block);
            sb.AppendLine($"| {fileNum} | `{filePath}` | +{added} | -{removed} | {summary} |");
        }

        sb.AppendLine();
        sb.AppendLine($"**Total files:** {fileNum}");
        return sb.ToString();
    }

    private static string ExtractFilePath(string block)
    {
        var firstLine = block.Split('\n')[0];
        var bIndex = firstLine.IndexOf(" b/", StringComparison.Ordinal);
        if (bIndex >= 0)
        {
            return firstLine[(bIndex + 3)..].Trim();
        }

        var aIndex = firstLine.IndexOf("a/", StringComparison.Ordinal);
        if (aIndex >= 0)
        {
            var endIndex = firstLine.IndexOf(" b/", aIndex, StringComparison.Ordinal);
            return endIndex >= 0 ? firstLine[(aIndex + 2)..endIndex].Trim() : firstLine[(aIndex + 2)..].Trim();
        }

        return firstLine.Trim();
    }

    private static (int added, int removed) CountDiffLines(string block)
    {
        int added = 0, removed = 0;
        foreach (var line in block.Split('\n'))
        {
            if (line.StartsWith('+') && !line.StartsWith("+++"))
            {
                added++;
            }
            else if (line.StartsWith('-') && !line.StartsWith("---"))
            {
                removed++;
            }
        }
        return (added, removed);
    }

    private static string InferChangeSummary(string block)
    {
        if (block.Contains("new file mode"))
        {
            return "New file";
        }

        if (block.Contains("deleted file mode"))
        {
            return "Deleted";
        }

        if (block.Contains("rename from"))
        {
            return "Renamed";
        }

        if (block.Contains("similarity index"))
        {
            return "Renamed/Modified";
        }

        return "Modified";
    }

    /// <summary>
    /// Splits diffs keeping logical file blocks together.
    /// </summary>
    internal static IReadOnlyList<string> SplitDiffIntoChunks(string diff, int maxChars)
    {
        if (diff.Length <= maxChars)
        {
            return new List<string> { diff };
        }

        var blockDivider = "diff --git ";
        var fileBlocks = diff.Split(new[] { blockDivider }, StringSplitOptions.RemoveEmptyEntries);

        var chunks = new List<string>();
        var currentSb = new System.Text.StringBuilder();
        int currentLength = 0;

        foreach (var block in fileBlocks)
        {
            var fullBlock = blockDivider + block;

            if (fullBlock.Length > maxChars)
            {
                if (currentLength > 0)
                {
                    chunks.Add(currentSb.ToString());
                    currentSb.Clear();
                    currentLength = 0;
                }

                var cutoffIndex = fullBlock.LastIndexOf('\n', maxChars);
                if (cutoffIndex == -1)
                {
                    cutoffIndex = maxChars;
                }

                chunks.Add(fullBlock[..cutoffIndex] + "\n\n[... truncado: sub-archivo demasiado grande ...]");
                continue;
            }

            if (currentLength + fullBlock.Length <= maxChars)
            {
                currentSb.Append(fullBlock);
                currentLength += fullBlock.Length;
            }
            else
            {
                chunks.Add(currentSb.ToString());
                currentSb.Clear();
                currentSb.Append(fullBlock);
                currentLength = fullBlock.Length;
            }
        }

        if (currentLength > 0)
        {
            chunks.Add(currentSb.ToString());
        }

        return chunks;
    }
}
