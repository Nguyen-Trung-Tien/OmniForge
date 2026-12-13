using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using OmniForge.App.Helpers;
using OmniForge.App.Services;
using OmniForge.App.ViewModels;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;
using OmniForge.Services;
using Windows.Graphics;
using WinRT.Interop;

namespace OmniForge.App.Views;

/// <summary>
/// Root Shell Window providing fluent layout, custom titlebar, MicaAlt backdrop, live theme switching, and navigation host.
/// </summary>
public sealed partial class MainWindow : Window
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int pvAttribute, int cbAttribute);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;

    private readonly ISettingsService _settingsService;
    private readonly ILocalizationService _localizationService;
    private bool _isMicaEnabled = true;
    private bool _isWindowActive = true;
    private string _currentThemeSetting = "Default";
    private bool _isForceClosing;

    public MainWindowViewModel ViewModel { get; }

    public MainWindow(
        MainWindowViewModel viewModel,
        INavigationService navigationService,
        ISettingsService settingsService,
        ILocalizationService localizationService,
        DialogService dialogService)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _localizationService = localizationService ?? throw new ArgumentNullException(nameof(localizationService));

        InitializeComponent();

        dialogService?.Initialize(RootGrid);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);
        Activated += OnWindowActivated;

        // Configure Win32 AppWindow Icon from high-DPI multi-layer app.ico
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }

        if (navigationService is NavigationService navService)
        {
            navService.Initialize(ContentFrame);
            navService.Navigated += (sender, pageType) =>
            {
                if (ContentFrame.Content is FrameworkElement page && Content is FrameworkElement root)
                {
                    page.RequestedTheme = root.RequestedTheme;
                }

                var dirtyAware = ContentFrame.Content as IDirtyStateAware
                    ?? ContentFrame.Content?.GetType().GetProperty("ViewModel")?.GetValue(ContentFrame.Content) as IDirtyStateAware;
                ViewModel.SetActiveDirtyStateAware(dirtyAware);
            };
        }

        AppWindow.Closing += OnAppWindowClosing;

        if (Content is FrameworkElement rootElement)
        {
            rootElement.ActualThemeChanged += OnRootElementActualThemeChanged;
        }

        // Initialize persistent theme, window geometry, and navigation state
        _ = InitializeWindowSettingsAsync();

        // Listen for language changes to update native Settings item text
        _localizationService.LanguageChanged += (_, _) => DispatcherQueue?.TryEnqueue(UpdateLocalizedChrome);
        NavView.Loaded += (_, _) => UpdateLocalizedChrome();

        // Trigger initial item binding and restore last module navigation
        ViewModel.RefreshNavigationItems();
        _ = ViewModel.RestoreInitialSelectionAsync();

        var settingsAccelerator = new Microsoft.UI.Xaml.Input.KeyboardAccelerator
        {
            Key = (Windows.System.VirtualKey)188,
            Modifiers = Windows.System.VirtualKeyModifiers.Control
        };
        settingsAccelerator.Invoked += (_, args) =>
        {
            ViewModel.NavigateSettingsCommand.Execute(null);
            args.Handled = true;
        };
        RootGrid.KeyboardAccelerators.Add(settingsAccelerator);
    }

    private void OnRootElementActualThemeChanged(FrameworkElement sender, object args)
    {
        SyncThemeChrome(sender.ActualTheme);
    }

    private void SyncThemeChrome(ElementTheme actualTheme)
    {
        bool isDark = DetermineIsDark(_currentThemeSetting, actualTheme);
        UpdateDwmImmersiveDarkMode(isDark);
        UpdateTitleBarButtonColors(isDark);
        UpdateBackdropAndBackground(isDark);
    }

    private static bool DetermineIsDark(string themeSetting, ElementTheme actualTheme)
    {
        return themeSetting switch
        {
            "Dark" => true,
            "Light" => false,
            _ => actualTheme == ElementTheme.Dark || (actualTheme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark)
        };
    }

    private void UpdateLocalizedChrome()
    {
        if (NavView.SettingsItem is NavigationViewItem settingsItem)
        {
            settingsItem.Content = _localizationService.GetString(LocalizationKeys.Nav_Settings);
        }
    }

    private async Task InitializeWindowSettingsAsync()
    {
        try
        {
            // 1. Configure minimum window dimensions
            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.PreferredMinimumWidth = WindowPlacementHelper.MinWindowWidth;
                presenter.PreferredMinimumHeight = WindowPlacementHelper.MinWindowHeight;
            }

            // 2. Load initial theme & MicaAlt state
            _isMicaEnabled = await _settingsService.GetSettingAsync("General.EnableMicaAlt", true).ConfigureAwait(true);
            var theme = await _settingsService.GetThemeAsync().ConfigureAwait(true);
            DispatcherQueue?.TryEnqueue(() => ApplyTheme(theme));

            // 3. Restore and clamp window placement across connected monitors
            var savedPlacement = await _settingsService.GetWindowPlacementAsync().ConfigureAwait(true);
            DispatcherQueue?.TryEnqueue(() => RestoreClampedWindowPlacement(savedPlacement));
        }
        catch
        {
            // Defensive fault isolation during window initialization
        }

        // 4. React to dynamic live setting switches (Theme, MicaAlt)
        _settingsService.SettingChanged += OnSettingsChanged;

        // 5. Persist window placement on window close
        Closed += (_, _) =>
        {
            _settingsService.SettingChanged -= OnSettingsChanged;
            Activated -= OnWindowActivated;
            SaveCurrentWindowPlacement();
        };
    }

    private void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        _isWindowActive = args.WindowActivationState != WindowActivationState.Deactivated;
        var actualTheme = (Content as FrameworkElement)?.ActualTheme ?? ElementTheme.Default;
        SyncThemeChrome(actualTheme);
        if (TitleBarTitleText is not null)
        {
            TitleBarTitleText.Opacity = _isWindowActive ? 1.0 : 0.65;
        }
    }

    private void RestoreClampedWindowPlacement(WindowPlacement? saved)
    {
        try
        {
            var allAreas = DisplayArea.FindAll();
            var workAreas = new List<RectInt32>(allAreas.Count);
            for (int i = 0; i < allAreas.Count; i++)
            {
                workAreas.Add(allAreas[i].WorkArea);
            }

            var primary = DisplayArea.Primary?.WorkArea ?? new RectInt32(0, 0, 1280, 800);
            var clamped = WindowPlacementHelper.ClampToWorkAreas(saved, workAreas, primary);

            AppWindow.MoveAndResize(new RectInt32(clamped.X, clamped.Y, clamped.Width, clamped.Height));

            if (clamped.IsMaximized && AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.Maximize();
            }
        }
        catch
        {
            CenterOnScreen();
        }
    }

    private void SaveCurrentWindowPlacement()
    {
        try
        {
            bool isMaximized = AppWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Maximized;
            var pos = AppWindow.Position;
            var size = AppWindow.Size;
            if (size.Width >= WindowPlacementHelper.MinWindowWidth && size.Height >= WindowPlacementHelper.MinWindowHeight)
            {
                var placement = new WindowPlacement(pos.X, pos.Y, size.Width, size.Height, isMaximized);
                _ = _settingsService.SetWindowPlacementAsync(placement);
            }
        }
        catch
        {
            // Fault isolation on shutdown
        }
    }

    private void OnSettingsChanged(object? sender, string key)
    {
        if (string.Equals(key, SettingsService.ThemeSettingKey, StringComparison.OrdinalIgnoreCase))
        {
            DispatcherQueue?.TryEnqueue(async () =>
            {
                try
                {
                    var theme = await _settingsService.GetThemeAsync().ConfigureAwait(true);
                    ApplyTheme(theme);
                }
                catch
                {
                    // Fault isolation
                }
            });
        }
        else if (string.Equals(key, "General.EnableMicaAlt", StringComparison.OrdinalIgnoreCase))
        {
            DispatcherQueue?.TryEnqueue(async () =>
            {
                try
                {
                    _isMicaEnabled = await _settingsService.GetSettingAsync("General.EnableMicaAlt", true).ConfigureAwait(true);
                    SyncThemeChrome((Content as FrameworkElement)?.ActualTheme ?? ElementTheme.Default);
                }
                catch
                {
                    // Fault isolation
                }
            });
        }
    }

    /// <summary>
    /// Centers the application window on the current active display monitor's usable work area (excluding taskbar).
    /// </summary>
    public void CenterOnScreen(int? preferredWidth = null, int? preferredHeight = null)
    {
        try
        {
            var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (displayArea is null) return;

            var workArea = displayArea.WorkArea;

            // Compute ideal default dimensions if not specified or out of bounds
            int targetWidth = preferredWidth is >= 680
                ? Math.Min(preferredWidth.Value, workArea.Width)
                : Math.Min(1200, (int)(workArea.Width * 0.82));

            int targetHeight = preferredHeight is >= 500
                ? Math.Min(preferredHeight.Value, workArea.Height)
                : Math.Min(780, (int)(workArea.Height * 0.82));

            // Ensure dimensions respect absolute min limits
            targetWidth = Math.Clamp(targetWidth, 680, workArea.Width);
            targetHeight = Math.Clamp(targetHeight, 500, workArea.Height);

            // Calculate centered origin coordinates
            int x = workArea.X + (workArea.Width - targetWidth) / 2;
            int y = workArea.Y + (workArea.Height - targetHeight) / 2;

            AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(x, y, targetWidth, targetHeight));
        }
        catch
        {
            // Defensive fault isolation: fallback to OS default if DisplayArea query fails
        }
    }

    private void ApplyTheme(string theme)
    {
        _currentThemeSetting = string.IsNullOrWhiteSpace(theme) ? "Default" : theme;

        if (Content is FrameworkElement rootElement)
        {
            var elementTheme = _currentThemeSetting switch
            {
                "Light" => ElementTheme.Light,
                "Dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };

            rootElement.RequestedTheme = elementTheme;

            if (NavView is not null)
            {
                NavView.RequestedTheme = elementTheme;
            }

            if (TitleBarContainer is not null)
            {
                TitleBarContainer.RequestedTheme = elementTheme;
            }

            if (ContentFrame is not null)
            {
                ContentFrame.RequestedTheme = elementTheme;
            }

            if (ContentFrame?.Content is FrameworkElement pageContent)
            {
                pageContent.RequestedTheme = elementTheme;
            }

            SyncThemeChrome(rootElement.ActualTheme);
            // Re-sync after WinUI 3 finishes propagating ActualTheme for ElementTheme.Default
            DispatcherQueue?.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                SyncThemeChrome(rootElement.ActualTheme);
            });
        }
    }

    private void UpdateBackdropAndBackground(bool isDark)
    {
        if (RootGrid is null) return;

        bool isMicaSupported = Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported();

        if (_isMicaEnabled && isMicaSupported && _isWindowActive)
        {
            if (SystemBackdrop is not MicaBackdrop)
            {
                SystemBackdrop = new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };
            }
            RootGrid.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        }
        else
        {
            if (SystemBackdrop is not null)
            {
                SystemBackdrop = null;
            }

            // Inactive window canvas (#ECECEC Light / #1C1C1C Dark) or active fallback (#F3F3F3 Light / #202020 Dark)
            var color = !_isWindowActive
                ? (isDark ? Windows.UI.Color.FromArgb(255, 28, 28, 28) : Windows.UI.Color.FromArgb(255, 236, 236, 236))
                : (isDark ? Windows.UI.Color.FromArgb(255, 32, 32, 32) : Windows.UI.Color.FromArgb(255, 243, 243, 243));

            RootGrid.Background = new SolidColorBrush(color);
        }
    }

    private void UpdateDwmImmersiveDarkMode(bool isDark)
    {
        try
        {
            var hwnd = WindowNative.GetWindowHandle(this);
            if (hwnd != IntPtr.Zero)
            {
                int useDarkMode = isDark ? 1 : 0;
                int hr = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDarkMode, sizeof(int));
                if (hr != 0)
                {
                    _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDarkMode, sizeof(int));
                }
            }
        }
        catch
        {
            // Graceful fallback on platforms without DWM support
        }
    }

    private void UpdateTitleBarButtonColors(bool isDark)
    {
        if (AppWindowTitleBar.IsCustomizationSupported() && AppWindow?.TitleBar is { } titleBar)
        {
            var foregroundColor = isDark
                ? Windows.UI.Color.FromArgb(255, 255, 255, 255)
                : Windows.UI.Color.FromArgb(255, 30, 30, 30);

            var hoverBgColor = isDark
                ? Windows.UI.Color.FromArgb(30, 255, 255, 255)
                : Windows.UI.Color.FromArgb(30, 0, 0, 0);

            var pressedBgColor = isDark
                ? Windows.UI.Color.FromArgb(45, 255, 255, 255)
                : Windows.UI.Color.FromArgb(45, 0, 0, 0);

            var inactiveForegroundColor = isDark
                ? Windows.UI.Color.FromArgb(120, 255, 255, 255)
                : Windows.UI.Color.FromArgb(120, 0, 0, 0);

            var transparent = Windows.UI.Color.FromArgb(0, 0, 0, 0);

            titleBar.BackgroundColor = transparent;
            titleBar.InactiveBackgroundColor = transparent;
            titleBar.ButtonBackgroundColor = transparent;
            titleBar.ButtonInactiveBackgroundColor = transparent;

            titleBar.ButtonForegroundColor = foregroundColor;
            titleBar.ButtonHoverForegroundColor = foregroundColor;
            titleBar.ButtonPressedForegroundColor = foregroundColor;
            titleBar.ButtonInactiveForegroundColor = inactiveForegroundColor;

            titleBar.ButtonHoverBackgroundColor = hoverBgColor;
            titleBar.ButtonPressedBackgroundColor = pressedBgColor;
        }
    }

    private void NavView_BackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
    {
        ViewModel.GoBackCommand.Execute(null);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            ViewModel.NavigateSettingsCommand.Execute(null);
            return;
        }

        NavigationItemViewModel? targetItem = null;

        if (args.SelectedItem is NavigationItemViewModel navItem)
        {
            targetItem = navItem;
        }
        else if (args.SelectedItemContainer?.Tag is NavigationItemViewModel tagItem)
        {
            targetItem = tagItem;
        }
        else if (args.SelectedItemContainer?.DataContext is NavigationItemViewModel dcItem)
        {
            targetItem = dcItem;
        }
        else if (args.SelectedItemContainer?.Content is NavigationItemViewModel contentItem)
        {
            targetItem = contentItem;
        }

        if (targetItem is not null)
        {
            ViewModel.NavigateItemCommand.Execute(targetItem);
        }
    }

    private void SearchBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var query = args.ChosenSuggestion?.ToString() ?? args.QueryText;
        ViewModel.AutoSuggestQuerySubmittedCommand.Execute(query);
    }

    private void SearchBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is string selectedText)
        {
            ViewModel.AutoSuggestQuerySubmittedCommand.Execute(selectedText);
        }
    }

    private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_isForceClosing || !ViewModel.HasUnsavedChangesOnActivePage)
        {
            return;
        }

        args.Cancel = true;
        bool canLeave = await ViewModel.ConfirmLeaveCurrentPageAsync();
        if (canLeave)
        {
            _isForceClosing = true;
            Close();
        }
    }

    private void QuickSearchAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender, Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        ViewModel.OpenCommandPaletteCommand.Execute(null);
        args.Handled = true;
    }
}
