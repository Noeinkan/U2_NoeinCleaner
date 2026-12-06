using NoeinCleaner.Core.Safety;

namespace NoeinCleaner.Tests;

public sealed class PathGuardTests : IDisposable
{
    private readonly TempTree _tree = new();
    private readonly PathGuard _guard;
    private readonly string _protected;

    public PathGuardTests()
    {
        _protected = _tree.Dir(@"area\protected");
        _guard = new PathGuard(new StaticProtectedPathProvider([_protected]));
    }

    public void Dispose() => _tree.Dispose();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"relative\path")]
    [InlineData(@"\rooted\but\no\drive")]
    [InlineData(@"\\server\share\temp")]
    [InlineData(@"\\?\C:\Windows\Temp")]
    [InlineData(@"\\.\PhysicalDrive0")]
    public void Rejects_paths_that_are_not_plain_local_absolute_paths(string? path)
    {
        Assert.False(_guard.ValidateScanRoot(path).IsValid);
    }

    [Fact]
    public void Rejects_alternate_data_streams()
    {
        Assert.False(_guard.ValidateScanRoot(_tree.Root + ":stream").IsValid);
    }

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"C:")]
    [InlineData(@"D:\")]
    public void Rejects_drive_roots(string path)
    {
        Assert.False(_guard.ValidateScanRoot(path).IsValid);
    }

    [Fact]
    public void Rejects_a_protected_directory_itself()
    {
        var result = _guard.ValidateScanRoot(_protected);
        Assert.False(result.IsValid);
        Assert.Contains("protected", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_a_directory_that_contains_a_protected_directory()
    {
        Assert.False(_guard.ValidateScanRoot(Path.Combine(_tree.Root, "area")).IsValid);
    }

    [Fact]
    public void Rejects_protected_directory_reached_through_dot_dot_segments()
    {
        var sneaky = Path.Combine(_tree.Root, "area", "other", "..", "protected");
        Assert.False(_guard.ValidateScanRoot(sneaky).IsValid);
    }

    [Fact]
    public void Accepts_a_directory_inside_a_protected_directory()
    {
        // Mirrors C:\Windows\Temp living inside protected C:\Windows.
        var inner = _tree.Dir(@"area\protected\Temp");
        var result = _guard.ValidateScanRoot(inner);
        Assert.True(result.IsValid, result.Reason);
    }

    [Fact]
    public void Accepts_an_ordinary_existing_directory_and_normalises_it()
    {
        var dir = _tree.Dir("cache");
        var result = _guard.ValidateScanRoot(dir + Path.DirectorySeparatorChar);
        Assert.True(result.IsValid, result.Reason);
        Assert.Equal(dir, result.NormalizedPath);
    }

    [Fact]
    public void Rejects_missing_directory()
    {
        Assert.False(_guard.ValidateScanRoot(Path.Combine(_tree.Root, "missing")).IsValid);
    }

    [Fact]
    public void Rejects_a_root_that_is_a_junction()
    {
        var target = _tree.Dir("real");
        var link = Path.Combine(_tree.Root, "link");
        Assert.True(TempTree.TryCreateJunction(link, target), "Could not create an NTFS junction for the test.");

        var result = _guard.ValidateScanRoot(link);
        Assert.False(result.IsValid);
        Assert.Contains("junction", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_a_root_that_passes_through_a_junction()
    {
        var target = _tree.Dir("real");
        Directory.CreateDirectory(Path.Combine(target, "child"));
        var link = Path.Combine(_tree.Root, "link");
        Assert.True(TempTree.TryCreateJunction(link, target));

        Assert.False(_guard.ValidateScanRoot(Path.Combine(link, "child")).IsValid);
    }

    [Fact]
    public void Item_validation_rejects_dot_dot_escape_from_root()
    {
        var root = _tree.Dir("cache");
        var escaped = Path.Combine(root, "..", "elsewhere", "file.tmp");
        Assert.False(_guard.ValidateItemWithinRoot(escaped, root).IsValid);
    }

    [Fact]
    public void Item_validation_rejects_sibling_with_shared_prefix()
    {
        var root = _tree.Dir("cache");
        var sibling = Path.Combine(_tree.Root, "cache-other", "file.tmp");
        Assert.False(_guard.ValidateItemWithinRoot(sibling, root).IsValid);
    }

    [Fact]
    public void Item_validation_rejects_the_root_itself()
    {
        var root = _tree.Dir("cache");
        Assert.False(_guard.ValidateItemWithinRoot(root, root).IsValid);
    }

    [Fact]
    public void Item_validation_accepts_nested_file()
    {
        var root = _tree.Dir("cache");
        var result = _guard.ValidateItemWithinRoot(Path.Combine(root, "a", "b.tmp"), root);
        Assert.True(result.IsValid, result.Reason);
    }

    [Fact]
    public void Item_validation_is_case_insensitive_like_ntfs()
    {
        var root = _tree.Dir("cache");
        var result = _guard.ValidateItemWithinRoot(Path.Combine(root.ToUpperInvariant(), "x.tmp"), root);
        Assert.True(result.IsValid, result.Reason);
    }
}
