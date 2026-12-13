using OmniForge.Core.Models;
using Windows.Graphics;

namespace OmniForge.App.Helpers;

/// <summary>
/// Pure helper for validating and clamping persisted <see cref="WindowPlacement"/>
/// against active monitor work areas so windows never restore off-screen when a secondary monitor is disconnected.
/// </summary>
public static class WindowPlacementHelper
{
    public const int MinWindowWidth = 680;
    public const int MinWindowHeight = 500;

    public static WindowPlacement ClampToWorkAreas(
        WindowPlacement? saved,
        IReadOnlyList<RectInt32> workAreas,
        RectInt32 primaryWorkArea)
    {
        int defaultWidth = Math.Clamp(1200, MinWindowWidth, Math.Max(MinWindowWidth, primaryWorkArea.Width));
        int defaultHeight = Math.Clamp(800, MinWindowHeight, Math.Max(MinWindowHeight, primaryWorkArea.Height));

        if (saved is null)
        {
            return CenterInWorkArea(primaryWorkArea, defaultWidth, defaultHeight, isMaximized: false);
        }

        int width = Math.Clamp(saved.Width, MinWindowWidth, Math.Max(MinWindowWidth, primaryWorkArea.Width));
        int height = Math.Clamp(saved.Height, MinWindowHeight, Math.Max(MinWindowHeight, primaryWorkArea.Height));

        // Find any connected display work area that contains at least a 120x80 visible intersection
        foreach (var area in workAreas)
        {
            int intersectLeft = Math.Max(saved.X, area.X);
            int intersectTop = Math.Max(saved.Y, area.Y);
            int intersectRight = Math.Min(saved.X + width, area.X + area.Width);
            int intersectBottom = Math.Min(saved.Y + height, area.Y + area.Height);

            if (intersectRight - intersectLeft >= 120 && intersectBottom - intersectTop >= 80)
            {
                int clampedWidth = Math.Clamp(saved.Width, MinWindowWidth, Math.Max(MinWindowWidth, area.Width));
                int clampedHeight = Math.Clamp(saved.Height, MinWindowHeight, Math.Max(MinWindowHeight, area.Height));
                int clampedX = Math.Clamp(saved.X, area.X, area.X + Math.Max(0, area.Width - clampedWidth));
                int clampedY = Math.Clamp(saved.Y, area.Y, area.Y + Math.Max(0, area.Height - clampedHeight));
                return new WindowPlacement(clampedX, clampedY, clampedWidth, clampedHeight, saved.IsMaximized);
            }
        }

        // Off-screen (e.g., secondary monitor unplugged): center on primary work area
        return CenterInWorkArea(primaryWorkArea, width, height, saved.IsMaximized);
    }

    private static WindowPlacement CenterInWorkArea(RectInt32 workArea, int width, int height, bool isMaximized)
    {
        int x = workArea.X + Math.Max(0, (workArea.Width - width) / 2);
        int y = workArea.Y + Math.Max(0, (workArea.Height - height) / 2);
        return new WindowPlacement(x, y, width, height, isMaximized);
    }
}
