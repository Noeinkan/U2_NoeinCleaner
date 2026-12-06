namespace NoeinCleaner.Core.Safety;

/// <summary>
/// Supplies directories that must never be used as a scan root, nor contained by one.
/// The Windows implementation lives in NoeinCleaner.Infrastructure.Windows.
/// </summary>
public interface IProtectedPathProvider
{
    IEnumerable<string> GetProtectedPaths();
}

/// <summary>A fixed list, used by tests and as a building block.</summary>
public sealed class StaticProtectedPathProvider(IEnumerable<string> paths) : IProtectedPathProvider
{
    private readonly string[] _paths = paths.ToArray();

    public IEnumerable<string> GetProtectedPaths() => _paths;
}
