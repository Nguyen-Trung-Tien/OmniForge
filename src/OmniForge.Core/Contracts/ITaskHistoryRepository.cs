using OmniForge.Core.Common;
using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

public interface ITaskHistoryRepository
{
    Task<Result> RecordAsync(TaskHistoryRecord record, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<TaskHistoryRecord>>> QueryAsync(
        string? moduleId = null,
        int limit = 100,
        string orderBy = "created_utc",
        bool descending = true,
        CancellationToken cancellationToken = default);
}
