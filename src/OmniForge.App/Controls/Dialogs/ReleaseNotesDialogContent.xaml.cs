using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Controls.Dialogs;

/// <summary>
/// Pure presentation modal content displaying version metadata, release notes, and a release page link.
/// </summary>
public sealed partial class ReleaseNotesDialogContent : UserControl
{
    public ReleaseNotesDialogContent(UpdateInfo release, ILocalizationService localizationService)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(localizationService);

        InitializeComponent();

        VersionBadgeTextBlock.Text = $"v{release.Version.TrimStart('v', 'V')}";

        if (release.IsPrerelease)
        {
            PrereleaseBadgeTextBlock.Text = localizationService.GetString(LocalizationKeys.Settings_Updates_ReleaseModal_Prerelease);
            PrereleaseBadgeBorder.Visibility = Visibility.Visible;
        }

        if (release.FileSizeBytes > 0)
        {
            SizeBadgeTextBlock.Text = ByteSizeFormatter.FormatBytes(release.FileSizeBytes);
            SizeBadgeBorder.Visibility = Visibility.Visible;
        }

        if (release.PublishedDate.HasValue)
        {
            var localDate = release.PublishedDate.Value.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
            PublishedDateTextBlock.Text = localizationService.GetFormattedString(
                LocalizationKeys.Settings_Updates_ReleaseModal_Published,
                localDate);
            PublishedDateTextBlock.Visibility = Visibility.Visible;
        }

        ReleaseNotesTextBlock.Text = string.IsNullOrWhiteSpace(release.ReleaseNotes)
            ? localizationService.GetString(LocalizationKeys.Settings_Updates_ReleaseModal_EmptyNotes)
            : release.ReleaseNotes.Trim();

        OpenReleasePageTextBlock.Text = localizationService.GetString(LocalizationKeys.Settings_Updates_OpenReleasePage);
        if (!string.IsNullOrWhiteSpace(release.ReleasePageUrl)
            && Uri.TryCreate(release.ReleasePageUrl, UriKind.Absolute, out var releaseUri)
            && (releaseUri.Scheme == Uri.UriSchemeHttps || releaseUri.Scheme == Uri.UriSchemeHttp))
        {
            OpenReleasePageLink.NavigateUri = releaseUri;
        }
        else
        {
            OpenReleasePageLink.Visibility = Visibility.Collapsed;
        }
    }
}
