using OmniForge.Core.Models;

namespace OmniForge.App.Modules.LogsDiagnostics;

public sealed class LogsDiagnosticsModule : ToolModuleBase
{
    public override string Id => "omniforge.logsdiagnostics";
    public override string DisplayName => "Logs & Diagnostics";
    public override string Description => "Inspect structured JSONL logs, correlation IDs, and diagnostic folders.";
    public override string IconGlyph => "\uE7BA";
    public override string Category => ToolCategory.Security;
    public override Type ViewType => typeof(LogsDiagnosticsPage);
    public override Type ViewModelType => typeof(LogsDiagnosticsViewModel);
}
