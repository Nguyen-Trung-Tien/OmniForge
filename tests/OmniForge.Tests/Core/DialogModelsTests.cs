using OmniForge.Core.Models;
using Xunit;

namespace OmniForge.Tests.Core;

public class DialogModelsTests
{
    [Fact]
    public void ThemeOptionItem_ToString_ShouldReturnDisplayName()
    {
        var option = new ThemeOptionItem("Dark", "Tối (Dark)");

        Assert.Equal("Dark", option.Key);
        Assert.Equal("Tối (Dark)", option.DisplayName);
        Assert.Equal("Tối (Dark)", option.ToString());
    }

    [Fact]
    public void ToastNotificationItem_ShouldPreserveProperties()
    {
        var id = Guid.NewGuid();
        var toast = new ToastNotificationItem(id, "Saved", "Preferences updated", DialogSeverity.Success, 4000);

        Assert.Equal(id, toast.Id);
        Assert.Equal("Saved", toast.Title);
        Assert.Equal("Preferences updated", toast.Message);
        Assert.Equal(DialogSeverity.Success, toast.Severity);
        Assert.Equal(4000, toast.DurationMs);
    }
}
