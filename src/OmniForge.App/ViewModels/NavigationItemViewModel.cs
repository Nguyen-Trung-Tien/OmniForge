using CommunityToolkit.Mvvm.ComponentModel;
using OmniForge.Core.Contracts;

namespace OmniForge.App.ViewModels;

/// <summary>
/// Observable item representing a tool or view entry in the NavigationView with dynamic localization support.
/// </summary>
public partial class NavigationItemViewModel : ObservableObject
{
    private readonly ILocalizationService? _localizationService;

    public IToolModule Module { get; }

    public string Id => Module.Id;

    public string Title => ResolveTitle(Module, _localizationService);

    public string Description => ResolveDescription(Module, _localizationService);

    public static string ResolveTitle(IToolModule module, ILocalizationService? localizationService)
    {
        if (localizationService is not null)
        {
            var loc = localizationService.GetString($"{module.Id}.Title");
            if (!string.IsNullOrEmpty(loc) && !loc.StartsWith('[')) return loc;
        }
        return module.Title;
    }

    public static string ResolveDescription(IToolModule module, ILocalizationService? localizationService)
    {
        if (localizationService is not null)
        {
            var loc = localizationService.GetString($"{module.Id}.Desc");
            if (!string.IsNullOrEmpty(loc) && !loc.StartsWith('[')) return loc;
        }
        return module.Description;
    }

    public string IconGlyph => Module.IconGlyph;
    public string Category => Module.Category;
    public Type ViewType => Module.ViewType;
    public Type ViewModelType => Module.ViewModelType;

    public NavigationItemViewModel(IToolModule module, ILocalizationService? localizationService = null)
    {
        Module = module ?? throw new ArgumentNullException(nameof(module));
        _localizationService = localizationService;
    }

    public void RefreshLocalizedText()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
    }
}

/// <summary>
/// Section header item for grouping NavigationView sidebar modules by category.
/// </summary>
public sealed partial class NavigationHeaderViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; }

    public NavigationHeaderViewModel(string title)
    {
        Title = title;
    }
}
