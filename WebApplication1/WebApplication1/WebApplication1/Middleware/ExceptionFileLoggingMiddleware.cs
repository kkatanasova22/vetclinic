using System.Text.Json;

namespace WebApplication1.Middleware;

/// <summary>Logs unhandled request exceptions to the application logger and a daily JSON-lines file.</summary>
public sealed class ExceptionFileLoggingMiddleware
{
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionFileLoggingMiddleware> _logger;
    private readonly string _logDirectory;

    public ExceptionFileLoggingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionFileLoggingMiddleware> logger,
        IWebHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _logDirectory = Path.Combine(environment.ContentRootPath, "Data", "Logs");
        Directory.CreateDirectory(_logDirectory);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unhandled exception while processing {Method} {Path}. RequestId: {RequestId}",
                context.Request.Method, context.Request.Path, context.TraceIdentifier);

            try
            {
                var entry = new ErrorLogEntry(
                    DateTime.UtcNow,
                    context.TraceIdentifier,
                    context.Request.Method,
                    context.Request.Path.Value,
                    exception.GetType().FullName ?? exception.GetType().Name,
                    exception.Message,
                    exception.ToString());
                var line = JsonSerializer.Serialize(entry) + Environment.NewLine;
                var logFile = Path.Combine(_logDirectory, $"errors-{DateTime.UtcNow:yyyy-MM-dd}.jsonl");

                await FileLock.WaitAsync(CancellationToken.None);
                try
                {
                    await using var stream = new FileStream(logFile, FileMode.Append, FileAccess.Write, FileShare.Read,
                        bufferSize: 4096, useAsync: true);
                    await using var writer = new StreamWriter(stream);
                    await writer.WriteAsync(line);
                }
                finally
                {
                    FileLock.Release();
                }
            }
            catch (Exception loggingException)
            {
                // A failed file write must never hide the original application exception.
                _logger.LogError(loggingException, "Could not write the unhandled exception to the error log file.");
            }

            throw;
        }
    }

    private sealed record ErrorLogEntry(
        DateTime TimestampUtc,
        string RequestId,
        string Method,
        string? Path,
        string ExceptionType,
        string Message,
        string Details);
}
