namespace NoeinCleaner.Core.Configuration;

/// <summary>User settings, persisted as local JSON. Nothing here is ever sent anywhere.</summary>
public sealed record AppSettings
{
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Files newer than this many hours are left out of cleaning scans.</summary>
    public int MinimumFileAgeHours { get; init; } = 24;

    /// <summary>Target ids the user has switched off. Empty means every allowlisted target is scanned.</summary>
    public IReadOnlyList<string> DisabledTargetIds { get; init; } = [];
}

public interface ISettingsStore
{
    AppSettings Load();

    void Save(AppSettings settings);
}
