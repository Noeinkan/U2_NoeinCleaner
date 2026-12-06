namespace NoeinCleaner.Core.Scanning;

/// <summary>How much care a category needs before anything in it is removed.</summary>
public enum CleaningRisk
{
    /// <summary>Content the OS or the owning app regenerates on demand.</summary>
    Low,

    /// <summary>Regenerated, but removal has a visible cost (e.g. a slower first launch).</summary>
    Moderate,
}

/// <summary>A user-facing grouping of scan targets (e.g. "Windows temporary files").</summary>
public sealed record CleaningCategory(string Id, string DisplayName, string Description, CleaningRisk Risk);

/// <summary>
/// One allowlisted directory. Only directories described by a <see cref="ScanTarget"/> are ever
/// enumerated; there is no free-form scanning of arbitrary folders in the cleaning engine.
/// </summary>
public sealed record ScanTarget(string Id, CleaningCategory Category, string RootPath, bool RequiresElevation = false);

/// <summary>A file found by the scanner that is a candidate for review.</summary>
public sealed record ScanItem(string FullPath, string TargetId, string CategoryId, long SizeBytes, DateTimeOffset LastWriteUtc);

/// <summary>Why a path was deliberately left out of the result.</summary>
public enum ExclusionReason
{
    ReparsePoint,
    RecentlyModified,
    OutsideRoot,
    RootRejected,
}

public sealed record ScanExclusion(string Path, string TargetId, ExclusionReason Reason, string Detail);

/// <summary>A path that could not be read (permissions, IO errors, missing roots).</summary>
public sealed record ScanIssue(string Path, string TargetId, string Message);

public sealed record CategorySummary(CleaningCategory Category, int FileCount, long TotalBytes);

public sealed record ScanOptions
{
    /// <summary>Files modified more recently than this are excluded (they are likely in use).</summary>
    public TimeSpan MinimumFileAge { get; init; } = TimeSpan.FromHours(24);

    /// <summary>Upper bound on directory depth, as a guard against pathological trees.</summary>
    public int MaxDepth { get; init; } = 64;
}

public sealed record ScanProgress(string CurrentTargetId, int FilesFound, long BytesFound);

public sealed record ScanResult(
    IReadOnlyList<ScanItem> Items,
    IReadOnlyList<ScanExclusion> Exclusions,
    IReadOnlyList<ScanIssue> Issues,
    IReadOnlyList<CategorySummary> Categories,
    DateTimeOffset StartedUtc,
    DateTimeOffset CompletedUtc,
    bool WasCancelled)
{
    public long TotalBytes => Categories.Sum(c => c.TotalBytes);

    public int TotalFiles => Categories.Sum(c => c.FileCount);
}
