using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.App.Modules.Dashboard;

/// <summary>
/// Presentation wrapper for modular tools displayed on the Dashboard quick launch grid.
/// Exposes strongly-typed compiled commands and localized titles/descriptions.
/// </summary>
public sealed class DashboardToolItemViewModel
{
    private readonly ILocalizationService? _loc;
    public IToolModule Module { get; }

    public string DisplayName =>
        _loc?.GetString($"{Module.Id}.Title") is { Length: > 0 } loc && !loc.StartsWith('[') ? loc : Module.DisplayName;

    public string Description =>
        _loc?.GetString($"{Module.Id}.Desc") is { Length: > 0 } loc && !loc.StartsWith('[') ? loc : Module.Description;

    public string Category => Module.Category;
    public string IconGlyph => Module.IconGlyph;
    public string LaunchText => _loc?.GetString(LocalizationKeys.Dashboard_Launch) ?? "Launch";
    public IRelayCommand LaunchCommand { get; }

    public DashboardToolItemViewModel(IToolModule module, Action<IToolModule> onLaunch, ILocalizationService? loc = null)
    {
        Module = module ?? throw new ArgumentNullException(nameof(module));
        _loc = loc;
        LaunchCommand = new RelayCommand(() => onLaunch(module));
    }
}

public partial class DashboardViewModel : ToolViewModelBase
{
    private readonly IToolRegistryService _toolRegistry;
    private readonly INavigationService? _navigationService;
    private readonly ILocalizationService _localizationService;
    private readonly IDispatcherService _dispatcherService;
    private readonly IWorkspaceHandoffService? _handoffService;

    [ObservableProperty]
    public partial string PageTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PageSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SystemStatusTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SystemStatusSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string WelcomeMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RegisteredToolsLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HighlightsTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HighlightsSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Highlight1 { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Highlight2 { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Highlight3 { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AvailableUtilitiesTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AvailableUtilitiesSubtitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int RegisteredModuleCount { get; set; }

    [ObservableProperty]
    public partial string FilterQuery { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FilterPlaceholder { get; set; } = "Filter tools by name or category...";

    [ObservableProperty]
    public partial string SelectedCategory { get; set; } = "All";

    [ObservableProperty]
    public partial bool IsTourOpen { get; set; }

    public ObservableCollection<DashboardToolItemViewModel> AvailableTools { get; } = [];

    public IReadOnlyList<IToolModule> Modules => _toolRegistry.Modules;

    public DashboardViewModel(
        IToolRegistryService toolRegistry,
        ILocalizationService localizationService,
        IDispatcherService dispatcherService,
        INavigationService? navigationService = null,
        IWorkspaceHandoffService? handoffService = null)
    {
        _toolRegistry = toolRegistry ?? throw new ArgumentNullException(nameof(toolRegistry));
        _localizationService = localizationService ?? throw new ArgumentNullException(nameof(localizationService));
        _dispatcherService = dispatcherService ?? throw new ArgumentNullException(nameof(dispatcherService));
        _navigationService = navigationService;
        _handoffService = handoffService;

        UpdateLocalizedStrings();
        RegisteredModuleCount = _toolRegistry.Modules.Count;
        PopulateAvailableTools();

        _toolRegistry.ModulesChanged += (_, _) => _dispatcherService.TryEnqueue(() =>
        {
            RegisteredModuleCount = _toolRegistry.Modules.Count;
            OnPropertyChanged(nameof(Modules));
            PopulateAvailableTools();
        });

        _localizationService.LanguageChanged += (_, _) => _dispatcherService.TryEnqueue(() =>
        {
            UpdateLocalizedStrings();
            PopulateAvailableTools();
        });
    }

    private void UpdateLocalizedStrings()
    {
        PageTitle = _localizationService.GetString(LocalizationKeys.Dashboard_Title);
        PageSubtitle = _localizationService.GetString(LocalizationKeys.Dashboard_Subtitle);
        SystemStatusTitle = _localizationService.GetString(LocalizationKeys.Dashboard_Status_Title);
        SystemStatusSubtitle = _localizationService.GetString(LocalizationKeys.Dashboard_Status_Subtitle);
        WelcomeMessage = _localizationService.GetString(LocalizationKeys.Dashboard_Welcome);
        RegisteredToolsLabel = _localizationService.GetString(LocalizationKeys.Dashboard_RegisteredTools);
        HighlightsTitle = _localizationService.GetString(LocalizationKeys.Dashboard_Highlights_Title);
        HighlightsSubtitle = _localizationService.GetString(LocalizationKeys.Dashboard_Highlights_Subtitle);
        Highlight1 = _localizationService.GetString(LocalizationKeys.Dashboard_Highlight1);
        Highlight2 = _localizationService.GetString(LocalizationKeys.Dashboard_Highlight2);
        Highlight3 = _localizationService.GetString(LocalizationKeys.Dashboard_Highlight3);
        AvailableUtilitiesTitle = _localizationService.GetString(LocalizationKeys.Dashboard_Available_Title);
        AvailableUtilitiesSubtitle = _localizationService.GetString(LocalizationKeys.Dashboard_Available_Subtitle);
        FilterPlaceholder = _localizationService.GetString(LocalizationKeys.Common_SearchPlaceholder);
    }

    partial void OnFilterQueryChanged(string value)
    {
        PopulateAvailableTools();
    }

    partial void OnSelectedCategoryChanged(string value)
    {
        PopulateAvailableTools();
    }

    [RelayCommand]
    private void FilterByCategory(string? category)
    {
        SelectedCategory = category ?? "All";
    }

    [RelayCommand]
    private void StartTour()
    {
        IsTourOpen = true;
    }

    private void PopulateAvailableTools()
    {
        AvailableTools.Clear();
        var query = FilterQuery?.Trim() ?? string.Empty;
        var categoryFilter = SelectedCategory?.Trim() ?? "All";

        foreach (var module in _toolRegistry.Modules.Where(m => m.IsEnabled && !m.Id.EndsWith("dashboard", StringComparison.OrdinalIgnoreCase)))
        {
            var itemVm = new DashboardToolItemViewModel(module, LaunchModule, _localizationService);

            bool matchesCategory = string.Equals(categoryFilter, "All", StringComparison.OrdinalIgnoreCase) ||
                                   string.Equals(itemVm.Category, categoryFilter, StringComparison.OrdinalIgnoreCase) ||
                                   (categoryFilter == "Files" && itemVm.Category == ToolCategory.FileSystem) ||
                                   (categoryFilter == "Dev" && (itemVm.Category == ToolCategory.Developer || itemVm.Category == ToolCategory.TextAndData || itemVm.Category == ToolCategory.Security)) ||
                                   (categoryFilter == "Extras" && itemVm.Category == ToolCategory.Extras);

            if (!matchesCategory) continue;

            if (string.IsNullOrEmpty(query) ||
                itemVm.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                itemVm.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                itemVm.Category.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                AvailableTools.Add(itemVm);
            }
        }
    }

    [RelayCommand]
    private void RefreshStatistics()
    {
        RegisteredModuleCount = _toolRegistry.Modules.Count;
        OnPropertyChanged(nameof(Modules));
        PopulateAvailableTools();
        StatusMessage = $"Refreshed ({RegisteredModuleCount} active modules).";
    }

    [RelayCommand]
    private void LaunchModule(IToolModule? module)
    {
        if (module is not null && _navigationService is not null)
        {
            _navigationService.NavigateTo(module.ViewType);
        }
    }

    [RelayCommand]
    private void LaunchById(string? idFragment)
    {
        if (string.IsNullOrWhiteSpace(idFragment)) return;
        var module = _toolRegistry.Modules.FirstOrDefault(m =>
            m.IsEnabled && m.Id.Contains(idFragment, StringComparison.OrdinalIgnoreCase));
        LaunchModule(module);
    }

    public void HandleDroppedPaths(IReadOnlyList<string> paths)
    {
        if (paths is null || paths.Count == 0) return;

        // If a single directory is dropped -> open FileTools (Disk Analyzer / Explorer)
        if (paths.Count == 1 && Directory.Exists(paths[0]))
        {
            _handoffService?.SetPendingFolder(paths[0]);
            LaunchById("filetools");
            return;
        }

        // If a single file is dropped -> open Checksum Lab
        if (paths.Count == 1 && File.Exists(paths[0]))
        {
            _handoffService?.SetPendingFiles(paths);
            LaunchById("checksum");
            return;
        }

        // Multiple items -> open Batch Rename
        _handoffService?.SetPendingFiles(paths);
        LaunchById("batchrename");
    }
}
