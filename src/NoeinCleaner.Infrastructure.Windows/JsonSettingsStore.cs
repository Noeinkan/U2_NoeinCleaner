using System.Text.Json;
using NoeinCleaner.Core.Configuration;

namespace NoeinCleaner.Infrastructure.Windows;

/// <summary>
/// Stores <see cref="AppSettings"/> as JSON under %LOCALAPPDATA%\NoeinCleaner.
/// A missing or corrupt file yields defaults; a corrupt file is kept aside as settings.json.bak.
/// </summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _filePath;

    public JsonSettingsStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NoeinCleaner", "settings.json");
    }

    public string FilePath => _filePath;

    public AppSettings Load()
    {
        if (!File.Exists(_filePath))
        {
            return new AppSettings();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
            return Sanitize(settings);
        }
        catch (JsonException)
        {
            File.Copy(_filePath, _filePath + ".bak", overwrite: true);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        // Written in place: the app only ever writes its own settings file (no move/replace APIs).
        File.WriteAllText(_filePath, JsonSerializer.Serialize(Sanitize(settings), Options));
    }

    private static AppSettings Sanitize(AppSettings settings) => settings with
    {
        MinimumFileAgeHours = Math.Clamp(settings.MinimumFileAgeHours, 1, 24 * 365),
        DisabledTargetIds = settings.DisabledTargetIds ?? [],
    };
}
