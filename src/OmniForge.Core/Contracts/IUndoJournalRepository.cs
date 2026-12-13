using OmniForge.Core.Common;
using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

public interface IUndoJournalRepository
{
    Task<Result> CreateJournalWithEntriesAsync(
        UndoJournalRecord journal,
        IReadOnlyList<UndoEntryRecord> entries,
        CancellationToken cancellationToken = default);

    Task<Result<(UndoJournalRecord Journal, IReadOnlyList<UndoEntryRecord> Entries)?>> GetJournalWithEntriesAsync(
        string journalId,
        CancellationToken cancellationToken = default);

    Task<Result> UpdateJournalAndEntriesStatusAsync(
        string journalId,
        string journalStatus,
        DateTimeOffset? rolledBackUtc,
        IReadOnlyDictionary<long, string> entryStatuses,
        CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<UndoJournalRecord>>> ListRecentAsync(
        string? moduleId = null,
        int limit = 50,
        string orderBy = "created_utc",
        bool descending = true,
        CancellationToken cancellationToken = default);
}
