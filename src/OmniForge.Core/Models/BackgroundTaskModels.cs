namespace OmniForge.Core.Models;

/// <summary>
/// Real-time progress payload emitted by background workers managed by <see cref="Contracts.IBackgroundTaskRunner"/>.
/// </summary>
public sealed record TaskProgressReport(
    string TaskId,
    string ModuleId,
    double Percentage,
    long ItemsProcessed,
    long TotalItems,
    string? StatusKey = null);
