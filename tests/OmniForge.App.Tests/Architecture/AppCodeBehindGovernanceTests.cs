using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using NetArchTest.Rules;
using OmniForge.App.ViewModels;
using OmniForge.Core.Common;
using OmniForge.Core.Models;

namespace OmniForge.App.Tests.Architecture;

/// <summary>
/// Automated architecture and code-behind governance tests for the WinUI 3 presentation layer.
/// </summary>
public sealed class AppCodeBehindGovernanceTests
{
    [Fact]
    public void AllViewModels_ShouldInheritFromObservableObject_OrToolViewModelBase()
    {
        var appAssembly = typeof(SettingsViewModel).Assembly;

        var viewModelTypes = Types.InAssembly(appAssembly)
            .That()
            .HaveNameEndingWith("ViewModel", StringComparison.Ordinal)
            .And()
            .AreClasses()
            .GetTypes();

        Assert.NotEmpty(viewModelTypes);

        foreach (var vmType in viewModelTypes)
        {
            Assert.True(
                typeof(ObservableObject).IsAssignableFrom(vmType) || typeof(ToolViewModelBase).IsAssignableFrom(vmType),
                $"{vmType.FullName} must inherit from ObservableObject or ToolViewModelBase.");
        }
    }

    [Fact]
    public void CodeBehindFiles_ShouldNotContain_BlockingCallsOrSynchronousFileIo()
    {
        var repoRoot = FindRepoRoot();
        var appDir = Path.Combine(repoRoot, "src", "OmniForge.App");
        var codeBehindFiles = Directory.GetFiles(appDir, "*.xaml.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                     && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.NotEmpty(codeBehindFiles);

        var forbiddenPatterns = new[]
        {
            @"\.Result\b",
            @"\.Wait\(",
            @"GetAwaiter\(\)\.GetResult\(",
            @"Thread\.Sleep\(",
            @"File\.ReadAllText\(",
            @"File\.WriteAllText\(",
            @"File\.ReadAllBytes\(",
            @"File\.WriteAllBytes\(",
            @"Directory\.GetFiles\("
        };

        var violations = new List<string>();
        foreach (var file in codeBehindFiles)
        {
            var content = File.ReadAllText(file);
            foreach (var pattern in forbiddenPatterns)
            {
                if (Regex.IsMatch(content, pattern))
                {
                    violations.Add($"{Path.GetFileName(file)} matched forbidden pattern '{pattern}'");
                }
            }
        }

        Assert.True(violations.Count == 0, $"Code-behind violations found:{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");
    }

    [Fact]
    public void PresentationLayer_ShouldNotDirectlyDependOn_SqliteDriver()
    {
        var appAssembly = typeof(SettingsViewModel).Assembly;

        var result = Types.InAssembly(appAssembly)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.Data.Sqlite", "SQLitePCLRaw")
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"OmniForge.App must not depend directly on SQLite drivers: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "OmniForge.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate OmniForge.sln from test base directory.");
    }
}
