using System.Diagnostics;

namespace NoeinCleaner.Tests;

/// <summary>A disposable directory tree under %TEMP%, removed after each test.</summary>
internal sealed class TempTree : IDisposable
{
    public TempTree()
    {
        Root = Path.Combine(FixtureBase, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        System.IO.File.WriteAllText(Path.Combine(Root, MarkerName), "Disposable test fixture created by NoeinCleaner.Tests.");
    }

    public string Root { get; }

    public string Dir(string relative)
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(path);
        return path;
    }

    public string File(string relative, int sizeBytes, DateTime lastWriteUtc)
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllBytes(path, new byte[sizeBytes]);
        System.IO.File.SetLastWriteTimeUtc(path, lastWriteUtc);
        return path;
    }

    /// <summary>Creates an NTFS junction (no admin rights needed). Returns false if unsupported.</summary>
    public static bool TryCreateJunction(string link, string target)
    {
        if (!IsInside(link, FixtureBase) || !IsInside(target, FixtureBase))
        {
            throw new InvalidOperationException("Junctions may only be created inside the test fixture area.");
        }

#pragma warning disable RS0030 // Reviewed: only runs mklink /J, which creates a link and deletes nothing.
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
#pragma warning restore RS0030
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit();
        return process.ExitCode == 0 && Directory.Exists(link);
    }

    /// <summary>Symbolic links need Developer Mode or elevation; returns false when unavailable.</summary>
    public static bool TryCreateFileSymlink(string link, string target)
    {
        try
        {
            System.IO.File.CreateSymbolicLink(link, target);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// SAFETY RAIL 3 (test cleanup). The only code in the repository that deletes anything.
    /// It refuses to act unless every condition holds:
    ///   1. the root is strictly inside %TEMP%\NoeinCleanerTests;
    ///   2. the root holds the marker file this class wrote when it created it;
    ///   3. every item removed is strictly inside the root (revalidated one by one);
    ///   4. links are removed as links and never entered, so a junction to C:\ cannot be followed.
    /// If a check fails the fixture is left on disk; a leftover temp folder is harmless, a wrong delete is not.
    /// </summary>
    public void Dispose()
    {
        if (!IsOwnedFixture(Root))
        {
            return;
        }

        try
        {
            DeleteContents(Root);
#pragma warning disable RS0030 // Reviewed: guarded by IsOwnedFixture and IsInside above.
            Directory.Delete(Root, recursive: false);
#pragma warning restore RS0030
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort; the folder lives in %TEMP%.
        }
    }

    internal static string FixtureBase => Path.Combine(Path.GetTempPath(), "NoeinCleanerTests");

    internal const string MarkerName = ".noein-test-fixture";

    internal static bool IsOwnedFixture(string root)
    {
        var full = Path.GetFullPath(root);
        return IsInside(full, FixtureBase)
            && Path.GetDirectoryName(full) is { } parent
            && string.Equals(Path.TrimEndingDirectorySeparator(parent), Path.TrimEndingDirectorySeparator(FixtureBase), StringComparison.OrdinalIgnoreCase)
            && !System.IO.File.GetAttributes(full).HasFlag(FileAttributes.ReparsePoint)
            && System.IO.File.Exists(Path.Combine(full, MarkerName));
    }

    private static bool IsInside(string path, string ancestor)
    {
        var prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ancestor)) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

#pragma warning disable RS0030 // Reviewed: every call below is revalidated against Root first.
    private void DeleteContents(string directory)
    {
        foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }))
        {
            if (!IsInside(entry.FullName, Root))
            {
                throw new InvalidOperationException($"Refusing to delete '{entry.FullName}': outside the test fixture.");
            }

            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                entry.Delete(); // Removes the link itself, never its target.
            }
            else if (entry is DirectoryInfo dir)
            {
                DeleteContents(dir.FullName);
                dir.Delete(recursive: false);
            }
            else
            {
                entry.Attributes = FileAttributes.Normal;
                entry.Delete();
            }
        }
    }
#pragma warning restore RS0030
}

internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
