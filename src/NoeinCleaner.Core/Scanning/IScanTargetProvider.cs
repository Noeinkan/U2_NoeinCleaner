namespace NoeinCleaner.Core.Scanning;

/// <summary>Supplies the allowlisted directories the cleaning scanner may enumerate.</summary>
public interface IScanTargetProvider
{
    IReadOnlyList<ScanTarget> GetTargets();
}
