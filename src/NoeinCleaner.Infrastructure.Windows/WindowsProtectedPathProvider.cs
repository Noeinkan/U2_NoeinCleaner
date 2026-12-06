using NoeinCleaner.Core.Safety;

namespace NoeinCleaner.Infrastructure.Windows;

/// <summary>
/// Directories that must never be a scan root or be contained by one. A target such as
/// C:\Windows\Temp is still allowed because it sits <em>inside</em> C:\Windows rather than
/// containing it; anything that would sweep up one of these folders is refused.
/// </summary>
public sealed class WindowsProtectedPathProvider : IProtectedPathProvider
{
    private static readonly Environment.SpecialFolder[] Folders =
    [
        Environment.SpecialFolder.Windows,
        Environment.SpecialFolder.System,
        Environment.SpecialFolder.SystemX86,
        Environment.SpecialFolder.ProgramFiles,
        Environment.SpecialFolder.ProgramFilesX86,
        Environment.SpecialFolder.CommonApplicationData,
        Environment.SpecialFolder.UserProfile,
        Environment.SpecialFolder.ApplicationData,
        Environment.SpecialFolder.LocalApplicationData,
        Environment.SpecialFolder.Desktop,
        Environment.SpecialFolder.MyDocuments,
        Environment.SpecialFolder.MyPictures,
        Environment.SpecialFolder.MyMusic,
        Environment.SpecialFolder.MyVideos,
        Environment.SpecialFolder.Favorites,
        Environment.SpecialFolder.StartMenu,
        Environment.SpecialFolder.Startup,
        Environment.SpecialFolder.Fonts,
    ];

    public IEnumerable<string> GetProtectedPaths()
    {
        foreach (var folder in Folders)
        {
            var path = Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
            if (!string.IsNullOrEmpty(path))
            {
                yield return path;
            }
        }

        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(userProfile))
        {
            yield return Path.Combine(userProfile, "Downloads");
            yield return Path.Combine(userProfile, "OneDrive");
            var usersRoot = Path.GetDirectoryName(userProfile);
            if (!string.IsNullOrEmpty(usersRoot))
            {
                yield return usersRoot;
            }
        }

        var systemDrive = Environment.GetEnvironmentVariable("SystemDrive");
        if (!string.IsNullOrEmpty(systemDrive))
        {
            yield return systemDrive + @"\Recovery";
            yield return systemDrive + @"\System Volume Information";
            yield return systemDrive + @"\$Recycle.Bin";
            yield return systemDrive + @"\Boot";
        }
    }
}
