using System.Globalization;
using System.Xml.Linq;
using OmniForge.Core.Common;
using OmniForge.Core.Contracts;
using OmniForge.Core.Models;

namespace OmniForge.Services.Localization;

/// <summary>
/// Production localization service implementing <see cref="ILocalizationService"/> backed by
/// <c>Strings/vi-VN/Resources.resw</c> (default) and <c>Strings/en-US/Resources.resw</c>,
/// with thread-safe hot-reload and persistent user preferences via <see cref="ISettingsService"/>.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    public const string LanguageSettingKey = "General.Language";

    private readonly ISettingsService _settingsService;
    private readonly Dictionary<string, string> _enStrings = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _viStrings = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _syncLock = new();

    public static readonly IReadOnlyList<LanguageItem> SupportedLanguagesList =
    [
        new(AppLanguage.Vietnamese, "vi-VN", "Tiếng Việt", "Vietnamese (Vietnam)"),
        new(AppLanguage.English, "en-US", "English", "English (United States)")
    ];

    public IReadOnlyList<LanguageItem> SupportedLanguages => SupportedLanguagesList;

    public AppLanguage CurrentLanguage { get; private set; } = AppLanguage.Vietnamese;

    public string CurrentCultureTag => CurrentLanguage == AppLanguage.Vietnamese ? "vi-VN" : "en-US";

    public event EventHandler<AppLanguage>? LanguageChanged;

    public LocalizationService(ISettingsService settingsService, string? stringsDirectory = null)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));

        var resolvedDir = ResolveStringsDirectory(stringsDirectory);
        LoadReswCatalog(Path.Combine(resolvedDir, "vi-VN", "Resources.resw"), _viStrings);
        LoadReswCatalog(Path.Combine(resolvedDir, "en-US", "Resources.resw"), _enStrings);

        // Default to vi-VN per Phase 0/3 specification until persisted user preference overrides it
        CurrentLanguage = AppLanguage.Vietnamese;
        ApplyCulture(CurrentLanguage);

        _ = InitializeFromSettingsAsync();
    }

    private static string ResolveStringsDirectory(string? explicitDirectory)
    {
        if (!string.IsNullOrWhiteSpace(explicitDirectory) && Directory.Exists(explicitDirectory))
        {
            return explicitDirectory;
        }

        var baseStrings = Path.Combine(AppContext.BaseDirectory, "Strings");
        if (Directory.Exists(baseStrings))
        {
            return baseStrings;
        }

        // Fallback for test runners: walk up to solution root and locate src/OmniForge.App/Strings
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "OmniForge.App", "Strings");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        return baseStrings;
    }

    private static void LoadReswCatalog(string reswPath, Dictionary<string, string> target)
    {
        if (!File.Exists(reswPath))
        {
            return;
        }

        var doc = XDocument.Load(reswPath);
        if (doc.Root is null)
        {
            return;
        }

        foreach (var data in doc.Root.Elements("data"))
        {
            var name = data.Attribute("name")?.Value;
            var value = data.Element("value")?.Value;
            if (!string.IsNullOrWhiteSpace(name) && value is not null)
            {
                target[name] = value;
            }
        }
    }

    private async Task InitializeFromSettingsAsync()
    {
        try
        {
            var saved = await _settingsService.GetSettingAsync<string?>(LanguageSettingKey, null).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(saved) && Enum.TryParse<AppLanguage>(saved, out var parsedLanguage))
            {
                if (parsedLanguage != CurrentLanguage)
                {
                    ApplyCulture(parsedLanguage);
                    LanguageChanged?.Invoke(this, parsedLanguage);
                }
            }
        }
        catch
        {
            // Keep default culture if storage read fails
        }
    }

    public string GetString(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;

        lock (_syncLock)
        {
            var targetMap = CurrentLanguage == AppLanguage.Vietnamese ? _viStrings : _enStrings;

            if (targetMap.TryGetValue(key, out var localized) && !string.IsNullOrWhiteSpace(localized))
            {
                return localized;
            }

            // Fallback to Vietnamese default, then English, then key
            if (_viStrings.TryGetValue(key, out var viFallback) && !string.IsNullOrWhiteSpace(viFallback))
            {
                return viFallback;
            }

            if (_enStrings.TryGetValue(key, out var enFallback) && !string.IsNullOrWhiteSpace(enFallback))
            {
                return enFallback;
            }

            return $"[{key}]";
        }
    }

    public string GetFormattedString(string key, params object[] args)
    {
        var raw = GetString(key);
        if (args is null || args.Length == 0) return raw;

        try
        {
            var culture = GetCurrentCultureInfo();
            return string.Format(culture, raw, args);
        }
        catch (FormatException)
        {
            return raw;
        }
    }

    public string FormatDate(DateTimeOffset value, string format = "g") =>
        value.ToLocalTime().ToString(format, GetCurrentCultureInfo());

    public static string FormatByteSize(long bytes) =>
        ByteSizeFormatter.FormatBytes(bytes);

    public async Task SetLanguageAsync(AppLanguage language, CancellationToken cancellationToken = default)
    {
        if (CurrentLanguage == language)
        {
            return;
        }

        ApplyCulture(language);
        await _settingsService.SetSettingAsync(LanguageSettingKey, language.ToString(), cancellationToken).ConfigureAwait(false);
        LanguageChanged?.Invoke(this, language);
    }

    private CultureInfo GetCurrentCultureInfo() =>
        CurrentLanguage == AppLanguage.Vietnamese
            ? CultureInfo.GetCultureInfo("vi-VN")
            : CultureInfo.GetCultureInfo("en-US");

    private void ApplyCulture(AppLanguage language)
    {
        CurrentLanguage = language;
        var culture = GetCurrentCultureInfo();
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
