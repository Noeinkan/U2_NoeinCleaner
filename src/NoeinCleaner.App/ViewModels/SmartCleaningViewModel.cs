using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using NoeinCleaner.App.Mvvm;
using NoeinCleaner.App.Services;
using NoeinCleaner.Core.Configuration;
using NoeinCleaner.Core.Formatting;
using NoeinCleaner.Core.Safety;
using NoeinCleaner.Core.Scanning;

namespace NoeinCleaner.App.ViewModels;

public sealed class TargetToggle(ScanTarget target, bool isEnabled, Action onChanged) : ObservableObject
{
    private bool _isEnabled = isEnabled;

    public ScanTarget Target { get; } = target;

    public string Name => Target.Category.DisplayName;

    public string Path => Target.RootPath;

    public string Note => Target.RequiresElevation ? "Mostly admin-only: unreadable files are listed under Issues." : Target.Category.Description;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value))
            {
                onChanged();
            }
        }
    }
}

public sealed record CategoryRow(string Name, string Description, string Risk, int Files, string Size);

public sealed record FileRow(string Path, string Size, long Bytes, string Modified, string Category);

public sealed record NoteRow(string Path, string Kind, string Detail);

public sealed class SmartCleaningViewModel : ObservableObject, IDisposable
{
    private const int MaxFileRows = 500;
    private readonly ReadOnlyScanner _scanner;
    private readonly ScanSession _session;
    private readonly ISettingsStore _settingsStore;
    private CancellationTokenSource? _cts;
    private bool _isScanning;
    private string _status = "Ready. Scanning only reads file information; nothing is changed.";

    public SmartCleaningViewModel(ReadOnlyScanner scanner, IScanTargetProvider targets, ScanSession session, ISettingsStore settingsStore)
    {
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        ArgumentNullException.ThrowIfNull(targets);

        var disabled = _settingsStore.Load().DisabledTargetIds.ToHashSet(StringComparer.Ordinal);
        Targets = new ObservableCollection<TargetToggle>(
            targets.GetTargets().Select(t => new TargetToggle(t, !disabled.Contains(t.Id), SaveTargetChoices)));

        ScanCommand = new AsyncRelayCommand(ScanAsync, () => !IsScanning && Targets.Any(t => t.IsEnabled));
        CancelCommand = new RelayCommand(() => _cts?.Cancel(), () => IsScanning);
        // Wired to the kill switch; there is no deletion code behind it yet in any case.
        ReviewAndCleanCommand = new RelayCommand(() => { }, () => SafetyPolicy.DestructiveOperationsEnabled);
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    public ObservableCollection<TargetToggle> Targets { get; }

    public ObservableCollection<CategoryRow> Categories { get; } = [];

    public ObservableCollection<FileRow> Files { get; } = [];

    public ObservableCollection<NoteRow> Notes { get; } = [];

    public ICommand ScanCommand { get; }

    public ICommand CancelCommand { get; }

    /// <summary>Deliberately disabled until milestone M2 safety review approves deletion.</summary>
    public ICommand ReviewAndCleanCommand { get; }

    public bool IsScanning
    {
        get => _isScanning;
        private set => SetProperty(ref _isScanning, value);
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    public string TotalSize { get; private set; } = "—";

    public string FilesHeader { get; private set; } = "Files";

    public string NotesHeader { get; private set; } = "Excluded and unreadable";

    private async Task ScanAsync()
    {
        IsScanning = true;
        _cts = new CancellationTokenSource();
        Status = "Scanning…";
        var settings = _settingsStore.Load();
        var options = new ScanOptions { MinimumFileAge = TimeSpan.FromHours(settings.MinimumFileAgeHours) };
        var progress = new Progress<ScanProgress>(p =>
            Status = string.Create(CultureInfo.CurrentCulture, $"Scanning {p.CurrentTargetId}… {p.FilesFound:N0} files, {ByteSize.Format(p.BytesFound, CultureInfo.CurrentCulture)}"));

        try
        {
            var result = await _scanner.ScanAsync(Targets.Where(t => t.IsEnabled).Select(t => t.Target), options, progress, _cts.Token);
            Show(result);
            _session.Publish(result);
            Status = result.WasCancelled
                ? "Scan cancelled. Partial results shown."
                : string.Create(CultureInfo.CurrentCulture,
                    $"Scan complete in {(result.CompletedUtc - result.StartedUtc).TotalSeconds:0.0} s. Files newer than {settings.MinimumFileAgeHours} h were left out.");
        }
        finally
        {
            IsScanning = false;
            _cts.Dispose();
            _cts = null;
        }
    }

    private void Show(ScanResult result)
    {
        Categories.Clear();
        foreach (var c in result.Categories.OrderByDescending(c => c.TotalBytes))
        {
            Categories.Add(new CategoryRow(c.Category.DisplayName, c.Category.Description, c.Category.Risk.ToString(), c.FileCount, ByteSize.Format(c.TotalBytes, CultureInfo.CurrentCulture)));
        }

        var names = result.Categories.ToDictionary(c => c.Category.Id, c => c.Category.DisplayName, StringComparer.Ordinal);
        Files.Clear();
        foreach (var item in result.Items.OrderByDescending(i => i.SizeBytes).Take(MaxFileRows))
        {
            Files.Add(new FileRow(item.FullPath, ByteSize.Format(item.SizeBytes, CultureInfo.CurrentCulture), item.SizeBytes,
                item.LastWriteUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), names.GetValueOrDefault(item.CategoryId, item.CategoryId)));
        }

        Notes.Clear();
        foreach (var issue in result.Issues)
        {
            Notes.Add(new NoteRow(issue.Path, "Unreadable", issue.Message));
        }

        foreach (var ex in result.Exclusions.Where(e => e.Reason != ExclusionReason.RecentlyModified))
        {
            Notes.Add(new NoteRow(ex.Path, ex.Reason.ToString(), ex.Detail));
        }

        var recent = result.Exclusions.Count(e => e.Reason == ExclusionReason.RecentlyModified);
        TotalSize = ByteSize.Format(result.TotalBytes, CultureInfo.CurrentCulture);
        FilesHeader = result.Items.Count > MaxFileRows
            ? string.Create(CultureInfo.CurrentCulture, $"Largest {MaxFileRows} of {result.Items.Count:N0} files")
            : string.Create(CultureInfo.CurrentCulture, $"Files ({result.Items.Count:N0})");
        NotesHeader = string.Create(CultureInfo.CurrentCulture, $"Excluded and unreadable ({Notes.Count:N0}, plus {recent:N0} recent files)");
        OnPropertyChanged(nameof(TotalSize));
        OnPropertyChanged(nameof(FilesHeader));
        OnPropertyChanged(nameof(NotesHeader));
    }

    private void SaveTargetChoices()
    {
        var settings = _settingsStore.Load();
        _settingsStore.Save(settings with
        {
            DisabledTargetIds = Targets.Where(t => !t.IsEnabled).Select(t => t.Target.Id).ToArray(),
        });
    }
}
