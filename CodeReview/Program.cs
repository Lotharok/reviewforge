using CodeReview;
using CodeReview.Data;
using CodeReview.Services;
using CodeReview.Services.GitProviders;
using Hangfire;
using Hangfire.Console;
using Hangfire.Storage.SQLite;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ── Logging ──────────────────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File(Path.Combine(AppContext.BaseDirectory, "logs", "codereview-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 5,
        outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
    .CreateLogger();

builder.Host.UseSerilog();

// ── Services ─────────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Database
var dbPath = builder.Configuration["Database:Path"] ?? "codereview.db";
builder.Services.AddSingleton<IDbConnectionFactory>(_ => new SqliteConnectionFactory(dbPath));
builder.Services.AddSingleton<DatabaseInitializer>();

// Repositories (Scoped — one per request / scope)
builder.Services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
builder.Services.AddScoped<IJobRepository, JobRepository>();
builder.Services.AddScoped<IAcknowledgmentRepository, AcknowledgmentRepository>();

// Application services
builder.Services.AddScoped<ApiKeyService>();
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<ILlmService, ClaudeCliService>();
builder.Services.AddScoped<ILlmService, OpenCodeCliService>();
builder.Services.AddScoped<ILlmService, QwenCliService>();
builder.Services.AddScoped<ILlmService, GeminiCliService>();
builder.Services.AddScoped<ILlmServiceFactory, LlmServiceFactory>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddHttpClient<IEmailService, EmailService>();
builder.Services.AddHttpClient<IChatNotificationService, RocketChatService>();
builder.Services.AddScoped<IPromptBuilderService, PromptBuilderService>();
builder.Services.AddScoped<IGitService, GitService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<ReviewProcessor>();
builder.Services.AddScoped<InsightsService>();
builder.Services.AddSingleton<IGitProvider, AzureDevOpsGitProvider>();

// Options - register named options for each provider
builder.Services.Configure<LlmProviderOptions>(LlmProviderNames.Claude, builder.Configuration.GetSection($"{LlmProviderOptions.SectionName}:{LlmProviderNames.Claude}"));
builder.Services.Configure<LlmProviderOptions>(LlmProviderNames.OpenCode, builder.Configuration.GetSection($"{LlmProviderOptions.SectionName}:{LlmProviderNames.OpenCode}"));
builder.Services.Configure<LlmProviderOptions>(LlmProviderNames.Qwen, builder.Configuration.GetSection($"{LlmProviderOptions.SectionName}:{LlmProviderNames.Qwen}"));
builder.Services.Configure<LlmProviderOptions>(LlmProviderNames.Gemini, builder.Configuration.GetSection($"{LlmProviderOptions.SectionName}:{LlmProviderNames.Gemini}"));

// ── Hangfire ─────────────────────────────────────────────────────────────────
builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UseSQLiteStorage(dbPath)
    .UseConsole()
    .UseSerilogLogProvider());

builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 1; // Sequential by design
    options.ShutdownTimeout = TimeSpan.FromMinutes(2); // Allow running jobs to complete
    options.CancellationCheckInterval = TimeSpan.FromSeconds(5);
});

// Disable automatic retries (each review invokes Claude, retries are expensive)
GlobalJobFilters.Filters.Add(new AutomaticRetryAttribute { Attempts = 0 });
// Keep succeeded jobs for 7 days only (failed jobs are kept indefinitely)
GlobalJobFilters.Filters.Add(new HangfireJobRetentionFilter());

// ── Graceful shutdown state ───────────────────────────────────────────────────
// Track shutdown state to reject new requests during graceful shutdown
var shutdownState = new ShutdownState();
builder.Services.AddSingleton<ShutdownState>(shutdownState);

var app = builder.Build();

// ── Database init ─────────────────────────────────────────────────────────────
var dbInit = app.Services.GetRequiredService<DatabaseInitializer>();
await dbInit.InitializeAsync();

// ── Middleware pipeline ───────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Skip HTTPS redirect when behind a reverse proxy (IIS/nginx) or in Docker
if (app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// Reject new requests during shutdown to prevent jobs being queued but not processed
app.Use(async (context, next) =>
{
    if (shutdownState.IsShuttingDown)
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.Append("Retry-After", "60");
        await context.Response.WriteAsJsonAsync(new
        {
            title = "Service Shutting Down",
            detail = "The service is currently shutting down. Please retry in 60 seconds.",
            status = 503
        });
        return;
    }

    await next();
});

// Hangfire Dashboard — read-only by default, full access with MasterKey
var masterKey = builder.Configuration["Admin:MasterKey"] ?? string.Empty;
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new HangfireAllowAllFilter()],
    IsReadOnlyFunc = ctx => !HangfireAuthHelper.HasMasterKey(ctx, masterKey),
    StatsPollingInterval = 60000
});

app.MapControllers();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));

// ── Recurring jobs ───────────────────────────────────────────────────────────
RecurringJob.AddOrUpdate<IReportService>(
    "cleanup-old-reports",
    service => service.CleanupOldReports(),
    Cron.Daily(0, 0)); // Every day at midnight

// Monthly team insights — last day of the month at 23:00
RecurringJob.AddOrUpdate<InsightsService>(
    "monthly-team-insights",
    service => service.GenerateMonthlyTeamInsightsAsync(CancellationToken.None),
    "0 23 L * *"); // Cron: 23:00 on the last day of every month

Log.Information("Code Review Service starting on {Urls}", string.Join(", ", builder.WebHost.GetSetting("urls") ?? "default"));

// ── Graceful shutdown ───────────────────────────────────────────────────────────
// Register shutdown handler to ensure database and Hangfire close properly
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
var jobStorage = app.Services.GetRequiredService<JobStorage>();
var connectionFactory = app.Services.GetRequiredService<IDbConnectionFactory>();

lifetime.ApplicationStopping.Register(() =>
{
    Log.Warning("Application shutdown requested. Rejecting new requests and waiting for running jobs...");

    // Signal that we're shutting down - middleware will reject new requests
    shutdownState.IsShuttingDown = true;

    // Give 1 second for in-flight requests to reach controllers before Hangfire stops
    Thread.Sleep(1000);

    // Monitor Hangfire processing jobs - wait up to 2 minutes (ShutdownTimeout)
    var maxWaitTime = TimeSpan.FromMinutes(2);
    var startTime = DateTime.UtcNow;
    var checkInterval = TimeSpan.FromSeconds(2);

    try
    {
        var monitoringApi = jobStorage.GetMonitoringApi();

        while (DateTime.UtcNow - startTime < maxWaitTime)
        {
            // Get count of currently processing jobs
            var processingCount = monitoringApi.ProcessingCount();

            if (processingCount == 0)
            {
                Log.Information("All Hangfire background jobs completed.");
                break;
            }

            Log.Information("Waiting for {ProcessingCount} Hangfire job(s) to complete...", processingCount);
            Thread.Sleep(checkInterval);
        }

        var elapsed = DateTime.UtcNow - startTime;
        if (elapsed >= maxWaitTime)
        {
            Log.Warning("Shutdown timeout reached ({Elapsed}). Some jobs may not have completed.", elapsed);
        }
        else
        {
            Log.Information("Hangfire jobs completed in {Elapsed}. Proceeding with shutdown.", elapsed);
        }
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "Could not monitor Hangfire jobs (proceeding with shutdown anyway)");
    }

    // Force SQLite checkpoint to merge WAL into main database file
    // This ensures db-wal and db-shm files are cleaned up properly
    try
    {
        using var conn = connectionFactory.Create();
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        var result = cmd.ExecuteScalar();
        Log.Information("SQLite checkpoint completed successfully. Checkpoint result: {Result}", result);
        Log.Information("WAL files (db-wal, db-shm) should now be cleaned up.");
    }
    catch (Exception ex)
    {
        Log.Warning(ex, "SQLite checkpoint failed (non-critical - will auto-recover on next start)");
    }

    // Flush Serilog logs to ensure all messages are written to file/console
    Log.Information("Flushing Serilog sinks...");

    Log.Information("=== Application shutdown completed successfully ===");
    Log.CloseAndFlush();
});

app.Run();
