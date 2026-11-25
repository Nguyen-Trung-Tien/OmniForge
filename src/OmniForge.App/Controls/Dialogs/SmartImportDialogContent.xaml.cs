using System.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace OmniForge.App.Controls.Dialogs;

public sealed class SmartImportDialogModel
{
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public required string TabFileLabel { get; init; }
    public required string TabPasteLabel { get; init; }
    public required string ChooseFileLabel { get; init; }
    public required string PasteTipLabel { get; init; }
    public required string PastePlaceholder { get; init; }
    public required string ModeLabel { get; init; }
    public required string ReplaceLabel { get; init; }
    public required string AppendLabel { get; init; }
    public string? SanitizeLabel { get; init; }
    public bool ShowSanitizeOption { get; init; }

    public int TabIndex { get; set; }
    public string FileStatusText { get; set; } = string.Empty;
    public string PayloadText { get; set; } = string.Empty;
    public bool IsReplaceMode { get; set; } = true;
    public bool SanitizeCharacters { get; set; } = true;
    public bool HasPreview { get; set; }
    public string PreviewSummary { get; set; } = string.Empty;
    public IEnumerable? PreviewItems { get; set; }

    public required Func<Task> PickFileAsync { get; init; }
}

public sealed partial class SmartImportDialogContent : UserControl
{
    private readonly SmartImportDialogModel _model;
    private bool _isInitializing = true;

    public SmartImportDialogContent(SmartImportDialogModel model)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        InitializeComponent();

        TitleText.Text = model.Title;
        SubtitleText.Text = model.Subtitle;
        FileTabItem.Header = model.TabFileLabel;
        PasteTabItem.Header = model.TabPasteLabel;
        ChooseFileButtonText.Text = model.ChooseFileLabel;
        PasteTipText.Text = model.PasteTipLabel;
        PayloadTextBox.PlaceholderText = model.PastePlaceholder;
        ModeLabelText.Text = model.ModeLabel;
        ReplaceRadioText.Text = model.ReplaceLabel;
        AppendRadioText.Text = model.AppendLabel;

        if (model.ShowSanitizeOption && !string.IsNullOrEmpty(model.SanitizeLabel))
        {
            SanitizeCheckBox.Visibility = Visibility.Visible;
            SanitizeCheckBox.Content = model.SanitizeLabel;
            SanitizeCheckBox.IsChecked = model.SanitizeCharacters;
        }

        SourcePivot.SelectedIndex = model.TabIndex;
        PayloadTextBox.Text = model.PayloadText;
        ReplaceRadio.IsChecked = model.IsReplaceMode;
        AppendRadio.IsChecked = !model.IsReplaceMode;
        RefreshPreview();

        _isInitializing = false;
    }

    public void RefreshPreview()
    {
        FileStatusText.Text = _model.FileStatusText;
        PreviewSummaryText.Text = _model.PreviewSummary;
        PreviewListView.ItemsSource = _model.PreviewItems;
        PreviewPanel.Visibility = _model.HasPreview ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void ChooseFileButton_Click(object sender, RoutedEventArgs e)
    {
        ChooseFileButton.IsEnabled = false;
        try
        {
            await _model.PickFileAsync();
            RefreshPreview();
        }
        finally
        {
            ChooseFileButton.IsEnabled = true;
        }
    }

    private void SourcePivot_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        _model.TabIndex = SourcePivot.SelectedIndex;
    }

    private void PayloadTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        _model.PayloadText = PayloadTextBox.Text;
    }

    private void ModeRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _model.IsReplaceMode = ReplaceRadio.IsChecked == true;
    }

    private void SanitizeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _model.SanitizeCharacters = SanitizeCheckBox.IsChecked == true;
    }
}
