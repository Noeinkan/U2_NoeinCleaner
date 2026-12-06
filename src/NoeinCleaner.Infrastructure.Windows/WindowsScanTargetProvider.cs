using NoeinCleaner.Core.Scanning;

namespace NoeinCleaner.Infrastructure.Windows;

/// <summary>
/// The allowlist of directories the cleaning scanner may look at on Windows.
/// Adding a directory here is a reviewed change: see SECURITY.md, "Allowlist changes".
/// </summary>
public sealed class WindowsScanTargetProvider : IScanTargetProvider
{
    public static readonly CleaningCategory UserTemp = new(
        "user-temp", "User temporary files",
        "Files applications leave in your personal Temp folder (%TEMP%).", CleaningRisk.Low);

    public static readonly CleaningCategory WindowsTemp = new(
        "windows-temp", "Windows temporary files",
        "System-wide Temp folder (C:\\Windows\\Temp). Most of it is readable only as administrator.", CleaningRisk.Low);

    public static readonly CleaningCategory CrashDumps = new(
        "crash-dumps", "Crash dumps and error reports",
        "Memory dumps and archived Windows Error Reporting files for your account.", CleaningRisk.Low);

    public static readonly CleaningCategory ShaderCache = new(
        "shader-cache", "DirectX shader cache",
        "Compiled graphics shaders. Rebuilt automatically; games may load slower the first time.", CleaningRisk.Moderate);

    public IReadOnlyList<ScanTarget> GetTargets()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

        var targets = new List<ScanTarget>
        {
            new("user-temp", UserTemp, Path.GetTempPath()),
        };

        if (!string.IsNullOrEmpty(windows))
        {
            targets.Add(new("windows-temp", WindowsTemp, Path.Combine(windows, "Temp"), RequiresElevation: true));
        }

        if (!string.IsNullOrEmpty(localAppData))
        {
            targets.Add(new("crash-dumps", CrashDumps, Path.Combine(localAppData, "CrashDumps")));
            targets.Add(new("wer-archive", CrashDumps, Path.Combine(localAppData, "Microsoft", "Windows", "WER", "ReportArchive")));
            targets.Add(new("wer-queue", CrashDumps, Path.Combine(localAppData, "Microsoft", "Windows", "WER", "ReportQueue")));
            targets.Add(new("d3d-cache", ShaderCache, Path.Combine(localAppData, "D3DSCache")));
        }

        return targets;
    }
}
