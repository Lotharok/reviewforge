using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace CodeReview.Services;

/// <summary>
/// Base class for LLM CLI service implementations.
/// Provides common functionality for invoking LLM CLIs (Claude, OpenCode, Qwen, Gemini).
/// Handles process execution, timeout management, and output capture.
/// </summary>
public abstract class BaseLlmCliService : ILlmService
{
    public string ProviderName { get; }

    protected readonly string ExecutablePath;
    protected readonly int TimeoutMinutes;
    protected readonly string DefaultModel;
    protected readonly string FallbackModel;
    protected readonly ILogger Logger;

    private static readonly Regex ValidModelRegex = new(@"^[a-zA-Z0-9\-_\.\/]+$", RegexOptions.Compiled);

    /// <summary>
    /// Initializes a new instance of the base LLM CLI service.
    /// </summary>
    /// <param name="providerName">The name of the LLM provider.</param>
    /// <param name="options">Configuration options for the provider.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    protected BaseLlmCliService(string providerName, IOptionsSnapshot<LlmProviderOptions> options, ILogger logger)
    {
        ProviderName = providerName;
        var opts = options.Get(providerName);
        ExecutablePath = opts.ExecutablePath;
        TimeoutMinutes = opts.TimeoutMinutes;
        DefaultModel = opts.DefaultModel;
        FallbackModel = !string.IsNullOrWhiteSpace(opts.FallbackModel) ? opts.FallbackModel : opts.DefaultModel;
        Logger = logger;
    }

    /// <summary>
    /// Sanitizes a model name to ensure it contains only safe characters.
    /// Prevents command injection attacks by validating against a whitelist pattern.
    /// </summary>
    /// <param name="model">The model name to sanitize.</param>
    /// <returns>The sanitized model name.</returns>
    /// <exception cref="ArgumentException">Thrown when the model name is empty or contains invalid characters.</exception>
    protected static string SanitizeModel(string model)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            throw new ArgumentException("Model cannot be empty", nameof(model));
        }

        if (!ValidModelRegex.IsMatch(model))
        {
            throw new ArgumentException($"Invalid model name: {model}. Only alphanumeric, dash, underscore and dot allowed.", nameof(model));
        }

        return model;
    }

    /// <summary>
    /// Executes a code review using the LLM CLI.
    /// Invokes the CLI tool with the provided prompt and captures the output.
    /// </summary>
    /// <param name="prompt">The prompt instructions to send to the LLM.</param>
    /// <param name="workingDirectory">The working directory for the CLI process.</param>
    /// <param name="model">Optional model name (uses provider default if null).</param>
    /// <param name="ct">Cancellation token for aborting the operation.</param>
    /// <returns>The raw output from the LLM CLI.</returns>
    public virtual async Task<string> RunReviewAsync(string prompt, string workingDirectory, string? model = null, CancellationToken ct = default)
    {
        Logger.LogInformation("Invoking {Provider} CLI (timeout: {Timeout}m, model: {Model}, prompt: {Chars} chars)",
            ProviderName, TimeoutMinutes, model ?? "default", prompt.Length);

        var output = await InvokeAsync(prompt, workingDirectory, model, ct);

        if (string.IsNullOrWhiteSpace(output))
        {
            throw new InvalidOperationException($"{ProviderName} returned empty output.");
        }

        Logger.LogInformation("{Provider} CLI completed successfully ({Chars} chars output)", ProviderName, output.Length);
        return output;
    }

    public string ResolveModel(int iteration, string? overrideModel = null)
    {
        if (iteration <= 1)
        {
            return !string.IsNullOrWhiteSpace(overrideModel)
                ? SanitizeModel(overrideModel)
                : DefaultModel;
        }

        return FallbackModel;
    }

    /// <summary>
    /// Builds the command-line arguments specific to each LLM provider.
    /// Implemented by concrete classes for their respective CLIs.
    /// </summary>
    /// <param name="model">The model name to use in the arguments.</param>
    /// <returns>The arguments string for the CLI invocation.</returns>
    protected abstract string BuildArguments(string? model);

    private async Task<string> InvokeAsync(string prompt, string workingDirectory, string? model, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromMinutes(TimeoutMinutes));

        var resolvedPath = ResolveExecutable(ExecutablePath);

        var effectiveModel = !string.IsNullOrWhiteSpace(model) ? SanitizeModel(model) : DefaultModel;
        var arguments = BuildArguments(effectiveModel);

        // Execute directly - Windows handles .cmd/.bat/.exe files natively
        var fileName = resolvedPath;
        var cmdArguments = arguments;

        Logger.LogDebug("{Provider} launch: FileName={FileName}, Arguments={Arguments}", ProviderName, fileName, cmdArguments);

        using var process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = cmdArguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
                StandardErrorEncoding = System.Text.Encoding.UTF8,
                StandardInputEncoding = System.Text.Encoding.UTF8,
            }
        };

        process.Start();
        await process.StandardInput.WriteAsync(prompt);
        process.StandardInput.Close();

        // Read stdout line by line in a separate Task
        var stdoutTask = Task.Run(async () =>
        {
            var sb = new System.Text.StringBuilder();
            while (!cts.Token.IsCancellationRequested)
            {
                var line = await process.StandardOutput.ReadLineAsync(cts.Token);
                if (line is null)
                {
                    break;
                }

                sb.AppendLine(line);
                Logger.LogDebug("[{Provider}] Output: {Line}", ProviderName, line.Truncate(200));
            }
            return sb.ToString();
        }, cts.Token);

        // Read stderr concurrently to prevent deadlocks
        var stderrTask = process.StandardError.ReadToEndAsync(cts.Token);

        await Task.WhenAll(stdoutTask, stderrTask);

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        if (!string.IsNullOrWhiteSpace(stderr))
        {
            Logger.LogDebug("{Provider} stderr: {Stderr}", ProviderName, stderr.Truncate(200));
        }

        try
        {
            await process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{ProviderName} CLI timed out after {TimeoutMinutes} minutes.");
        }

        if (process.ExitCode != 0)
        {
            var detail = !string.IsNullOrWhiteSpace(stderr) ? stderr : stdout;
            Logger.LogError("{Provider} CLI exited with code {Code}. Stderr: {Stderr}", ProviderName, process.ExitCode, stderr.Truncate(500));
            throw new InvalidOperationException($"{ProviderName} CLI failed (exit {process.ExitCode}): {detail.Truncate(500)}");
        }

        return stdout;
    }

    /// <summary>
    /// Resolves an executable command to its full path.
    /// Searches the system PATH for .cmd, .bat, or .exe files if no extension is provided.
    /// </summary>
    /// <param name="command">The command or executable path to resolve.</param>
    /// <returns>The resolved executable path or the original command if not found.</returns>
    protected static string ResolveExecutable(string command)
    {
        if (Path.HasExtension(command))
        {
            return command;
        }

        var pathDirs = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator) ?? [];
        string[] extensions = [".cmd", ".bat", ".exe"];

        foreach (var dir in pathDirs)
        {
            foreach (var ext in extensions)
            {
                var candidate = Path.Combine(dir, command + ext);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return command;
    }
}
