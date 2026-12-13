using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OmniForge.Core.Contracts;
using OmniForge.Services.Lifecycle;
using OmniForge.Services.Localization;
using OmniForge.Services.Logging;
using OmniForge.Services.Security;
using OmniForge.Services.Settings;
using OmniForge.Services.Storage;
using OmniForge.Services.Storage.Repositories;
using OmniForge.Services.Updates;

namespace OmniForge.Services;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers OmniForge core infrastructure services (SingleInstance, Storage/SQLite WAL, Security, Async Runner, Settings, FileSystem, ToolRegistry, Localization, Updates, Logging) in the DI container.
    /// </summary>
    public static IServiceCollection AddOmniForgeServices(this IServiceCollection services)
    {
        services.AddSingleton<FileLoggerProvider>();
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
        });
        services.AddSingleton<ILoggerProvider>(sp => sp.GetRequiredService<FileLoggerProvider>());

        services.AddSingleton<ISingleInstanceService, SingleInstanceService>();
        services.AddSingleton<IBackgroundTaskRunner, BackgroundTaskRunner>();
        services.AddSingleton<ISecretStore, DpapiSecretStore>();
        services.AddSingleton<FileSystemGuard>();

        services.AddSingleton<SqliteConnectionFactory>();
        services.AddSingleton<SqliteMigrationRunner>();
        services.AddSingleton<DatabaseSeeder>();
        services.AddSingleton<IStorageLifecycleService, SqliteStorageLifecycleService>();
        services.AddSingleton<IUndoJournalRepository, SqliteUndoJournalRepository>();
        services.AddSingleton<IToolPresetRepository, SqliteToolPresetRepository>();
        services.AddSingleton<ITaskHistoryRepository, SqliteTaskHistoryRepository>();
        services.AddSingleton<IAuditLogRepository, SqliteAuditLogRepository>();

        services.AddSingleton<IToolRegistryService, ToolRegistryService>();
        services.AddSingleton<IFileSystemService, FileSystemService>();
        services.AddSingleton<IWorkspaceHandoffService, WorkspaceHandoffService>();
        services.AddSingleton<ILocalSettingsService, LocalSettingsService>();
        services.AddSingleton<SettingsService>();
        services.AddSingleton<ISettingsService>(sp => sp.GetRequiredService<SettingsService>());
        services.AddSingleton<IAppSettingsService>(sp => sp.GetRequiredService<SettingsService>());

        services.AddSingleton<LocalizationService>();
        services.AddSingleton<ILocalizationService>(sp => sp.GetRequiredService<LocalizationService>());

        services.AddSingleton<UpdateService>();
        services.AddSingleton<IUpdateService>(sp => sp.GetRequiredService<UpdateService>());

        return services;
    }
}
