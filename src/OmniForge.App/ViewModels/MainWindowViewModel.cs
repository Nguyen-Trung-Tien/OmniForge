using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OmniForge.App.Controls.Dialogs;
using OmniForge.App.Controls.Shared;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.ViewModels;

/// <summary>
/// Root Shell ViewModel governing application chrome, navigation hierarchy, search filtering, and dynamic module switching.
/// </summary>
public partial class MainWindowViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;
    private readonly IToolRegistryService _toolRegistry;
    private readonly ISettingsService _settingsService;
    private readonly ILocalizationService _localizationService;
    private readonly IDispatcherService _dispatcherService;
    private readonly IDialogService? _dialogService;
    private readonly INotificationService? _notificationService;
    private readonly IBackgroundTaskRunner? _backgroundTaskRunner;
    private readonly IUpdateService? _updateService;
    private readonly ILogger<MainWindowViewModel> _logger;
    private bool _hasRestoredInitialSelection;
    private string? _activeModuleId;
    private IDirtyStateAware? _activeDirtyStateAware;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveJobs))]
    public partial int ActiveJobCount { get; set; }

    public bool HasActiveJobs => ActiveJobCount > 0;

    [ObservableProperty]
    public partial string JobStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UpdateStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasUpdateAction { get; set; }

    [ObservableProperty]
    public partial string CurrentLanguageLabel { get; set; } = "vi-VN";

    [ObservableProperty]
    public partial string AppTitle { get; set; } = "OmniForge Utility Suite";

    [ObservableProperty]
    public partial string CurrentSectionTitle { get; set; } = "Dashboard";

    [ObservableProperty]
    public partial bool CanGoBack { get; set; }

    [ObservableProperty]
    public partial object? SelectedItem { get; set; }

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SearchPlaceholder { get; set; } = "Search utilities...";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShellError))]
    public partial string? ShellErrorMessage { get; set; }

    public bool HasShellError => !string.IsNullOrEmpty(ShellErrorMessage);

    public ObservableCollection<NavigationItemViewModel> NavigationItems { get; } = [];

    public ObservableCollection<object> GroupedMenuItems { get; } = [];

    public ObservableCollection<string> SearchSuggestions { get; } = [];

    public ObservableCollection<ToastItemViewModel> ActiveToasts { get; } = [];

    public MainWindowViewModel(
        INavigationService navigationService,
        IToolRegistryService toolRegistry,
        ISettingsService settingsService,
        ILocalizationService localizationService,
        IDispatcherService dispatcherService,
        IDialogService? dialogService = null,
        INotificationService? notificationService = null,
        IBackgroundTaskRunner? backgroundTaskRunner = null,
        IUpdateService? updateService = null,
        ILogger<MainWindowViewModel>? logger = null)
    {
        _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        _toolRegistry = toolRegistry ?? throw new ArgumentNullException(nameof(toolRegistry));
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _localizationService = localizationService ?? throw new ArgumentNullException(nameof(localizationService));
        _dispatcherService = dispatcherService ?? throw new ArgumentNullException(nameof(dispatcherService));
        _dialogService = dialogService;
        _notificationService = notificationService;
        _backgroundTaskRunner = backgroundTaskRunner;
        _updateService = updateService;
        _logger = logger ?? NullLogger<MainWindowViewModel>.Instance;

        _toolRegistry.ModulesChanged += OnModulesChanged;
        _navigationService.Navigated += OnNavigated;
        _localizationService.LanguageChanged += OnLanguageChanged;

        if (_backgroundTaskRunner is not null)
        {
            ActiveJobCount = _backgroundTaskRunner.ActiveJobCount;
            _backgroundTaskRunner.ActiveJobCountChanged += OnActiveJobCountChanged;
        }

        if (_updateService is not null)
        {
            _updateService.StateChanged += OnUpdateStateChanged;
        }

        if (_notificationService is not null)
        {
            _notificationService.ToastRequested += OnToastRequested;
            _notificationService.DismissAllRequested += OnDismissAllToastsRequested;
        }

        AppTitle = _localizationService.GetString(LocalizationKeys.Nav_AppTitle);
        SearchPlaceholder = _localizationService.GetString(LocalizationKeys.Common_SearchPlaceholder);
        RefreshStatusBarText();
        RefreshNavigationItems();

        if (_updateService is not null)
        {
            _ = RunStartupUpdateCheckAsync();
        }
    }

    private async Task RunStartupUpdateCheckAsync()
    {
        try
        {
            var autoCheckResult = await _updateService!.GetAutoCheckOnStartupAsync().ConfigureAwait(false);
            if (!autoCheckResult.IsSuccess || !autoCheckResult.Value)
            {
                return;
            }

            var channelResult = await _updateService.GetChannelAsync().ConfigureAwait(false);
            var channel = channelResult.IsSuccess ? channelResult.Value : UpdateChannel.Stable;

            var checkResult = await _updateService.CheckForUpdatesAsync(channel).ConfigureAwait(false);
            if (!checkResult.IsSuccess || !checkResult.Value.IsUpdateAvailable || checkResult.Value.LatestRelease is null)
            {
                return;
            }

            var release = checkResult.Value.LatestRelease;
            _notificationService?.ShowToast(
                _localizationService.GetFormattedString(LocalizationKeys.Settings_Updates_Toast_UpdateAvailableMsg, release.Version),
                _localizationService.GetString(LocalizationKeys.Settings_Updates_Toast_UpdateAvailableTitle),
                DialogSeverity.Info,
                durationMs: 9000,
                actionLabel: _localizationService.GetString(LocalizationKeys.Settings_Updates_Toast_ViewRelease),
                actionCallback: () => _dispatcherService.TryEnqueue(() => _ = OpenReleaseModalAsync(release)),
                deduplicationKey: "startup-update-available");
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Silent startup update check skipped.");
        }
    }

    private async Task OpenReleaseModalAsync(UpdateInfo release)
    {
        if (_dialogService is null)
        {
            await NavigateSettingsAsync().ConfigureAwait(false);
            return;
        }

        var content = new ReleaseNotesDialogContent(release, _localizationService);
        var confirmed = await _dialogService.ShowCustomModalAsync(
            release.DisplayName,
            content,
            primaryButtonText: _localizationService.GetString(LocalizationKeys.Settings_Updates_Download),
            closeButtonText: _localizationService.GetString(LocalizationKeys.Common_Close)).ConfigureAwait(true);

        if (confirmed)
        {
            await NavigateSettingsAsync().ConfigureAwait(true);
        }
    }

    private void OnActiveJobCountChanged(object? sender, int count)
    {
        _dispatcherService.TryEnqueue(() =>
        {
            ActiveJobCount = count;
            RefreshStatusBarText();
        });
    }

    private void OnUpdateStateChanged(object? sender, UpdateState state)
    {
        _dispatcherService.TryEnqueue(RefreshStatusBarText);
    }

    private void RefreshStatusBarText()
    {
        CurrentLanguageLabel = _localizationService.CurrentCultureTag;
        JobStatusText = ActiveJobCount > 0
            ? _localizationService.GetFormattedString(LocalizationKeys.Shell_StatusBar_JobsActive, ActiveJobCount)
            : _localizationService.GetString(LocalizationKeys.Shell_StatusBar_JobsIdle);

        var updateState = _updateService?.CurrentState ?? UpdateState.Idle;
        HasUpdateAction = updateState is UpdateState.UpdateAvailable or UpdateState.ReadyToInstall;
        UpdateStatusText = updateState switch
        {
            UpdateState.ReadyToInstall => _localizationService.GetString(LocalizationKeys.Shell_StatusBar_UpdateReady),
            UpdateState.UpdateAvailable => _localizationService.GetString(LocalizationKeys.Shell_StatusBar_UpdateAvailable),
            _ => _localizationService.GetString(LocalizationKeys.Shell_StatusBar_UpToDate)
        };
    }

    [RelayCommand]
    private async Task CancelAllJobsAsync()
    {
        if (_backgroundTaskRunner is not null)
        {
            await _backgroundTaskRunner.CancelAllAsync().ConfigureAwait(false);
        }
    }

    [RelayCommand]
    private async Task ToggleLanguageAsync()
    {
        var next = _localizationService.CurrentLanguage == AppLanguage.Vietnamese
            ? AppLanguage.English
            : AppLanguage.Vietnamese;
        await _localizationService.SetLanguageAsync(next).ConfigureAwait(false);
    }

    private void OnToastRequested(object? sender, ToastNotificationItem item)
    {
        if (!string.IsNullOrWhiteSpace(item.DeduplicationKey))
        {
            var existing = ActiveToasts.FirstOrDefault(t => string.Equals(t.DeduplicationKey, item.DeduplicationKey, StringComparison.Ordinal));
            if (existing is not null)
            {
                ActiveToasts.Remove(existing);
            }
        }

        var toastVm = new ToastItemViewModel(item, DismissToastById);
        ActiveToasts.Add(toastVm);

        // Cap visible toasts to 4 so the stack never overflows the viewport
        while (ActiveToasts.Count > 4)
        {
            ActiveToasts.RemoveAt(0);
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(item.DurationMs).ConfigureAwait(false);
            _dispatcherService.TryEnqueue(() => DismissToastById(item.Id));
        });
    }

    private void OnDismissAllToastsRequested(object? sender, EventArgs e)
    {
        ActiveToasts.Clear();
    }

    private void DismissToastById(Guid id)
    {
        var existing = ActiveToasts.FirstOrDefault(t => t.Id == id);
        if (existing is not null)
        {
            ActiveToasts.Remove(existing);
        }
    }

    [RelayCommand]
    private async Task OpenCommandPaletteAsync()
    {
        if (_dialogService is null) return;

        bool isVi = _localizationService.CurrentLanguage == AppLanguage.Vietnamese;
        var items = new List<CommandPaletteItem>();

        var catTool = _localizationService.GetString(LocalizationKeys.Shell_CommandPalette_Category_Tool);
        var catSystem = _localizationService.GetString(LocalizationKeys.Shell_CommandPalette_Category_System);
        var catAppearance = _localizationService.GetString(LocalizationKeys.Shell_CommandPalette_Category_Appearance);

        foreach (var module in _toolRegistry.Modules.Where(m => m.IsEnabled))
        {
            var navItem = new NavigationItemViewModel(module, _localizationService);
            var targetViewType = module.ViewType;
            var targetTitle = navItem.Title;
            items.Add(new CommandPaletteItem(
                module.Id,
                navItem.Title,
                navItem.Description,
                catTool,
                module.IconGlyph,
                () => { _ = NavigateToModuleFromPaletteAsync(targetViewType, targetTitle); }));
        }

        items.Add(new CommandPaletteItem(
            "action.settings",
            _localizationService.GetString(LocalizationKeys.Nav_Settings),
            isVi ? "Mở cài đặt giao diện, ngôn ngữ và cập nhật" : "Open appearance, language & update settings",
            catSystem,
            "\uE713",
            () => { _ = NavigateSettingsAsync(); }));

        items.Add(new CommandPaletteItem(
            "action.theme.light",
            isVi ? "Giao diện: Sáng (Light)" : "Theme: Light",
            isVi ? "Chuyển sang chế độ nền sáng" : "Switch application theme to Light",
            catAppearance,
            "\uE706",
            () => _ = _settingsService.SetThemeAsync("Light")));

        items.Add(new CommandPaletteItem(
            "action.theme.dark",
            isVi ? "Giao diện: Tối (Dark)" : "Theme: Dark",
            isVi ? "Chuyển sang chế độ nền tối" : "Switch application theme to Dark",
            catAppearance,
            "\uE708",
            () => _ = _settingsService.SetThemeAsync("Dark")));

        items.Add(new CommandPaletteItem(
            "action.theme.default",
            isVi ? "Giao diện: Mặc định hệ thống" : "Theme: System Default",
            isVi ? "Tự động theo cài đặt Windows" : "Follow Windows system theme",
            catAppearance,
            "\uE770",
            () => _ = _settingsService.SetThemeAsync("Default")));

        items.Add(new CommandPaletteItem(
            "action.lang.toggle",
            isVi ? "Ngôn ngữ: Chuyển sang English" : "Language: Switch to Tiếng Việt",
            isVi ? "Đổi ngôn ngữ hiển thị toàn ứng dụng" : "Switch application display language",
            catAppearance,
            "\uE774",
            () => _ = _localizationService.SetLanguageAsync(isVi ? AppLanguage.English : AppLanguage.Vietnamese)));

        var palette = new CommandPaletteDialog(
            items,
            _localizationService.GetString(LocalizationKeys.Shell_CommandPalette_Placeholder));

        await _dialogService.ShowCustomModalAsync(
            _localizationService.GetString(LocalizationKeys.Shell_CommandPalette_Tooltip),
            palette);
    }

    private void OnLanguageChanged(object? sender, OmniForge.Core.Models.AppLanguage e)
    {
        _dispatcherService.TryEnqueue(() =>
        {
            AppTitle = _localizationService.GetString(LocalizationKeys.Nav_AppTitle);
            SearchPlaceholder = _localizationService.GetString(LocalizationKeys.Common_SearchPlaceholder);
            RefreshStatusBarText();
            RefreshNavigationItems();

            if (SelectedItem is NavigationItemViewModel currentNav)
            {
                currentNav.RefreshLocalizedText();
                CurrentSectionTitle = currentNav.Title;
            }
            else if (CurrentSectionTitle == "Settings" || CurrentSectionTitle == "Cài đặt")
            {
                CurrentSectionTitle = _localizationService.GetString(LocalizationKeys.Nav_Settings);
            }
        });
    }

    private void OnModulesChanged(object? sender, EventArgs e)
    {
        _dispatcherService.TryEnqueue(RefreshNavigationItems);
    }

    partial void OnSearchQueryChanged(string value)
    {
        FilterNavigationItems(value);
    }

    [RelayCommand]
    private void DismissShellError()
    {
        ShellErrorMessage = null;
    }

    public bool HasUnsavedChangesOnActivePage => _activeDirtyStateAware?.HasUnsavedChanges == true;

    public void SetActiveDirtyStateAware(IDirtyStateAware? active)
    {
        _activeDirtyStateAware = active;
    }

    public async Task<bool> ConfirmLeaveCurrentPageAsync()
    {
        if (_activeDirtyStateAware is not { HasUnsavedChanges: true })
        {
            return true;
        }

        if (_dialogService is null)
        {
            return true;
        }

        bool discard = await _dialogService.ShowConfirmAsync(
            _localizationService.GetString(LocalizationKeys.Common_UnsavedChanges_Title),
            _localizationService.GetString(LocalizationKeys.Common_UnsavedChanges_Message),
            _localizationService.GetString(LocalizationKeys.Common_DiscardChanges),
            _localizationService.GetString(LocalizationKeys.Common_Stay),
            DialogSeverity.Warning);

        if (discard)
        {
            _activeDirtyStateAware.DiscardUnsavedChanges();
            return true;
        }

        // Restore NavigationView selection to active module if user chose to stay
        if (!string.IsNullOrEmpty(_activeModuleId))
        {
            var currentMatch = NavigationItems.FirstOrDefault(i =>
                i.Id.Equals(_activeModuleId, StringComparison.OrdinalIgnoreCase));
            if (currentMatch is not null)
            {
                SelectedItem = currentMatch;
            }
        }

        return false;
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        if (!await ConfirmLeaveCurrentPageAsync()) return;
        try
        {
            _navigationService.GoBack();
        }
        catch (Exception ex)
        {
            ShellErrorMessage = $"Navigation back failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task NavigateItemAsync(object? item)
    {
        if (item is NavigationItemViewModel navItem)
        {
            if (navItem.ViewType == _navigationService.CurrentPageType) return;
            if (!await ConfirmLeaveCurrentPageAsync()) return;
            TryNavigateToType(navItem.ViewType, navItem.Title);
        }
    }

    [RelayCommand]
    private async Task NavigateSettingsAsync()
    {
        if (_navigationService.CurrentPageType?.Name.Contains("Settings", StringComparison.OrdinalIgnoreCase) == true) return;
        if (!await ConfirmLeaveCurrentPageAsync()) return;
        try
        {
            ShellErrorMessage = null;
            _navigationService.NavigateTo("Settings");
        }
        catch (Exception ex)
        {
            ShellErrorMessage = $"Failed to open Settings: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task AutoSuggestQuerySubmittedAsync(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return;

        var match = _toolRegistry.Modules.FirstOrDefault(m =>
            m.DisplayName.Equals(query, StringComparison.OrdinalIgnoreCase) ||
            m.Title.Equals(query, StringComparison.OrdinalIgnoreCase) ||
            m.Id.Equals(query, StringComparison.OrdinalIgnoreCase));

        if (match is not null)
        {
            if (match.ViewType == _navigationService.CurrentPageType) return;
            if (!await ConfirmLeaveCurrentPageAsync()) return;
            TryNavigateToType(match.ViewType, match.DisplayName);
        }
    }

    public void RefreshNavigationItems()
    {
        FilterNavigationItems(SearchQuery);
    }

    private void FilterNavigationItems(string filter)
    {
        NavigationItems.Clear();
        GroupedMenuItems.Clear();
        SearchSuggestions.Clear();

        var activeModules = _toolRegistry.Modules.Where(m => m.IsEnabled);

        foreach (var module in activeModules)
        {
            var navItem = new NavigationItemViewModel(module, _localizationService);
            SearchSuggestions.Add(navItem.Title);

            if (string.IsNullOrWhiteSpace(filter) ||
                navItem.Title.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                module.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                navItem.Description.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                module.Description.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                module.Category.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                NavigationItems.Add(navItem);
            }
        }

        // Build grouped sidebar items by functional category
        var dashboardItems = NavigationItems.Where(i => i.Category == OmniForge.Core.Models.ToolCategory.Dashboard).ToList();
        var fileItems = NavigationItems.Where(i => i.Category == OmniForge.Core.Models.ToolCategory.FileSystem).ToList();
        var devItems = NavigationItems.Where(i =>
            i.Category == OmniForge.Core.Models.ToolCategory.Developer ||
            i.Category == OmniForge.Core.Models.ToolCategory.TextAndData ||
            i.Category == OmniForge.Core.Models.ToolCategory.Security).ToList();
        var extraItems = NavigationItems.Where(i =>
            i.Category != OmniForge.Core.Models.ToolCategory.Dashboard &&
            i.Category != OmniForge.Core.Models.ToolCategory.FileSystem &&
            i.Category != OmniForge.Core.Models.ToolCategory.Developer &&
            i.Category != OmniForge.Core.Models.ToolCategory.TextAndData &&
            i.Category != OmniForge.Core.Models.ToolCategory.Security).ToList();

        foreach (var item in dashboardItems) GroupedMenuItems.Add(item);

        if (fileItems.Count > 0)
        {
            GroupedMenuItems.Add(new NavigationHeaderViewModel(
                _localizationService.CurrentLanguage == OmniForge.Core.Models.AppLanguage.Vietnamese
                    ? "Tệp & Lưu trữ"
                    : "Files & Storage"));
            foreach (var item in fileItems) GroupedMenuItems.Add(item);
        }

        if (devItems.Count > 0)
        {
            GroupedMenuItems.Add(new NavigationHeaderViewModel(
                _localizationService.CurrentLanguage == OmniForge.Core.Models.AppLanguage.Vietnamese
                    ? "Lập trình & Bảo mật"
                    : "Developer & Security"));
            foreach (var item in devItems) GroupedMenuItems.Add(item);
        }

        if (extraItems.Count > 0)
        {
            GroupedMenuItems.Add(new NavigationHeaderViewModel(
                _localizationService.CurrentLanguage == OmniForge.Core.Models.AppLanguage.Vietnamese
                    ? "Tiện ích mở rộng"
                    : "Extras"));
            foreach (var item in extraItems) GroupedMenuItems.Add(item);
        }

        // Restore selection if current active module is still in filtered list
        if (!string.IsNullOrEmpty(_activeModuleId))
        {
            var currentMatch = NavigationItems.FirstOrDefault(i =>
                i.Id.Equals(_activeModuleId, StringComparison.OrdinalIgnoreCase));
            if (currentMatch is not null)
            {
                SelectedItem = currentMatch;
            }
        }
    }

    /// <summary>
    /// Restores the last opened module or defaults to the first available module on startup.
    /// Must be invoked after the host navigation Frame has been initialized.
    /// </summary>
    public async Task RestoreInitialSelectionAsync()
    {
        if (_hasRestoredInitialSelection) return;
        _hasRestoredInitialSelection = true;

        try
        {
            var lastModuleId = await _settingsService.GetLastOpenedModuleAsync();
            NavigationItemViewModel? targetItem = null;

            if (!string.IsNullOrEmpty(lastModuleId))
            {
                targetItem = NavigationItems.FirstOrDefault(i =>
                    i.Id.Equals(lastModuleId, StringComparison.OrdinalIgnoreCase));
            }

            targetItem ??= NavigationItems.FirstOrDefault();

            if (targetItem is not null)
            {
                _dispatcherService.TryEnqueue(() =>
                {
                    SelectedItem = targetItem;
                    TryNavigateToType(targetItem.ViewType, targetItem.Title);
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to restore last module selection.");
            _dispatcherService.TryEnqueue(() =>
            {
                ShellErrorMessage = $"Failed to restore last module selection: {ex.Message}";
            });
        }
    }

    private async Task NavigateToModuleFromPaletteAsync(Type viewType, string moduleTitle)
    {
        if (viewType == _navigationService.CurrentPageType) return;
        if (!await ConfirmLeaveCurrentPageAsync()) return;
        TryNavigateToType(viewType, moduleTitle);
    }

    private void TryNavigateToType(Type viewType, string moduleTitle)
    {
        try
        {
            ShellErrorMessage = null;
            _navigationService.NavigateTo(viewType);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Module '{ModuleTitle}' ({ViewType}) failed to activate.", moduleTitle, viewType.FullName);
            ShellErrorMessage = $"Module '{moduleTitle}' failed to activate: {ex.Message}";
        }
    }

    private void OnNavigated(object? sender, Type pageType)
    {
        CanGoBack = _navigationService.CanGoBack;

        var matchingItem = NavigationItems.FirstOrDefault(i => i.ViewType == pageType);
        if (matchingItem is not null)
        {
            _activeModuleId = matchingItem.Id;
            SelectedItem = matchingItem;
            CurrentSectionTitle = matchingItem.Title;
            _ = _settingsService.SetLastOpenedModuleAsync(matchingItem.Id);
        }
        else if (pageType.Name.Contains("Settings", StringComparison.OrdinalIgnoreCase))
        {
            _activeModuleId = "Settings";
            CurrentSectionTitle = _localizationService.GetString(LocalizationKeys.Nav_Settings);
            _ = _settingsService.SetLastOpenedModuleAsync("Settings");
        }
    }
}
