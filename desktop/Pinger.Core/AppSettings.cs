using System.Text;
using System.Text.Json;

namespace Pinger.Core;

public sealed class AppSettings
{
    public string UiMode { get; set; } = "basic";
    public bool Pinned { get; set; }
    public bool MiniMode { get; set; }
    public bool NotifyEnabled { get; set; } = true;
    public bool ShowTimestamp { get; set; }
    public int PingCount { get; set; }
    public string DefaultPorts { get; set; } = "80,443,22,3389,8080";
    public List<string> RecentTargets { get; set; } = new();
    public bool HotkeyEnabled { get; set; } = true;
    public string LastTarget { get; set; } = string.Empty;
    public int? MiniX { get; set; }
    public int? MiniY { get; set; }
}

public sealed class SettingsStore
{
    public const int MaxRecentTargets = 8;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public string FilePath { get; }

    public SettingsStore(string? filePath = null)
    {
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            FilePath = filePath;
        }
        else
        {
            string appDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Pinger");
            FilePath = Path.Combine(appDir, "desktop-settings.json");
        }
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings();
            }

            string json = File.ReadAllText(FilePath, Utf8NoBom);
            AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (loaded is null)
            {
                return new AppSettings();
            }

            loaded.UiMode = string.Equals(loaded.UiMode, "advanced", StringComparison.OrdinalIgnoreCase)
                ? "advanced"
                : "basic";
            loaded.DefaultPorts = string.IsNullOrWhiteSpace(loaded.DefaultPorts)
                ? "80,443,22,3389,8080"
                : loaded.DefaultPorts.Trim();
            loaded.RecentTargets ??= new List<string>();
            loaded.LastTarget ??= string.Empty;
            if (loaded.PingCount is not (0 or 4 or 10))
            {
                loaded.PingCount = 0;
            }

            return loaded;
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string? dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(settings, JsonOptions);
        string tempPath = FilePath + ".tmp";
        File.WriteAllText(tempPath, json, Utf8NoBom);
        File.Move(tempPath, FilePath, overwrite: true);
    }

    public static bool AddRecentTarget(AppSettings settings, string target)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(target))
        {
            return false;
        }

        string trimmed = target.Trim();
        settings.RecentTargets.RemoveAll(t => string.Equals(t, trimmed, StringComparison.OrdinalIgnoreCase));
        settings.RecentTargets.Insert(0, trimmed);

        if (settings.RecentTargets.Count > MaxRecentTargets)
        {
            settings.RecentTargets.RemoveRange(MaxRecentTargets, settings.RecentTargets.Count - MaxRecentTargets);
        }

        settings.LastTarget = trimmed;
        return true;
    }
}
