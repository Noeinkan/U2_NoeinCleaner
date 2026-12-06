using NoeinCleaner.Core.Safety;

namespace NoeinCleaner.Tests;

/// <summary>
/// Guards the guards. These tests fail if anyone (a person or a coding agent) weakens the
/// safety rails: turns on destructive operations, silences the banned-API analyzer, or
/// removes entries from BannedSymbols.txt. Changing any of them must be a reviewed decision.
/// </summary>
public sealed class SafetyRailsTests
{
    /// <summary>Files allowed to suppress RS0030, with the reason. Nothing under src/ may.</summary>
    private static readonly Dictionary<string, string> AllowedSuppressions = new(StringComparer.OrdinalIgnoreCase)
    {
        [Path.Combine("tests", "NoeinCleaner.Tests", "TestSupport.cs")] =
            "Deletes only its own marked fixture under %TEMP%\\NoeinCleanerTests; creates junctions with mklink /J.",
    };

    private static readonly string[] RequiredBans =
    [
        "M:System.IO.File.Delete(System.String)",
        "M:System.IO.Directory.Delete(System.String,System.Boolean)",
        "M:System.IO.FileSystemInfo.Delete",
        "M:System.IO.File.Move(System.String,System.String,System.Boolean)",
        "M:System.IO.Directory.Move(System.String,System.String)",
        "T:Microsoft.VisualBasic.FileIO.FileSystem",
        "M:System.Diagnostics.Process.Start(System.Diagnostics.ProcessStartInfo)",
        "T:System.Net.Http.HttpClient",
        "T:Microsoft.Win32.Registry",
    ];

    private static readonly string RepoRoot = FindRepoRoot();

    [Fact]
    public void Destructive_operations_are_switched_off()
    {
        Assert.False(SafetyPolicy.DestructiveOperationsEnabled,
            "Destructive operations were enabled. This requires the M2 safety review; update this test only in that reviewed change.");
    }

    [Fact]
    public void Banned_api_analyzer_is_wired_into_every_project()
    {
        var props = File.ReadAllText(Path.Combine(RepoRoot, "Directory.Build.props"));
        Assert.Contains("Microsoft.CodeAnalysis.BannedApiAnalyzers", props, StringComparison.Ordinal);
        Assert.Contains("BannedSymbols.txt", props, StringComparison.Ordinal);
        Assert.Contains("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>", props, StringComparison.Ordinal);
    }

    [Fact]
    public void Banned_symbols_list_still_covers_the_dangerous_apis()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoRoot, "BannedSymbols.txt"))
            .Select(l => l.Split(';')[0].Trim())
            .ToHashSet(StringComparer.Ordinal);
        foreach (var ban in RequiredBans)
        {
            Assert.Contains(ban, lines);
        }
    }

    [Fact]
    public void Only_reviewed_files_suppress_the_banned_api_rule()
    {
        var offenders = SourceFiles()
            .Where(f => File.ReadAllText(f).Contains("RS0030", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(RepoRoot, f))
            .Where(rel => !AllowedSuppressions.ContainsKey(rel))
            .ToList();

        Assert.True(offenders.Count == 0, "RS0030 suppressed in unreviewed files: " + string.Join(", ", offenders));
    }

    [Fact]
    public void Banned_api_rule_is_not_downgraded_in_project_or_editorconfig_files()
    {
        var configFiles = Directory.EnumerateFiles(RepoRoot, "*.*", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(f))
            .Where(f => f.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".props", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".targets", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".editorconfig", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".globalconfig", StringComparison.OrdinalIgnoreCase))
            .Where(f => File.ReadAllText(f).Contains("RS0030", StringComparison.Ordinal))
            .Select(f => Path.GetRelativePath(RepoRoot, f))
            .ToList();

        Assert.True(configFiles.Count == 0, "RS0030 referenced in build configuration: " + string.Join(", ", configFiles));
    }

    [Fact]
    public void Test_cleanup_refuses_folders_it_did_not_create()
    {
        Assert.False(TempTree.IsOwnedFixture(Path.GetTempPath()));
        Assert.False(TempTree.IsOwnedFixture(Path.GetPathRoot(Path.GetTempPath())!));
        Assert.False(TempTree.IsOwnedFixture(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
        Assert.False(TempTree.IsOwnedFixture(TempTree.FixtureBase));

        // A folder in the right place but without the marker is still refused.
        // Fixed name, left on disk on purpose: the test never deletes what the guard refused.
        var unmarked = Path.Combine(TempTree.FixtureBase, "unmarked-probe");
        Directory.CreateDirectory(unmarked);
        Assert.False(TempTree.IsOwnedFixture(unmarked));
    }

    [Fact]
    public void Test_cleanup_accepts_its_own_fixture()
    {
        using var tree = new TempTree();
        Assert.True(TempTree.IsOwnedFixture(tree.Root));
    }

    private static IEnumerable<string> SourceFiles() =>
        Directory.EnumerateFiles(RepoRoot, "*.*", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(f))
            .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Where(f => !f.EndsWith("SafetyRailsTests.cs", StringComparison.OrdinalIgnoreCase));

    private static bool IsBuildOutput(string path)
    {
        var sep = Path.DirectorySeparatorChar;
        return path.Contains($"{sep}bin{sep}", StringComparison.OrdinalIgnoreCase)
            || path.Contains($"{sep}obj{sep}", StringComparison.OrdinalIgnoreCase)
            || path.Contains($"{sep}.git{sep}", StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "NoeinCleaner.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
