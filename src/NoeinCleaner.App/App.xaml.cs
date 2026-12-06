using System.Windows;
using NoeinCleaner.App.Services;
using NoeinCleaner.App.ViewModels;
using NoeinCleaner.Core.Safety;
using NoeinCleaner.Core.Scanning;
using NoeinCleaner.Infrastructure.Windows;

namespace NoeinCleaner.App;

/// <summary>Composition root: wires the layers together by hand (no DI container needed yet).</summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var settingsStore = new JsonSettingsStore();
        var guard = new PathGuard(new WindowsProtectedPathProvider());
        var scanner = new ReadOnlyScanner(guard);
        var session = new ScanSession();

        var shell = new ShellViewModel(
            new DashboardViewModel(session),
            new SmartCleaningViewModel(scanner, new WindowsScanTargetProvider(), session, settingsStore),
            new SettingsViewModel(settingsStore, guard, settingsStore.FilePath));

        var window = new MainWindow { DataContext = shell };
        MainWindow = window;
        window.Show();
    }
}
