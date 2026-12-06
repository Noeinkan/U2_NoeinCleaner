using System.Windows.Input;
using NoeinCleaner.App.Mvvm;
using NoeinCleaner.Core.Configuration;
using NoeinCleaner.Core.Safety;

namespace NoeinCleaner.App.ViewModels;

public sealed class SettingsViewModel : ObservableObject
{
    private readonly ISettingsStore _store;
    private int _minimumFileAgeHours;
    private string _savedMessage = string.Empty;

    public SettingsViewModel(ISettingsStore store, PathGuard guard, string settingsFilePath)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentNullException.ThrowIfNull(guard);
        _minimumFileAgeHours = _store.Load().MinimumFileAgeHours;
        ProtectedPaths = guard.ProtectedPaths;
        SettingsFilePath = settingsFilePath;
        SaveCommand = new RelayCommand(Save);
    }

    public int MinimumFileAgeHours
    {
        get => _minimumFileAgeHours;
        set => SetProperty(ref _minimumFileAgeHours, value);
    }

    public string SavedMessage
    {
        get => _savedMessage;
        private set => SetProperty(ref _savedMessage, value);
    }

    public IReadOnlyList<string> ProtectedPaths { get; }

    public string SettingsFilePath { get; }

    public ICommand SaveCommand { get; }

    private void Save()
    {
        _store.Save(_store.Load() with { MinimumFileAgeHours = MinimumFileAgeHours });
        MinimumFileAgeHours = _store.Load().MinimumFileAgeHours;
        SavedMessage = "Saved.";
    }
}
