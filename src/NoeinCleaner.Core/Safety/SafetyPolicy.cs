namespace NoeinCleaner.Core.Safety;

/// <summary>
/// SAFETY RAIL 2 (kill switch). Single place that says whether any destructive operation
/// (delete, move to quarantine, uninstall, registry change) may run. It is a compile-time
/// constant: flipping it is a code change that must go through review, and a test fails
/// while it is true unless that test is deliberately updated in the same reviewed change.
/// </summary>
public static class SafetyPolicy
{
    public const bool DestructiveOperationsEnabled = false;

    public const string DisabledReason =
        "Destructive operations are disabled in this build. They will be enabled only after path " +
        "revalidation, quarantine and safety tests are reviewed and approved (milestone M2).";
}
