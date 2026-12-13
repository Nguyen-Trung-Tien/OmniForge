using OmniForge.Core.Common;
using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

/// <summary>
/// Append-only audit log repository. Update and Delete operations are intentionally omitted.
/// </summary>
public interface IAuditLogRepository
{
    Task<Result> AppendAsync(AuditLogRecord record, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<AuditLogRecord>>> QueryAsync(
        string? correlationId = null,
        int limit = 100,
        string orderBy = "created_utc",
        bool descending = true,
        CancellationToken cancellationToken = default);
}
