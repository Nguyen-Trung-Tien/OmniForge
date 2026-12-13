# 00 — Architecture & Layer Boundaries

Extends `.agents/AGENTS.md` and `.agents/rules/clean-code-rules.md`.

1. **3-Layer Unidirectional Clean Architecture:**
   - `OmniForge.Core` (`.NET 10 LTS`): Contracts (`IToolModule`, `INavigationService`, `ILocalSettingsService`, `ISecretStorePort`), domain models, `Result<T, AppError>`, `ErrorCodes`. Zero UI or SQLite/WinRT dependencies.
   - `OmniForge.Services` (`.NET 10 LTS`): Concrete implementations (`Microsoft.Data.Sqlite` WAL, `LocalSettingsService` with `schemaVersion`, `FileSystemService`, `LocalizationService`, `UpdateService`, DPAPI `SecretStoreService`). Must never reference `OmniForge.App`.
   - `OmniForge.App` (WinUI 3): Composition root, `MainWindow`, Views, ViewModels (`ToolViewModelBase`). Zero business logic in `*.xaml.cs`.
2. **Plugin-First Discovery:** All modules implement `IToolModule` and are auto-discovered via `AddDiscoveredToolModules`. Never hardcode module registrations.
3. **Architecture Enforcement:** `NetArchTest.Rules` in `OmniForge.Tests` and `.\forge arch` enforce dependency direction and ViewModel conventions.
