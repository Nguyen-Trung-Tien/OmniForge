using OmniForge.Core.Common;
using OmniForge.Core.Models;

namespace OmniForge.Core.Contracts;

public interface IToolPresetRepository
{
    Task<Result<ToolPresetRecord>> CreateAsync(ToolPresetRecord preset, CancellationToken cancellationToken = default);

    Task<Result<ToolPresetRecord>> UpdateWithOptimisticLockAsync(ToolPresetRecord preset, CancellationToken cancellationToken = default);

    Task<Result<ToolPresetRecord?>> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<ToolPresetRecord>>> ListByModuleAsync(
        string moduleId,
        string orderBy = "updated_utc",
        bool descending = true,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
