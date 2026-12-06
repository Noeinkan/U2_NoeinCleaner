using NoeinCleaner.Core.Safety;

namespace NoeinCleaner.Core.Scanning;

/// <summary>
/// Enumerates allowlisted directories and reports what could be reclaimed.
/// This class only ever reads metadata: it opens no file handles for writing, never deletes,
/// moves or modifies anything, and never follows junctions or symbolic links.
/// </summary>
public sealed class ReadOnlyScanner
{
    private readonly PathGuard _guard;
    private readonly TimeProvider _time;

    public ReadOnlyScanner(PathGuard guard, TimeProvider? timeProvider = null)
    {
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        _time = timeProvider ?? TimeProvider.System;
    }

    public Task<ScanResult> ScanAsync(
        IEnumerable<ScanTarget> targets,
        ScanOptions? options = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(targets);
        var list = targets.ToList();
        return Task.Run(() => Scan(list, options ?? new ScanOptions(), progress, cancellationToken), CancellationToken.None);
    }

    public ScanResult Scan(
        IReadOnlyList<ScanTarget> targets,
        ScanOptions options,
        IProgress<ScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(options);

        var started = _time.GetUtcNow();
        var cutoff = started - options.MinimumFileAge;
        var items = new List<ScanItem>();
        var exclusions = new List<ScanExclusion>();
        var issues = new List<ScanIssue>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cancelled = false;
        long bytesFound = 0;

        foreach (var target in targets)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                cancelled = true;
                break;
            }

            var rootCheck = _guard.ValidateScanRoot(target.RootPath);
            if (!rootCheck.IsValid)
            {
                exclusions.Add(new ScanExclusion(target.RootPath, target.Id, ExclusionReason.RootRejected, rootCheck.Reason));
                continue;
            }

            var root = rootCheck.NormalizedPath;
            var pending = new Stack<(string Path, int Depth)>();
            pending.Push((root, 0));

            while (pending.Count > 0)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    cancelled = true;
                    break;
                }

                var (directory, depth) = pending.Pop();
                IEnumerable<FileSystemInfo> entries;
                try
                {
                    entries = new DirectoryInfo(directory).EnumerateFileSystemInfos("*", EnumerationOptionsForScan);
                }
                catch (Exception ex) when (IsAccessException(ex))
                {
                    issues.Add(new ScanIssue(directory, target.Id, ex.Message));
                    continue;
                }

                try
                {
                    foreach (var entry in entries)
                    {
                        var withinRoot = _guard.ValidateItemWithinRoot(entry.FullName, root);
                        if (!withinRoot.IsValid)
                        {
                            exclusions.Add(new ScanExclusion(entry.FullName, target.Id, ExclusionReason.OutsideRoot, withinRoot.Reason));
                            continue;
                        }

                        if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                        {
                            exclusions.Add(new ScanExclusion(entry.FullName, target.Id, ExclusionReason.ReparsePoint,
                                "Junctions and symbolic links are never followed or reported as reclaimable."));
                            continue;
                        }

                        if (entry is DirectoryInfo)
                        {
                            if (depth + 1 > options.MaxDepth)
                            {
                                issues.Add(new ScanIssue(entry.FullName, target.Id, $"Skipped: deeper than {options.MaxDepth} levels."));
                            }
                            else
                            {
                                pending.Push((entry.FullName, depth + 1));
                            }

                            continue;
                        }

                        if (entry is not FileInfo file)
                        {
                            continue;
                        }

                        var lastWrite = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero);
                        if (lastWrite > cutoff)
                        {
                            exclusions.Add(new ScanExclusion(file.FullName, target.Id, ExclusionReason.RecentlyModified,
                                $"Modified within the last {options.MinimumFileAge.TotalHours:0.#} hours."));
                            continue;
                        }

                        // Two targets may overlap (e.g. %TEMP% resolving inside another root): count once.
                        if (!seenPaths.Add(file.FullName))
                        {
                            continue;
                        }

                        items.Add(new ScanItem(file.FullName, target.Id, target.Category.Id, file.Length, lastWrite));
                        bytesFound += file.Length;
                        if (items.Count % 250 == 0)
                        {
                            progress?.Report(new ScanProgress(target.Id, items.Count, bytesFound));
                        }
                    }
                }
                catch (Exception ex) when (IsAccessException(ex))
                {
                    // Enumeration is lazy: errors can surface mid-iteration.
                    issues.Add(new ScanIssue(directory, target.Id, ex.Message));
                }
            }

            progress?.Report(new ScanProgress(target.Id, items.Count, bytesFound));
            if (cancelled)
            {
                break;
            }
        }

        var categories = targets
            .Select(t => t.Category)
            .DistinctBy(c => c.Id)
            .Select(c =>
            {
                var inCategory = items.Where(i => i.CategoryId == c.Id).ToList();
                return new CategorySummary(c, inCategory.Count, inCategory.Sum(i => i.SizeBytes));
            })
            .ToList();

        return new ScanResult(items, exclusions, issues, categories, started, _time.GetUtcNow(), cancelled);
    }

    private static readonly EnumerationOptions EnumerationOptionsForScan = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    private static bool IsAccessException(Exception ex) =>
        ex is UnauthorizedAccessException or IOException or System.Security.SecurityException;
}
