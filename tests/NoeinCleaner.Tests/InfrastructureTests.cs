using System.Globalization;
using NoeinCleaner.Core.Configuration;
using NoeinCleaner.Core.Formatting;
using NoeinCleaner.Core.Safety;
using NoeinCleaner.Infrastructure.Windows;

namespace NoeinCleaner.Tests;

public sealed class InfrastructureTests : IDisposable
{
    private readonly TempTree _tree = new();

    public void Dispose() => _tree.Dispose();

    [Fact]
    public void Every_allowlisted_target_passes_or_is_rejected_only_because_it_is_missing()
    {
        var guard = new PathGuard(new WindowsProtectedPathProvider());
        foreach (var target in new WindowsScanTargetProvider().GetTargets())
        {
            var result = guard.ValidateScanRoot(target.RootPath);
            if (!result.IsValid)
            {
                Assert.Contains("does not exist", result.Reason, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Target_ids_are_unique()
    {
        var ids = new WindowsScanTargetProvider().GetTargets().Select(t => t.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Theory]
    [InlineData(Environment.SpecialFolder.Windows)]
    [InlineData(Environment.SpecialFolder.ProgramFiles)]
    [InlineData(Environment.SpecialFolder.UserProfile)]
    [InlineData(Environment.SpecialFolder.MyDocuments)]
    [InlineData(Environment.SpecialFolder.LocalApplicationData)]
    public void Windows_critical_folders_are_refused_as_scan_roots(Environment.SpecialFolder folder)
    {
        var guard = new PathGuard(new WindowsProtectedPathProvider());
        Assert.False(guard.ValidateScanRoot(Environment.GetFolderPath(folder)).IsValid);
    }

    [Fact]
    public void Users_root_is_refused()
    {
        var guard = new PathGuard(new WindowsProtectedPathProvider());
        var usersRoot = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        Assert.False(guard.ValidateScanRoot(usersRoot).IsValid);
    }

    [Fact]
    public void Settings_round_trip()
    {
        var store = new JsonSettingsStore(Path.Combine(_tree.Root, "cfg", "settings.json"));
        store.Save(new AppSettings { MinimumFileAgeHours = 48, DisabledTargetIds = ["d3d-cache"] });

        var loaded = store.Load();

        Assert.Equal(48, loaded.MinimumFileAgeHours);
        Assert.Equal(["d3d-cache"], loaded.DisabledTargetIds);
    }

    [Fact]
    public void Missing_settings_file_gives_defaults()
    {
        var store = new JsonSettingsStore(Path.Combine(_tree.Root, "none.json"));
        Assert.Equal(new AppSettings().MinimumFileAgeHours, store.Load().MinimumFileAgeHours);
    }

    [Fact]
    public void Corrupt_settings_file_gives_defaults_and_keeps_a_backup()
    {
        var path = Path.Combine(_tree.Root, "settings.json");
        File.WriteAllText(path, "{ not json");
        var store = new JsonSettingsStore(path);

        Assert.Equal(24, store.Load().MinimumFileAgeHours);
        Assert.True(File.Exists(path + ".bak"));
    }

    [Fact]
    public void Out_of_range_age_is_clamped()
    {
        var path = Path.Combine(_tree.Root, "settings.json");
        File.WriteAllText(path, """{ "MinimumFileAgeHours": -5 }""");
        Assert.Equal(1, new JsonSettingsStore(path).Load().MinimumFileAgeHours);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1.0 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(5L * 1024 * 1024 * 1024, "5.0 GB")]
    public void Byte_sizes_are_formatted(long bytes, string expected)
    {
        Assert.Equal(expected, ByteSize.Format(bytes, CultureInfo.InvariantCulture));
    }
}
