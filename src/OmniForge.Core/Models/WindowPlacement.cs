namespace OmniForge.Core.Models;

/// <summary>
/// Persisted main window bounds and maximize state for multi-monitor restore.
/// </summary>
public sealed record WindowPlacement(
    int X,
    int Y,
    int Width,
    int Height,
    bool IsMaximized);
