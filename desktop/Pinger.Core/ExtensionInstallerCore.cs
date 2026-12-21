using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Pinger.Core;

public sealed record InstallFileResult(
    string InstallRoot,
    string ExtensionDir,
    string HostDir,
    string HostBatPath,
    string ChromeManifestPath,
    string FirefoxManifestPath,
    int ExtractedCount);

public sealed record InstallFilesStatus(
    bool ExtensionPresent,
    bool HostBatPresent,
    bool ChromeManifestPresent,
    bool FirefoxManifestPresent,
    string ExtensionDir,
    string ChromeManifestPath,
    string FirefoxManifestPath);

public static class ExtensionInstallerCore
{
    public const string FixedExtensionId = "gfepdmddjmpndndaacmopoppcpkcdfjb";
    public const string FirefoxExtensionId = "pinger@local";
    public const string NativeHostName = "com.pinger.host";

    public const string ChromeRegKeyPath = @"Software\Google\Chrome\NativeMessagingHosts\" + NativeHostName;
    public const string EdgeRegKeyPath = @"Software\Microsoft\Edge\NativeMessagingHosts\" + NativeHostName;
    public const string BraveRegKeyPath = @"Software\BraveSoftware\Brave-Browser\NativeMessagingHosts\" + NativeHostName;
    public const string FirefoxRegKeyPath = @"Software\Mozilla\NativeMessagingHosts\" + NativeHostName;

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    private static readonly JsonSerializerOptions ManifestJsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string GetDefaultInstallRoot()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Pinger");
    }

    public static string BuildChromiumManifestJson(string hostBatPath, string extensionId = FixedExtensionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostBatPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(extensionId);

        string normalizedBat = hostBatPath.Replace('\\', '/');
        var payload = new
        {
            name = NativeHostName,
            description = "Pinger native host",
            path = normalizedBat,
            type = "stdio",
            allowed_origins = new[] { $"chrome-extension://{extensionId}/" }
        };

        return JsonSerializer.Serialize(payload, ManifestJsonOptions) + Environment.NewLine;
    }

    public static string BuildFirefoxManifestJson(string hostBatPath, string firefoxId = FirefoxExtensionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostBatPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(firefoxId);

        string normalizedBat = hostBatPath.Replace('\\', '/');
        var payload = new
        {
            name = NativeHostName,
            description = "Pinger native host",
            path = normalizedBat,
            type = "stdio",
            allowed_extensions = new[] { firefoxId }
        };

        return JsonSerializer.Serialize(payload, ManifestJsonOptions) + Environment.NewLine;
    }

    public static InstallFileResult InstallFilesToDirectory(
        string installRoot,
        IReadOnlyDictionary<string, byte[]> payloadFiles,
        string extensionId = FixedExtensionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);
        ArgumentNullException.ThrowIfNull(payloadFiles);

        string fullRoot = Path.GetFullPath(installRoot);
        Directory.CreateDirectory(fullRoot);

        int extracted = 0;
        foreach (KeyValuePair<string, byte[]> kvp in payloadFiles)
        {
            string relative = kvp.Key.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrWhiteSpace(relative))
            {
                continue;
            }

            string[] segments = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Any(s => s is "." or ".."))
            {
                throw new InvalidOperationException($"Güvenli olmayan dosya yolu: {kvp.Key}");
            }

            string targetPath = Path.GetFullPath(Path.Combine([fullRoot, .. segments]));
            string rootPrefix = fullRoot.EndsWith(Path.DirectorySeparatorChar)
                ? fullRoot
                : fullRoot + Path.DirectorySeparatorChar;
            if (!targetPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Kök dizin dışı yol engellendi: {kvp.Key}");
            }

            string? parentDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            File.WriteAllBytes(targetPath, kvp.Value);
            extracted++;
        }

        string extensionDir = Path.Combine(fullRoot, "extension");
        string hostDir = Path.Combine(fullRoot, "native-host");
        Directory.CreateDirectory(extensionDir);
        Directory.CreateDirectory(hostDir);

        string hostBatPath = Path.Combine(hostDir, "host.bat");
        string chromeManifestPath = Path.Combine(hostDir, "com.pinger.host.json");
        string firefoxManifestPath = Path.Combine(hostDir, "com.pinger.host.firefox.json");
        string lastIdPath = Path.Combine(hostDir, "last-extension-id.txt");

        string chromeJson = BuildChromiumManifestJson(hostBatPath, extensionId);
        string firefoxJson = BuildFirefoxManifestJson(hostBatPath, FirefoxExtensionId);

        // Native Messaging rejects UTF-8 BOM — always write BOM-less UTF-8
        File.WriteAllText(chromeManifestPath, chromeJson, Utf8NoBom);
        File.WriteAllText(firefoxManifestPath, firefoxJson, Utf8NoBom);
        File.WriteAllText(lastIdPath, extensionId + Environment.NewLine, Utf8NoBom);

        return new InstallFileResult(
            fullRoot,
            extensionDir,
            hostDir,
            hostBatPath,
            chromeManifestPath,
            firefoxManifestPath,
            extracted);
    }

    public static InstallFilesStatus InspectInstallationDirectory(string installRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);

        string fullRoot = Path.GetFullPath(installRoot);
        string extensionDir = Path.Combine(fullRoot, "extension");
        string hostDir = Path.Combine(fullRoot, "native-host");
        string manifestFile = Path.Combine(extensionDir, "manifest.json");
        string hostBatPath = Path.Combine(hostDir, "host.bat");
        string chromeManifestPath = Path.Combine(hostDir, "com.pinger.host.json");
        string firefoxManifestPath = Path.Combine(hostDir, "com.pinger.host.firefox.json");

        return new InstallFilesStatus(
            ExtensionPresent: File.Exists(manifestFile),
            HostBatPresent: File.Exists(hostBatPath),
            ChromeManifestPresent: File.Exists(chromeManifestPath),
            FirefoxManifestPresent: File.Exists(firefoxManifestPath),
            ExtensionDir: extensionDir,
            ChromeManifestPath: chromeManifestPath,
            FirefoxManifestPath: firefoxManifestPath);
    }
}
