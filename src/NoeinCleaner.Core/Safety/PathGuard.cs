namespace NoeinCleaner.Core.Safety;

/// <summary>
/// Central path-safety policy. Every path the application scans (and, in a later
/// milestone, deletes) must pass through this class. It is deliberately conservative:
/// when in doubt, a path is rejected.
/// </summary>
public sealed class PathGuard
{
    private static readonly StringComparison Cmp = StringComparison.OrdinalIgnoreCase;
    private readonly IReadOnlyList<string> _protectedPaths;

    public PathGuard(IProtectedPathProvider protectedPathProvider)
    {
        ArgumentNullException.ThrowIfNull(protectedPathProvider);
        _protectedPaths = protectedPathProvider.GetProtectedPaths()
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => TryNormalize(p, out var n) ? n : null)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>Protected paths after normalisation (for diagnostics and documentation).</summary>
    public IReadOnlyList<string> ProtectedPaths => _protectedPaths;

    /// <summary>
    /// Validates a directory that is about to be used as the root of a scan.
    /// A valid root is a fully qualified local path, is not a drive root, is not a protected
    /// directory or an ancestor of one, and neither it nor any ancestor is a reparse point
    /// (junction or symbolic link).
    /// </summary>
    public PathValidationResult ValidateScanRoot(string? root)
    {
        if (!TryNormalizeStrict(root, out var normalized, out var syntaxError))
        {
            return PathValidationResult.Reject(syntaxError);
        }

        if (IsDriveRoot(normalized))
        {
            return PathValidationResult.Reject("Drive roots can never be scan targets.");
        }

        foreach (var protectedPath in _protectedPaths)
        {
            if (string.Equals(normalized, protectedPath, Cmp))
            {
                return PathValidationResult.Reject($"'{normalized}' is a protected directory.");
            }

            if (IsStrictDescendant(protectedPath, normalized))
            {
                return PathValidationResult.Reject(
                    $"'{normalized}' contains the protected directory '{protectedPath}'.");
            }
        }

        if (!Directory.Exists(normalized))
        {
            return PathValidationResult.Reject($"'{normalized}' does not exist.");
        }

        var reparse = FindReparsePointOnPath(normalized);
        if (reparse is not null)
        {
            return PathValidationResult.Reject(
                $"'{reparse}' is a junction or symbolic link; scan roots must not pass through links.");
        }

        return PathValidationResult.Accept(normalized);
    }

    /// <summary>
    /// Validates that <paramref name="candidate"/> lies strictly inside <paramref name="validatedRoot"/>
    /// after normalisation (so <c>..</c> segments cannot escape the root) and is not itself a
    /// protected path. This is the revalidation step that any future destructive operation must
    /// call immediately before acting.
    /// </summary>
    public PathValidationResult ValidateItemWithinRoot(string? candidate, string validatedRoot)
    {
        if (!TryNormalizeStrict(candidate, out var normalized, out var syntaxError))
        {
            return PathValidationResult.Reject(syntaxError);
        }

        if (!TryNormalize(validatedRoot, out var root))
        {
            return PathValidationResult.Reject("The scan root is not a valid path.");
        }

        if (!IsStrictDescendant(normalized, root))
        {
            return PathValidationResult.Reject($"'{normalized}' is outside the scan root '{root}'.");
        }

        foreach (var protectedPath in _protectedPaths)
        {
            if (string.Equals(normalized, protectedPath, Cmp) || IsStrictDescendant(protectedPath, normalized))
            {
                return PathValidationResult.Reject($"'{normalized}' is or contains a protected path.");
            }
        }

        return PathValidationResult.Accept(normalized);
    }

    /// <summary>True when <paramref name="path"/> is strictly below <paramref name="ancestor"/>.</summary>
    public static bool IsStrictDescendant(string path, string ancestor)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(ancestor);
        var prefix = Path.EndsInDirectorySeparator(ancestor) ? ancestor : ancestor + Path.DirectorySeparatorChar;
        return path.Length > prefix.Length && path.StartsWith(prefix, Cmp);
    }

    internal static bool TryNormalize(string? path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return false;
        }

        try
        {
            var full = Path.GetFullPath(path);
            normalized = IsDriveRoot(full) ? full : Path.TrimEndingDirectorySeparator(full);
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    private static bool TryNormalizeStrict(string? path, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(path))
        {
            error = "Path is empty.";
            return false;
        }

        if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
        {
            error = "UNC, network and device paths are not allowed.";
            return false;
        }

        if (!Path.IsPathFullyQualified(path))
        {
            error = "Relative paths are not allowed.";
            return false;
        }

        // A colon is only legal as the drive separator; anything else is an alternate data stream.
        if (path.IndexOf(':', 2) >= 0)
        {
            error = "Alternate data streams are not allowed.";
            return false;
        }

        if (!TryNormalize(path, out normalized))
        {
            error = "Path is malformed.";
            return false;
        }

        return true;
    }

    internal static bool IsDriveRoot(string path)
    {
        var root = Path.GetPathRoot(path);
        return root is not null &&
               string.Equals(Path.TrimEndingDirectorySeparator(path), Path.TrimEndingDirectorySeparator(root), Cmp);
    }

    /// <summary>Returns the first existing segment of the path that is a reparse point, or null.</summary>
    internal static string? FindReparsePointOnPath(string normalized)
    {
        var current = normalized;
        while (!string.IsNullOrEmpty(current) && !IsDriveRoot(current))
        {
            try
            {
                var attributes = File.GetAttributes(current);
                if (attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    return current;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Unreadable ancestor: treat as unsafe.
                return current;
            }

            current = Path.GetDirectoryName(current);
        }

        return null;
    }
}
