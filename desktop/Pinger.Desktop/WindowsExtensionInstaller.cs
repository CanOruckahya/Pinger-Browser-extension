using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;
using Pinger.Core;

namespace Pinger.Desktop;

internal enum BrowserKind
{
    Chrome,
    Edge,
    Brave,
    Firefox
}

internal sealed record BrowserStatus(
    BrowserKind Kind,
    string DisplayName,
    bool Installed,
    bool HostRegistered,
    string? ExecutablePath,
    string ExtensionsUrl);

internal sealed record ExtensionSetupStatus(
    InstallFilesStatus Files,
    IReadOnlyList<BrowserStatus> Browsers)
{
    public bool IsReady =>
        Files.ExtensionPresent &&
        Files.HostBatPresent &&
        Files.ChromeManifestPresent &&
        Browsers.Any(b => b.HostRegistered);
}

internal sealed class WindowsExtensionInstaller
{
    private const string PayloadPrefix = "PingerPayload/";

    public string InstallRoot { get; }

    public WindowsExtensionInstaller(string? installRoot = null)
    {
        InstallRoot = string.IsNullOrWhiteSpace(installRoot)
            ? ExtensionInstallerCore.GetDefaultInstallRoot()
            : installRoot;
    }

    public ExtensionSetupStatus GetStatus()
    {
        InstallFilesStatus files = ExtensionInstallerCore.InspectInstallationDirectory(InstallRoot);

        var browsers = new List<BrowserStatus>
        {
            BuildBrowserStatus(
                BrowserKind.Chrome,
                "Chrome",
                FindChromeExecutable(),
                ExtensionInstallerCore.ChromeRegKeyPath,
                files.ChromeManifestPath,
                "chrome://extensions"),
            BuildBrowserStatus(
                BrowserKind.Edge,
                "Edge",
                FindEdgeExecutable(),
                ExtensionInstallerCore.EdgeRegKeyPath,
                files.ChromeManifestPath,
                "edge://extensions"),
            BuildBrowserStatus(
                BrowserKind.Brave,
                "Brave",
                FindBraveExecutable(),
                ExtensionInstallerCore.BraveRegKeyPath,
                files.ChromeManifestPath,
                "brave://extensions"),
            BuildBrowserStatus(
                BrowserKind.Firefox,
                "Firefox",
                FindFirefoxExecutable(),
                ExtensionInstallerCore.FirefoxRegKeyPath,
                files.FirefoxManifestPath,
                "about:debugging#/runtime/this-firefox")
        };

        return new ExtensionSetupStatus(files, browsers);
    }

    public InstallFileResult InstallOrRepair()
    {
        Dictionary<string, byte[]> payload = LoadEmbeddedPayload();
        if (payload.Count == 0)
        {
            throw new InvalidOperationException("Gömülü eklenti dosyaları bulunamadı.");
        }

        InstallFileResult result = ExtensionInstallerCore.InstallFilesToDirectory(InstallRoot, payload);

        SetRegistryDefaultValue(ExtensionInstallerCore.ChromeRegKeyPath, result.ChromeManifestPath);
        SetRegistryDefaultValue(ExtensionInstallerCore.EdgeRegKeyPath, result.ChromeManifestPath);
        SetRegistryDefaultValue(ExtensionInstallerCore.BraveRegKeyPath, result.ChromeManifestPath);
        SetRegistryDefaultValue(ExtensionInstallerCore.FirefoxRegKeyPath, result.FirefoxManifestPath);

        return result;
    }

    public void UninstallHostRegistration()
    {
        DeleteRegistryTree(ExtensionInstallerCore.ChromeRegKeyPath);
        DeleteRegistryTree(ExtensionInstallerCore.EdgeRegKeyPath);
        DeleteRegistryTree(ExtensionInstallerCore.BraveRegKeyPath);
        DeleteRegistryTree(ExtensionInstallerCore.FirefoxRegKeyPath);
    }

    public bool OpenBrowserExtensionsPage(BrowserKind kind, out string message)
    {
        ExtensionSetupStatus status = GetStatus();
        BrowserStatus? browser = status.Browsers.FirstOrDefault(b => b.Kind == kind);
        if (browser is null || string.IsNullOrWhiteSpace(browser.ExecutablePath) || !File.Exists(browser.ExecutablePath))
        {
            message = $"{browser?.DisplayName ?? kind.ToString()} kurulu görünmüyor.";
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = browser.ExecutablePath,
                Arguments = browser.ExtensionsUrl,
                UseShellExecute = false
            });
            message = $"{browser.DisplayName} açıldı ({browser.ExtensionsUrl}).";
            return true;
        }
        catch (Exception ex)
        {
            message = $"{browser.DisplayName} açılamadı: {ex.Message}";
            return false;
        }
    }

    public bool OpenExtensionFolder(out string message)
    {
        InstallFilesStatus files = ExtensionInstallerCore.InspectInstallationDirectory(InstallRoot);
        string target = Directory.Exists(files.ExtensionDir)
            ? files.ExtensionDir
            : Directory.Exists(InstallRoot)
                ? InstallRoot
                : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{target}\"",
                UseShellExecute = true
            });
            message = $"Klasör açıldı: {target}";
            return true;
        }
        catch (Exception ex)
        {
            message = $"Klasör açılamadı: {ex.Message}";
            return false;
        }
    }

    private static Dictionary<string, byte[]> LoadEmbeddedPayload()
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        var dict = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

        foreach (string resName in asm.GetManifestResourceNames())
        {
            if (!resName.StartsWith(PayloadPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            string relativePath = resName[PayloadPrefix.Length..].Replace('\\', '/');
            using Stream? stream = asm.GetManifestResourceStream(resName);
            if (stream is null)
            {
                continue;
            }

            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            dict[relativePath] = ms.ToArray();
        }

        return dict;
    }

    private static BrowserStatus BuildBrowserStatus(
        BrowserKind kind,
        string displayName,
        string? exePath,
        string regKeyPath,
        string expectedManifestPath,
        string extensionsUrl)
    {
        bool installed = !string.IsNullOrEmpty(exePath) && File.Exists(exePath);
        bool registered = IsRegistryPointingToManifest(regKeyPath, expectedManifestPath);
        return new BrowserStatus(kind, displayName, installed, registered, exePath, extensionsUrl);
    }

    private static bool IsRegistryPointingToManifest(string regKeyPath, string expectedManifestPath)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(regKeyPath, writable: false);
            if (key?.GetValue(null) is not string value || string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            return string.Equals(
                Path.GetFullPath(value.Trim()),
                Path.GetFullPath(expectedManifestPath),
                StringComparison.OrdinalIgnoreCase) && File.Exists(value.Trim());
        }
        catch
        {
            return false;
        }
    }

    private static void SetRegistryDefaultValue(string regKeyPath, string value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(regKeyPath, writable: true);
        key.SetValue(null, value, RegistryValueKind.String);
    }

    private static void DeleteRegistryTree(string regKeyPath)
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(regKeyPath, throwOnMissingSubKey: false);
        }
        catch
        {
            // Ignore registry cleanup errors on missing keys
        }
    }

    private static string? FindChromeExecutable() => FindFirstExisting(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe"));

    private static string? FindEdgeExecutable() => FindFirstExisting(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Edge\Application\msedge.exe"));

    private static string? FindBraveExecutable() => FindFirstExisting(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"BraveSoftware\Brave-Browser\Application\brave.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"BraveSoftware\Brave-Browser\Application\brave.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"BraveSoftware\Brave-Browser\Application\brave.exe"));

    private static string? FindFirefoxExecutable() => FindFirstExisting(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Mozilla Firefox\firefox.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Mozilla Firefox\firefox.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Mozilla Firefox\firefox.exe"));

    private static string? FindFirstExisting(params string[] paths)
    {
        foreach (string path in paths)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                return path;
            }
        }
        return null;
    }
}
