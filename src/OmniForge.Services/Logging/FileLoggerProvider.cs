using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using OmniForge.Core.Common;

namespace OmniForge.Services.Logging;

/// <summary>
/// Thread-safe structured JSON-Lines file logger provider with 14-day retention,
/// correlationId propagation, and sensitive-data redaction.
/// </summary>
public sealed partial class FileLoggerProvider : ILoggerProvider
{
    public const int DefaultRetentionDays = 14;

    private readonly string _logFilePath;
    private readonly int _retentionDays;
    private readonly BlockingCollection<string> _messageQueue = new(2048);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _processQueueTask;
    private readonly ConcurrentDictionary<string, FileLogger> _loggers = new(StringComparer.OrdinalIgnoreCase);

    public FileLoggerProvider()
        : this(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OmniForge",
                "Logs",
                $"omniforge-{DateTimeOffset.UtcNow:yyyyMMdd}.jsonl"),
            DefaultRetentionDays)
    {
    }

    public FileLoggerProvider(string logFilePath, int retentionDays = DefaultRetentionDays)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logFilePath);
        _logFilePath = logFilePath;
        _retentionDays = retentionDays > 0 ? retentionDays : DefaultRetentionDays;

        PruneExpiredLogs();
        _processQueueTask = Task.Run(ProcessLogQueueAsync);
    }

    public ILogger CreateLogger(string categoryName)
    {
        return _loggers.GetOrAdd(categoryName, name => new FileLogger(name, this));
    }

    internal void EnqueueLogEntry(string jsonEntry)
    {
        if (!_messageQueue.IsAddingCompleted)
        {
            try
            {
                _messageQueue.TryAdd(jsonEntry);
            }
            catch (InvalidOperationException)
            {
                // Ignore if collection is already marked complete during shutdown
            }
        }
    }

    /// <summary>
    /// Redacts sensitive tokens, credentials, and user-profile path segments from log text.
    /// </summary>
    public static string RedactSensitiveData(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var redacted = BearerTokenRegex().Replace(input, "$1[REDACTED]");
        redacted = SecretKeyValueRegex().Replace(redacted, "$1=[REDACTED]");
        redacted = UserProfilePathRegex().Replace(redacted, @"$1Users\<redacted>");
        return redacted;
    }

    private void PruneExpiredLogs()
    {
        try
        {
            var directory = Path.GetDirectoryName(_logFilePath);
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                return;
            }

            var cutoffUtc = DateTime.UtcNow.AddDays(-_retentionDays);
            foreach (var filePath in Directory.EnumerateFiles(directory, "*.jsonl"))
            {
                try
                {
                    var lastWriteUtc = File.GetLastWriteTimeUtc(filePath);
                    if (lastWriteUtc < cutoffUtc &&
                        !string.Equals(filePath, _logFilePath, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Delete(filePath);
                    }
                }
                catch (IOException)
                {
                    // Ignore locked log files during retention sweep
                }
                catch (UnauthorizedAccessException)
                {
                    // Ignore inaccessible files during retention sweep
                }
            }
        }
        catch (IOException)
        {
            // Non-fatal on startup
        }
    }

    private async Task ProcessLogQueueAsync()
    {
        try
        {
            var directory = Path.GetDirectoryName(_logFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            foreach (var entry in _messageQueue.GetConsumingEnumerable(_cts.Token))
            {
                try
                {
                    await using var stream = new FileStream(
                        _logFilePath,
                        FileMode.Append,
                        FileAccess.Write,
                        FileShare.ReadWrite,
                        bufferSize: 4096,
                        useAsync: true);
                    await using var writer = new StreamWriter(stream);
                    await writer.WriteLineAsync(entry).ConfigureAwait(false);

                    while (_messageQueue.TryTake(out var batchedEntry))
                    {
                        await writer.WriteLineAsync(batchedEntry).ConfigureAwait(false);
                    }
                    await writer.FlushAsync(_cts.Token).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // Avoid crashing background logger on transient file lock
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on disposal
        }
    }

    public void Dispose()
    {
        _messageQueue.CompleteAdding();
        try
        {
            // Allow queued crash entries a brief window to flush before cancelling
            if (!_processQueueTask.Wait(TimeSpan.FromMilliseconds(500)))
            {
                _cts.Cancel();
                _processQueueTask.Wait(TimeSpan.FromMilliseconds(500));
            }
        }
        catch (AggregateException)
        {
            // Ignore shutdown cancellation exceptions
        }
        _cts.Dispose();
        _messageQueue.Dispose();
    }

    [GeneratedRegex(@"(Bearer\s+)[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerTokenRegex();

    [GeneratedRegex(@"(?i)\b(password|passwd|pwd|token|secret|apikey|api_key|access_key)\s*[:=]\s*([^\s,;""']+)", RegexOptions.CultureInvariant)]
    private static partial Regex SecretKeyValueRegex();

    [GeneratedRegex(@"([A-Za-z]:\\)Users\\[^\\/\r\n]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UserProfilePathRegex();

    private sealed class FileLogger(string categoryName, FileLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            ArgumentNullException.ThrowIfNull(formatter);

            var payload = new
            {
                Timestamp = DateTimeOffset.UtcNow,
                CorrelationId = CorrelationContext.CurrentId,
                Level = logLevel.ToString(),
                Category = categoryName,
                EventId = eventId.Id,
                Message = RedactSensitiveData(formatter(state, exception)),
                Exception = exception is null ? null : RedactSensitiveData(exception.ToString())
            };

            var json = JsonSerializer.Serialize(payload);
            provider.EnqueueLogEntry(json);
        }
    }
}
