using NoeinCleaner.Core.Scanning;

namespace NoeinCleaner.App.Services;

/// <summary>
/// Holds the latest scan result for the session so the dashboard can show real numbers.
/// Nothing is persisted: when the app closes, the result is gone.
/// </summary>
public sealed class ScanSession
{
    public ScanResult? LastResult { get; private set; }

    public event EventHandler? ResultChanged;

    public void Publish(ScanResult result)
    {
        LastResult = result;
        ResultChanged?.Invoke(this, EventArgs.Empty);
    }
}
