namespace OmniForge.Core.Contracts;

/// <summary>
/// Implemented by ViewModels or Pages that hold unsaved user edits and require
/// confirmation before navigating away or closing the application window.
/// </summary>
public interface IDirtyStateAware
{
    bool HasUnsavedChanges { get; }

    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default);

    void DiscardUnsavedChanges();
}
