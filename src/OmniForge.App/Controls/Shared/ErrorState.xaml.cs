using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using OmniForge.App.Helpers;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;

namespace OmniForge.App.Controls.Shared;

/// <summary>
/// Standardized Error State displaying localized message from <see cref="ErrorCode"/>,
/// <see cref="CorrelationId"/> with 1-click copy, and conditional Retry CTA.
/// </summary>
public sealed partial class ErrorState : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ErrorCodeProperty =
        DependencyProperty.Register(nameof(ErrorCode), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty CorrelationIdProperty =
        DependencyProperty.Register(nameof(CorrelationId), typeof(string), typeof(ErrorState), new PropertyMetadata(string.Empty, OnChanged));

    public static readonly DependencyProperty RetryCommandProperty =
        DependencyProperty.Register(nameof(RetryCommand), typeof(ICommand), typeof(ErrorState), new PropertyMetadata(null, OnChanged));

    public ErrorState()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string ErrorCode
    {
        get => (string)GetValue(ErrorCodeProperty);
        set => SetValue(ErrorCodeProperty, value);
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string CorrelationId
    {
        get => (string)GetValue(CorrelationIdProperty);
        set => SetValue(CorrelationIdProperty, value);
    }

    public ICommand? RetryCommand
    {
        get => (ICommand?)GetValue(RetryCommandProperty);
        set => SetValue(RetryCommandProperty, value);
    }

    public bool HasCorrelationId => !string.IsNullOrWhiteSpace(CorrelationId);
    public bool HasRetry => RetryCommand is not null;

    public string EffectiveMessage
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(ErrorCode))
            {
                var key = ErrorCodes.GetResourceKey(ErrorCode);
                var translated = LocalizationManager.Current?.Get(key);
                if (!string.IsNullOrWhiteSpace(translated) && !translated.StartsWith('['))
                {
                    return translated;
                }
            }
            return Message;
        }
    }

    private void CopyCorrelationButton_Click(object sender, RoutedEventArgs e)
    {
        if (HasCorrelationId)
        {
            _ = App.GetService<IClipboardService>()?.CopyText(CorrelationId);
        }
    }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ErrorState state)
        {
            state.Bindings.Update();
        }
    }
}
