using NoeinCleaner.Core.Safety;
using NoeinCleaner.Core.Scanning;

namespace NoeinCleaner.Tests;

public sealed class ReadOnlyScannerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTime Old = Now.UtcDateTime.AddDays(-10);
    private static readonly DateTime Fresh = Now.UtcDateTime.AddMinutes(-5);
    private static readonly CleaningCategory Temp = new("temp", "Temp", "test", CleaningRisk.Low);
    private static readonly CleaningCategory Cache = new("cache", "Cache", "test", CleaningRisk.Moderate);

    private readonly TempTree _tree = new();
    private readonly ReadOnlyScanner _scanner;

    public ReadOnlyScannerTests()
    {
        var guard = new PathGuard(new StaticProtectedPathProvider([]));
        _scanner = new ReadOnlyScanner(guard, new FixedTimeProvider(Now));
    }

    public void Dispose() => _tree.Dispose();

    private ScanResult Scan(params ScanTarget[] targets) =>
        _scanner.Scan(targets, new ScanOptions(), progress: null, CancellationToken.None);

    [Fact]
    public void Reports_old_files_with_sizes_grouped_by_category()
    {
        var temp = _tree.Dir("temp");
        var cache = _tree.Dir("cache");
        _tree.File(@"temp\a.tmp", 100, Old);
        _tree.File(@"temp\nested\deeper\b.tmp", 200, Old);
        _tree.File(@"cache\c.bin", 50, Old);

        var result = Scan(new ScanTarget("t", Temp, temp), new ScanTarget("c", Cache, cache));

        Assert.Equal(3, result.TotalFiles);
        Assert.Equal(350, result.TotalBytes);
        Assert.Equal(300, result.Categories.Single(c => c.Category.Id == "temp").TotalBytes);
        Assert.Equal(50, result.Categories.Single(c => c.Category.Id == "cache").TotalBytes);
        Assert.Empty(result.Issues);
        Assert.False(result.WasCancelled);
    }

    [Fact]
    public void Excludes_recently_modified_files()
    {
        var temp = _tree.Dir("temp");
        _tree.File(@"temp\old.tmp", 10, Old);
        var fresh = _tree.File(@"temp\fresh.tmp", 10, Fresh);

        var result = Scan(new ScanTarget("t", Temp, temp));

        Assert.Single(result.Items);
        var exclusion = Assert.Single(result.Exclusions);
        Assert.Equal(fresh, exclusion.Path);
        Assert.Equal(ExclusionReason.RecentlyModified, exclusion.Reason);
    }

    [Fact]
    public void Does_not_follow_junctions_inside_a_root()
    {
        var temp = _tree.Dir("temp");
        var outside = _tree.Dir("outside");
        _tree.File(@"outside\precious.docx", 1000, Old);
        _tree.File(@"temp\a.tmp", 1, Old);
        var link = Path.Combine(temp, "link-to-outside");
        Assert.True(TempTree.TryCreateJunction(link, outside));

        var result = Scan(new ScanTarget("t", Temp, temp));

        Assert.Single(result.Items);
        Assert.DoesNotContain(result.Items, i => i.FullPath.Contains("precious", StringComparison.Ordinal));
        Assert.Contains(result.Exclusions, e => e.Path == link && e.Reason == ExclusionReason.ReparsePoint);
    }

    [Fact]
    public void Does_not_report_file_symlinks_when_they_can_be_created()
    {
        var temp = _tree.Dir("temp");
        var outsideFile = _tree.File(@"outside\precious.docx", 1000, Old);
        var link = Path.Combine(temp, "link.docx");
        if (!TempTree.TryCreateFileSymlink(link, outsideFile))
        {
            return; // Needs Developer Mode or elevation; junction coverage above still applies.
        }

        var result = Scan(new ScanTarget("t", Temp, temp));

        Assert.Empty(result.Items);
        Assert.Contains(result.Exclusions, e => e.Path == link && e.Reason == ExclusionReason.ReparsePoint);
    }

    [Fact]
    public void Rejected_roots_are_reported_and_not_scanned()
    {
        var protectedDir = _tree.Dir("protected");
        _tree.File(@"protected\x.tmp", 10, Old);
        var guard = new PathGuard(new StaticProtectedPathProvider([protectedDir]));
        var scanner = new ReadOnlyScanner(guard, new FixedTimeProvider(Now));

        var result = scanner.Scan(
            [new ScanTarget("p", Temp, protectedDir), new ScanTarget("missing", Temp, Path.Combine(_tree.Root, "nope"))],
            new ScanOptions(), null, CancellationToken.None);

        Assert.Empty(result.Items);
        Assert.Equal(2, result.Exclusions.Count(e => e.Reason == ExclusionReason.RootRejected));
    }

    [Fact]
    public void Overlapping_targets_count_each_file_once()
    {
        var temp = _tree.Dir("temp");
        var inner = _tree.Dir(@"temp\inner");
        _tree.File(@"temp\inner\a.tmp", 10, Old);

        var result = Scan(new ScanTarget("outer", Temp, temp), new ScanTarget("inner", Temp, inner));

        Assert.Single(result.Items);
        Assert.Equal(10, result.TotalBytes);
    }

    [Fact]
    public void Scanning_leaves_the_file_system_untouched()
    {
        var temp = _tree.Dir("temp");
        for (var i = 0; i < 20; i++)
        {
            _tree.File($@"temp\d{i % 3}\f{i}.tmp", i + 1, Old);
        }

        var before = Snapshot(temp);
        var result = Scan(new ScanTarget("t", Temp, temp));
        var after = Snapshot(temp);

        Assert.Equal(20, result.TotalFiles);
        Assert.Equal(before, after);
    }

    [Fact]
    public void Honours_cancellation()
    {
        var temp = _tree.Dir("temp");
        _tree.File(@"temp\a.tmp", 1, Old);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var result = _scanner.Scan([new ScanTarget("t", Temp, temp)], new ScanOptions(), null, cts.Token);

        Assert.True(result.WasCancelled);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void Respects_max_depth()
    {
        var temp = _tree.Dir("temp");
        _tree.File(@"temp\1\2\3\deep.tmp", 1, Old);
        _tree.File(@"temp\shallow.tmp", 1, Old);

        var result = _scanner.Scan([new ScanTarget("t", Temp, temp)], new ScanOptions { MaxDepth = 1 }, null, CancellationToken.None);

        Assert.Single(result.Items);
        Assert.Single(result.Issues);
    }

    [Fact]
    public async Task Async_scan_reports_progress_and_completes()
    {
        var temp = _tree.Dir("temp");
        _tree.File(@"temp\a.tmp", 5, Old);
        var reports = new List<ScanProgress>();
        var progress = new SynchronousProgress<ScanProgress>(reports.Add);

        var result = await _scanner.ScanAsync([new ScanTarget("t", Temp, temp)], new ScanOptions(), progress);

        Assert.Equal(5, result.TotalBytes);
        Assert.NotEmpty(reports);
    }

    private static List<string> Snapshot(string root) =>
        Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
            .Select(p => $"{p}|{(File.Exists(p) ? new FileInfo(p).Length : -1)}|{File.GetLastWriteTimeUtc(p):O}")
            .Order(StringComparer.Ordinal)
            .ToList();

    private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
    {
        public void Report(T value) => handler(value);
    }
}
