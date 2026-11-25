using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace OmniForge.App.Controls.Dialogs;

public enum WinnerModalAction
{
    Close,
    SpinAgain,
    RemoveAndSpin
}

public sealed partial class LuckyWheelWinnerDialogContent : UserControl, IClosableDialogContent
{
    private readonly Action _copyAction;

    public WinnerModalAction SelectedAction { get; private set; } = WinnerModalAction.Close;
    public event EventHandler<bool>? CloseRequested;

    public LuckyWheelWinnerDialogContent(
        string winnerName,
        string probabilityText,
        string timestampText,
        Brush cardBrush,
        Brush contrastForegroundBrush,
        Action copyAction)
    {
        _copyAction = copyAction ?? throw new ArgumentNullException(nameof(copyAction));
        InitializeComponent();

        WinnerCardBorder.Background = cardBrush;
        WinnerNameText.Text = winnerName;
        WinnerNameText.Foreground = contrastForegroundBrush;
        ProbabilityText.Text = probabilityText;
        ProbabilityText.Foreground = contrastForegroundBrush;
        SeparatorText.Foreground = contrastForegroundBrush;
        TimestampText.Text = timestampText;
        TimestampText.Foreground = contrastForegroundBrush;
    }

    private void SpinAgainButton_Click(object sender, RoutedEventArgs e)
    {
        SelectedAction = WinnerModalAction.SpinAgain;
        CloseRequested?.Invoke(this, true);
    }

    private void RemoveAndSpinButton_Click(object sender, RoutedEventArgs e)
    {
        SelectedAction = WinnerModalAction.RemoveAndSpin;
        CloseRequested?.Invoke(this, true);
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        _copyAction();
    }
}
