using CodeReview.Data;
using CodeReview.Models;
using Hangfire.Console;
using Hangfire.Server;
using System.Text;

namespace CodeReview.Services;

/// <summary>
/// Processes code review jobs by orchestrating the entire review workflow.
/// Coordinates Git operations, LLM invocation, report generation, and notifications.
/// </summary>
public class ReviewProcessor(
    IConfiguration configuration,
    IJobRepository jobRepository,
    IAcknowledgmentRepository acknowledgmentRepository,
    IGitService gitService,
    IPromptBuilderService promptBuilder,
    ILlmServiceFactory llmServiceFactory,
    IReportService reportService,
    IEmailService emailService,
    IChatNotificationService chatService,
    ILogger<ReviewProcessor> logger)
{
    /// <summary>
    /// Processes a code review job asynchronously.
    /// Orchestrates the complete workflow from Git clone to notification delivery.
    /// </summary>
    /// <param name="jobId">The unique identifier of the review job to process.</param>
    /// <param name="context">Hangfire execution context (automatically injected).</param>
    /// <param name="ct">Cancellation token for aborting the operation.</param>
    public async Task ProcessJobAsync(string jobId, PerformContext? context, CancellationToken ct)
    {
        var job = await jobRepository.GetByIdAsync(jobId);
        if (job is null)
        {
            logger.LogWarning("Job {JobId} not found in database.", jobId);
            return;
        }

        var provider = job.Provider ?? "Claude";
        logger.LogInformation("Processing job {JobId}: {Project}/{Repo}/{Branch} ({Profile}) using {Provider}",
            jobId, job.Project, job.Repository, job.Branch, job.Profile, provider);

        // Log job start in Hangfire dashboard
        context?.WriteLine($"🚀 STARTING CODE REVIEW");
        context?.WriteLine($"📋 Job ID: {jobId}");
        context?.WriteLine($"📁 Project: {job.Project}/{job.Repository}");
        context?.WriteLine($"🌿 Branch: {job.Branch} → {job.TargetBranch}");
        context?.WriteLine($"👤 Requested by: {job.RequesterName}");
        context?.WriteLine($"🤖 Provider: {provider}");
        context?.WriteLine($"⏰ Start time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        context?.WriteLine(new string('=', 50));

        var llmService = llmServiceFactory.GetService(provider);

        await jobRepository.UpdateStatusAsync(jobId, JobStatus.Processing);

        string? workDir = null;

        try
        {
            // Clone repo and generate diff + instructions
            var (repoDir, diff) = await gitService.PrepareAsync(
                job.Project, job.Repository, job.Branch, job.TargetBranch, jobId, job.Profile, job.Iteration);
            workDir = repoDir;

            // Load previous iteration report if exists (for context)
            string? previousReport = null;
            if (job.Iteration > 1)
            {
                var reportsDir = configuration["Reports:Directory"] ?? Path.Combine(AppContext.BaseDirectory, "reports");
                var latestPath = Path.Combine(reportsDir,
                   PathHelper.Sanitize(job.Project),
                   PathHelper.Sanitize(job.Repository),
                   PathHelper.Sanitize(job.Branch),
                   "latest.md");

                if (File.Exists(latestPath))
                {
                    previousReport = await File.ReadAllTextAsync(latestPath, ct);

                    // Write previous report to working directory for agent to read
                    var previousReportPath = Path.Combine(repoDir, "previous_iteration.md");
                    await File.WriteAllTextAsync(previousReportPath, previousReport, ct);

                    logger.LogInformation("Loaded previous report (Iteration {Prev}) for context", job.Iteration - 1);
                }

                // Write acknowledged findings to working directory if any exist
                var acknowledged = await acknowledgmentRepository.GetActiveForBranchAsync(
                    job.Project, job.Repository, job.Branch);
                if (acknowledged.Count > 0)
                {
                    var ackContent = BuildAcknowledgmentsMarkdown(acknowledged);
                    await File.WriteAllTextAsync(Path.Combine(repoDir, "acknowledgments.md"), ackContent, ct);
                    logger.LogInformation("Written {Count} acknowledged findings to working directory", acknowledged.Count);
                }
            }

            // Build minimal prompt - all context is in working directory files
            var prompt = promptBuilder.BuildMinimalPrompt(job.Profile, job.Branch, job.TargetBranch, job.Iteration);

            // Resolve model: iteration 1 uses requested model or provider default, iteration 2+ always uses FallbackModel
            var effectiveModel = llmService.ResolveModel(job.Iteration, job.Model);
            job.Model = effectiveModel;

            // Invoke CLI with progress tracking
            context?.WriteLine(string.Empty);
            context?.WriteLine($"🤖 Starting code review agent...");

            logger.LogInformation("Starting code review (agent will read instructions.md and output to stdout)...");
            var rawOutput = await llmService.RunReviewAsync(prompt, repoDir, effectiveModel, ct);

            // Remove thinking/reasoning from output - keep only the actual report
            var reportContent = RemoveThinkingContent(rawOutput);

            // Parse summary from the final report
            var (blockers, improvements, minor, decision) = reportService.ParseSummary(reportContent);

            // Save report to disk
            var reportPath = reportService.SaveReport(
                job.Project, job.Repository, job.Branch, reportContent, job.Iteration);

            // Update job as completed
            job.Status = JobStatus.Completed;
            job.CompletedAt = DateTime.UtcNow;
            job.ReportPath = reportPath;
            job.BlockerCount = blockers;
            job.ImprovementCount = improvements;
            job.MinorCount = minor;
            job.Decision = decision;

            await jobRepository.UpdateCompletedAsync(job);

            logger.LogInformation(
                "Job {JobId} completed: {Decision} ({Blockers} blockers, {Improvements} improvements)",
                jobId, decision, blockers, improvements);

            // Log job completion in Hangfire dashboard
            context?.WriteLine(string.Empty);
            context?.WriteLine(new string('=', 50));
            context?.WriteLine($"✅ CODE REVIEW COMPLETED");
            context?.WriteLine($"🎯 Decision: {decision}");
            context?.WriteLine($"📊 Results:");
            context?.WriteLine($"   • Blockers: {blockers}");
            context?.WriteLine($"   • Improvements: {improvements}");
            context?.WriteLine($"   • Minor: {minor}");
            context?.WriteLine($"📄 Report saved to: {reportPath}");

            // Send email with report
            await emailService.SendReviewReportAsync(job, reportContent);

            // Notify via Chat
            await chatService.NotifyReviewCompletedAsync(job);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Job {JobId} failed", jobId);
            await jobRepository.UpdateStatusAsync(jobId, JobStatus.Failed, ex.Message);

            // Log job failure in Hangfire dashboard
            context?.WriteLine(string.Empty);
            context?.WriteLine($"💥 ERROR: {ex.Message}");
            context?.WriteLine($"❌ Job failed at: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                var job2 = await jobRepository.GetByIdAsync(jobId);
                if (job2 is not null)
                {
                    await emailService.SendErrorNotificationAsync(job2, ex.Message);
                    await chatService.NotifyReviewFailedAsync(job2, ex.Message);
                }
            }
            catch (Exception notifyEx)
            {
                logger.LogError(notifyEx, "Could not send error notification for job {JobId}", jobId);
            }

            // Re-throw so Hangfire marks the job as Failed in the dashboard
            throw;
        }
        finally
        {
            // Cleanup working directory (keep report on disk)
            if (workDir is not null)
            {
                gitService.Cleanup(workDir);
            }
        }
    }

    /// <summary>
    /// Builds the acknowledgments.md content to include in the agent's working directory.
    /// Separates admin-approved (no LLM evaluation) from developer-submitted (LLM evaluates justification quality).
    /// </summary>
    private static string BuildAcknowledgmentsMarkdown(IReadOnlyList<FindingAcknowledgment> items)
    {
        var adminItems = items.Where(i => i.AdminApproved).ToList();
        var devItems = items.Where(i => !i.AdminApproved).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("# Hallazgos Reconocidos — No se Corregiran");
        sb.AppendLine();
        sb.AppendLine("Al procesar cada hallazgo del reporte anterior (`previous_iteration.md`), consulta las tablas");
        sb.AppendLine("de abajo para determinar si fue reconocido y como reportarlo.");
        sb.AppendLine();

        if (adminItems.Count > 0)
        {
            sb.AppendLine("## Aprobados por Admin (no evaluar justificacion)");
            sb.AppendLine();
            sb.AppendLine("Estos hallazgos fueron aprobados por un administrador. Reportalos directamente como");
            sb.AppendLine("`⚪ RECONOCIDO (aprobado por admin)` sin evaluar ni cuestionar la justificacion.");
            sb.AppendLine();
            sb.AppendLine("| # | Titulo del Hallazgo | Categoria | Razon |");
            sb.AppendLine("|---|---------------------|-----------|-------|");
            for (int i = 0; i < adminItems.Count; i++)
            {
                var item = adminItems[i];
                sb.AppendLine($"| {i + 1} | {item.FindingTitle} | {item.Category ?? "—"} | {item.Reason} |");
            }

            sb.AppendLine();
        }

        if (devItems.Count > 0)
        {
            sb.AppendLine("## Reconocidos por el Desarrollador (evaluar justificacion)");
            sb.AppendLine();
            sb.AppendLine("El desarrollador declaro que estos hallazgos no seran corregidos. DEBES evaluar si la");
            sb.AppendLine("justificacion es valida y reportar el resultado con uno de estos tres niveles:");
            sb.AppendLine();
            sb.AppendLine("- `✅ Justificacion valida` — Razon especifica y sustentada (decision de negocio documentada,");
            sb.AppendLine("  codigo fuera del scope del PR, aprobacion de un tecnico senior, etc.)");
            sb.AppendLine("- `⚠️ Justificacion debil` — Razon vaga o insuficiente (\"no hay tiempo\", \"ya estaba asi\",");
            sb.AppendLine("  \"no importa\"). Incluye el hallazgo pero agrega: \"Se recomienda revision con el equipo o admin.\"");
            sb.AppendLine("- `❌ Justificacion insuficiente` — La razon no justifica omitir el hallazgo. Escalalo a");
            sb.AppendLine("  Bloqueante con el prefijo `🔴 PENDIENTE SIN JUSTIFICACION —`.");
            sb.AppendLine();
            sb.AppendLine("| # | Titulo del Hallazgo | Categoria | Justificacion del Desarrollador |");
            sb.AppendLine("|---|---------------------|-----------|--------------------------------|");
            for (int i = 0; i < devItems.Count; i++)
            {
                var item = devItems[i];
                sb.AppendLine($"| {i + 1} | {item.FindingTitle} | {item.Category ?? "—"} | {item.Reason} |");
            }

            sb.AppendLine();
        }

        sb.AppendLine("## Regla comun para todos los hallazgos reconocidos");
        sb.AppendLine();
        sb.AppendLine("- Incluyelos en la seccion `### ⚪ Hallazgos Reconocidos` del reporte");
        sb.AppendLine("- NO los cuentes en Bloqueantes, Mejoras Recomendadas ni Sugerencias Menores");
        sb.AppendLine("  (excepto los escalados a Bloqueante por justificacion insuficiente)");
        sb.AppendLine("- Agrega en el Resumen Ejecutivo: `| ⚪ Reconocidos (no se corregiran) | {count} |`");
        sb.AppendLine("  (cuenta solo los que no fueron escalados a Bloqueante)");
        sb.AppendLine("- La Decision final solo considera hallazgos activos no reconocidos");

        return sb.ToString();
    }

    /// <summary>
    /// Removes thinking/reasoning content from agent output, keeping only the actual report.
    /// Looks for the start of a markdown report (e.g., "# Code Review") and removes everything before it.
    /// </summary>
    private static string RemoveThinkingContent(string content)
    {
        // Look for common report start patterns
        var reportStartPatterns = new[]
        {
            "# Code Review Report",
            "# Code Review -",
            "# Code Review:",
            "# Reporte de Code Review",
            "# Code Review"
        };

        foreach (var pattern in reportStartPatterns)
        {
            var startIndex = content.IndexOf(pattern, StringComparison.OrdinalIgnoreCase);
            if (startIndex >= 0)
            {
                return content[startIndex..];
            }
        }

        // If no pattern found, return original content
        return content;
    }
}
