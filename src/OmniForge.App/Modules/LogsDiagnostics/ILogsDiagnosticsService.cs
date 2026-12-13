using System.Text.Json;
using OmniForge.Core.Common;

namespace OmniForge.App.Modules.LogsDiagnostics;

public sealed record LogEntryModel(
    string Timestamp,
    string Level,
    string Category,
    string Message,
    string CorrelationId,
    string RawLine);

public interface ILogsDiagnosticsService
{
    string GetLogsFolderPath();
    string GetBackupsFolderPath();
    Task<Result<IReadOnlyList<LogEntryModel>>> ReadRecentLogsAsync(int maxEntries = 500, CancellationToken cancellationToken = default);
}

public sealed class LogsDiagnosticsService : ILogsDiagnosticsService
{
    public string GetLogsFolderPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniForge", "Logs");

    public string GetBackupsFolderPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OmniForge", "Backups");

    public async Task<Result<IReadOnlyList<LogEntryModel>>> ReadRecentLogsAsync(
        int maxEntries = 500,
        CancellationToken cancellationToken = default)
    {
        var logsDir = GetLogsFolderPath();
        if (!Directory.Exists(logsDir))
        {
            return Result.Success<IReadOnlyList<LogEntryModel>>([]);
        }

        try
        {
            return await Task.Run(async () =>
            {
                var files = Directory.EnumerateFiles(logsDir, "*.jsonl")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .Take(5)
                    .ToList();

                var entries = new List<LogEntryModel>();
                foreach (var file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var reader = new StreamReader(stream);

                    while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;
                        entries.Add(ParseJsonLine(line));
                    }
                }

                var ordered = entries
                    .OrderByDescending(e => e.Timestamp, StringComparer.Ordinal)
                    .Take(maxEntries)
                    .ToList();

                return Result.Success<IReadOnlyList<LogEntryModel>>(ordered);
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<IReadOnlyList<LogEntryModel>>(ErrorCodes.INTERNAL_CANCELLED);
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Failure<IReadOnlyList<LogEntryModel>>(ErrorCodes.OS_PERM_DENIED);
        }
        catch (Exception ex)
        {
            return Result.Failure<IReadOnlyList<LogEntryModel>>(
                ErrorCodes.INTERNAL_UNEXPECTED,
                new Dictionary<string, string> { ["exception"] = ex.GetType().Name });
        }
    }

    private static LogEntryModel ParseJsonLine(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            string ts = root.TryGetProperty("timestamp", out var t) ? t.GetString() ?? string.Empty :
                        root.TryGetProperty("Timestamp", out var t2) ? t2.GetString() ?? string.Empty : string.Empty;
            string lvl = root.TryGetProperty("level", out var l) ? l.GetString() ?? "Info" :
                         root.TryGetProperty("Level", out var l2) ? l2.GetString() ?? "Info" : "Info";
            string cat = root.TryGetProperty("category", out var c) ? c.GetString() ?? string.Empty :
                         root.TryGetProperty("Category", out var c2) ? c2.GetString() ?? string.Empty : string.Empty;
            string msg = root.TryGetProperty("message", out var m) ? m.GetString() ?? line :
                         root.TryGetProperty("Message", out var m2) ? m2.GetString() ?? line : line;
            string corr = root.TryGetProperty("correlationId", out var cr) ? cr.GetString() ?? string.Empty :
                          root.TryGetProperty("CorrelationId", out var cr2) ? cr2.GetString() ?? string.Empty : string.Empty;

            return new LogEntryModel(ts, lvl, cat, msg, corr, line);
        }
        catch
        {
            return new LogEntryModel(string.Empty, "Info", string.Empty, line, string.Empty, line);
        }
    }
}
