using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using NoeinCleaner.App.Mvvm;
using NoeinCleaner.App.Services;
using NoeinCleaner.Core.Formatting;

namespace NoeinCleaner.App.ViewModels;

public sealed record CategoryBar(string Name, string Size, int Files, double Fraction);

/// <summary>Shows only numbers from a real scan in this session; never placeholder figures.</summary>
public sealed class DashboardViewModel : ObservableObject
{
    private readonly ScanSession _session;

    public DashboardViewModel(ScanSession session)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _session.ResultChanged += (_, _) => Refresh();
        GoToCleaningCommand = new RelayCommand(() => NavigateToCleaning?.Invoke());
        Refresh();
    }

    public Action? NavigateToCleaning { get; set; }

    public ICommand GoToCleaningCommand { get; }

    public bool HasResult => _session.LastResult is not null;

    public string RecoverableSpace { get; private set; } = string.Empty;

    public string Summary { get; private set; } = string.Empty;

    public ObservableCollection<CategoryBar> Categories { get; } = [];

    private void Refresh()
    {
        Categories.Clear();
        var result = _session.LastResult;
        if (result is not null)
        {
            RecoverableSpace = ByteSize.Format(result.TotalBytes, CultureInfo.CurrentCulture);
            Summary = string.Create(CultureInfo.CurrentCulture,
                $"{result.TotalFiles:N0} files · scanned {result.CompletedUtc.ToLocalTime():t} · {result.Issues.Count} unreadable paths · {result.Exclusions.Count} excluded{(result.WasCancelled ? " · scan was cancelled" : string.Empty)}");
            var max = Math.Max(1, result.Categories.Select(c => c.TotalBytes).DefaultIfEmpty(0).Max());
            foreach (var c in result.Categories.OrderByDescending(c => c.TotalBytes))
            {
                Categories.Add(new CategoryBar(c.Category.DisplayName, ByteSize.Format(c.TotalBytes, CultureInfo.CurrentCulture), c.FileCount, (double)c.TotalBytes / max));
            }
        }

        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(RecoverableSpace));
        OnPropertyChanged(nameof(Summary));
    }
}
