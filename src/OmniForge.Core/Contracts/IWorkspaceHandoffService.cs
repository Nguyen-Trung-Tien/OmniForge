namespace OmniForge.Core.Contracts;

/// <summary>
/// Facilitates decoupled cross-module data handoff (e.g. sending scanned files or folders
/// from Dashboard or FileTools to BatchRename, Checksum, or FolderAnalyzer).
/// </summary>
public interface IWorkspaceHandoffService
{
    void SetPendingFiles(IReadOnlyList<string> filePaths);
    IReadOnlyList<string> ConsumePendingFiles();

    void SetPendingFolder(string folderPath);
    string? ConsumePendingFolder();
}
