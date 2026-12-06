namespace NoeinCleaner.Core.Safety;

/// <summary>Outcome of a <see cref="PathGuard"/> check.</summary>
public sealed record PathValidationResult(bool IsValid, string NormalizedPath, string Reason)
{
    public static PathValidationResult Accept(string normalizedPath) => new(true, normalizedPath, string.Empty);

    public static PathValidationResult Reject(string reason) => new(false, string.Empty, reason);
}
