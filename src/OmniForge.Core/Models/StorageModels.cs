namespace OmniForge.Core.Models;

public sealed record UndoJournalRecord(
    string Id,
    string ModuleId,
    string Summary,
    string Status,
    DateTimeOffset CreatedUtc,
    DateTimeOffset? RolledBackUtc = null);

public sealed record UndoEntryRecord(
    long Id,
    string JournalId,
    int SeqOrder,
    string OpType,
    string SourcePath,
    string TargetPath,
    string Status);

public sealed record ToolPresetRecord(
    string Id,
    string ModuleId,
    string Name,
    string PayloadJson,
    bool IsPinned,
    DateTimeOffset UpdatedUtc,
    int Version = 1);

public sealed record TaskHistoryRecord(
    string Id,
    string ModuleId,
    string CorrelationId,
    string Status,
    int ItemsProcessed,
    long DurationMs,
    string? ErrorCode,
    DateTimeOffset CreatedUtc);

public sealed record AuditLogRecord(
    long Id,
    string CorrelationId,
    string ModuleId,
    string Action,
    string DetailJson,
    DateTimeOffset CreatedUtc);
