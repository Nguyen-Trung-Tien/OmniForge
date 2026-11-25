using OmniForge.Core.Contracts;

namespace OmniForge.Services;

/// <summary>
/// Thread-safe in-memory handoff buffer for passing file/folder selections between modules.
/// </summary>
public sealed class WorkspaceHandoffService : IWorkspaceHandoffService
{
    private readonly object _lock = new();
    private List<string> _pendingFiles = [];
    private string? _pendingFolder;

    public void SetPendingFiles(IReadOnlyList<string> filePaths)
    {
        if (filePaths is null) return;
        lock (_lock)
        {
            _pendingFiles = [.. filePaths.Where(p => !string.IsNullOrWhiteSpace(p))];
        }
    }

    public IReadOnlyList<string> ConsumePendingFiles()
    {
        lock (_lock)
        {
            if (_pendingFiles.Count == 0) return [];
            var result = _pendingFiles.ToList();
            _pendingFiles.Clear();
            return result;
        }
    }

    public void SetPendingFolder(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath)) return;
        lock (_lock)
        {
            _pendingFolder = folderPath;
        }
    }

    public string? ConsumePendingFolder()
    {
        lock (_lock)
        {
            var folder = _pendingFolder;
            _pendingFolder = null;
            return folder;
        }
    }
}
