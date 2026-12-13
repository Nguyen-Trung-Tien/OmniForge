using Windows.UI.ViewManagement;

namespace OmniForge.App.Helpers;

/// <summary>
/// Queries Windows OS animation preferences (<see cref="UISettings.AnimationsEnabled"/>)
/// so transitions and skeleton shimmers respect Reduce Motion (150-250ms when enabled, 0ms when disabled).
/// </summary>
public static class MotionHelper
{
    private static readonly UISettings UiSettings = new();

    public static readonly TimeSpan FastDuration = TimeSpan.FromMilliseconds(150);
    public static readonly TimeSpan StandardDuration = TimeSpan.FromMilliseconds(220);

    public static bool AreAnimationsEnabled
    {
        get
        {
            try
            {
                return UiSettings.AnimationsEnabled;
            }
            catch
            {
                return true;
            }
        }
    }

    public static TimeSpan GetEffectiveDuration(TimeSpan preferred) =>
        AreAnimationsEnabled ? preferred : TimeSpan.Zero;
}
