using System.Collections.ObjectModel;
using NoeinCleaner.App.Mvvm;

namespace NoeinCleaner.App.ViewModels;

public sealed record NavigationItem(string Title, string Glyph, object Page, bool IsAvailable);

public sealed class ShellViewModel : ObservableObject
{
    private NavigationItem _selected;

    public ShellViewModel(DashboardViewModel dashboard, SmartCleaningViewModel cleaning, SettingsViewModel settings)
    {
        ArgumentNullException.ThrowIfNull(dashboard);

        Items =
        [
            new("Dashboard", "", dashboard, true),
            new("Smart Cleaning", "", cleaning, true),
            new("Disk Analyzer", "", new PlannedModuleViewModel("Disk Analyzer",
                "Folder sizes and the largest files on a drive, read-only.", "M3 · Disk intelligence"), false),
            new("Duplicate Finder", "", new PlannedModuleViewModel("Duplicate Finder",
                "Finds duplicates by size, then verifies with a hash. You pick what to remove; nothing is deleted automatically.", "M3 · Disk intelligence"), false),
            new("Startup Manager", "", new PlannedModuleViewModel("Startup Manager",
                "Lists startup entries and lets you enable or disable them explicitly.", "M4 · System management"), false),
            new("Software Manager", "", new PlannedModuleViewModel("Software Manager",
                "Winget updates and uninstalls, each one confirmed. Network access only when you ask for it.", "M4 · System management"), false),
            new("Browser Cleaner", "", new PlannedModuleViewModel("Browser Cleaner",
                "Selective browser cache cleaning. Sessions and saved passwords are preserved by default.", "M4 · System management"), false),
            new("System Monitor", "", new PlannedModuleViewModel("System Monitor",
                "CPU, memory and disk usage while the window is open. No background service.", "Later"), false),
            new("Settings", "", settings, true),
        ];
        _selected = Items[0];
        var cleaningItem = Items[1];
        dashboard.NavigateToCleaning = () => Selected = cleaningItem;
    }

    public ObservableCollection<NavigationItem> Items { get; }

    public NavigationItem Selected
    {
        get => _selected;
        set => SetProperty(ref _selected, value);
    }
}

public sealed record PlannedModuleViewModel(string Title, string Description, string Milestone);
