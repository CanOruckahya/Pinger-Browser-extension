using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Pinger.Core;

namespace Pinger.Core.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static async Task<int> Main()
    {
        Run("TargetValidator tests", TestTargetValidator);
        Run("PingStatsTracker tests", TestPingStatsTracker);
        Run("ExtensionInstallerCore tests", TestExtensionInstallerCore);
        Run("SettingsStore tests", TestSettingsStore);
        await RunAsync("NetworkDiagnosticsEngine tests", TestDiagnosticsEngineAsync);

        Console.WriteLine();
        Console.WriteLine($"Total: {_passed + _failed}, Passed: {_passed}, Failed: {_failed}");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static async Task RunAsync(string name, Func<Task> test)
    {
        try
        {
            await test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message} (expected: '{expected}', actual: '{actual}')");
        }
    }

    private static void TestTargetValidator()
    {
        AssertEqual("8.8.8.8", TargetValidator.ValidateTarget("8.8.8.8"), "IPv4 should validate");
        AssertEqual("192.168.1.1", TargetValidator.ValidateTarget("  http://192.168.1.1:8080/admin?x=1  "), "URL + port should normalize to IPv4");
        AssertEqual("google.com", TargetValidator.ValidateTarget("https://google.com/search?q=ping#top"), "HTTPS URL should normalize to domain");
        AssertEqual("::1", TargetValidator.ValidateTarget("[::1]:443"), "Bracketed IPv6 + port should normalize");
        AssertEqual("2001:4860:4860::8888", TargetValidator.ValidateTarget("2001:4860:4860::8888"), "IPv6 should validate");
        AssertEqual("localhost", TargetValidator.ValidateTarget("localhost"), "Single-label localhost should validate");
        AssertEqual("1.1.1.1", TargetValidator.ValidateTarget("\"1.1.1.1\","), "Quoted target should normalize");

        Assert(TargetValidator.ValidateTarget("") is null, "Empty target should be rejected");
        Assert(TargetValidator.ValidateTarget("   ") is null, "Whitespace target should be rejected");
        Assert(TargetValidator.ValidateTarget("8.8.8.8 && calc.exe") is null, "Shell injection must be rejected");
        Assert(TargetValidator.ValidateTarget("8.8.8.8;whoami") is null, "Semicolon injection must be rejected");
        Assert(TargetValidator.ValidateTarget("999.999.999.999") is null, "Out-of-range IPv4 must be rejected");
        Assert(TargetValidator.ValidateTarget(new string('a', 260) + ".com") is null, "Overlong target must be rejected");

        IReadOnlyList<int> defaults = TargetValidator.ParsePorts("");
        AssertEqual(5, defaults.Count, "Empty port string should fall back to 5 default ports");
        AssertEqual(80, defaults[0], "First default port should be 80");

        IReadOnlyList<int> custom = TargetValidator.ParsePorts("443, 80; 443 99999 abc 22");
        AssertEqual(3, custom.Count, "Ports should dedupe and skip invalid values");
        AssertEqual(443, custom[0], "Custom port[0]");
        AssertEqual(80, custom[1], "Custom port[1]");
        AssertEqual(22, custom[2], "Custom port[2]");

        IReadOnlyList<int> noneValid = TargetValidator.ParsePorts("abc, 70000, -1");
        AssertEqual(0, noneValid.Count, "Non-empty invalid port list should return empty");

        string manyPorts = string.Join(",", Enumerable.Range(1, 50));
        AssertEqual(32, TargetValidator.ParsePorts(manyPorts).Count, "Ports should cap at 32");
    }

    private static void TestPingStatsTracker()
    {
        // Scenario 1: Starting on an online host
        var tracker = new PingStatsTracker();
        AssertEqual(HostWatchState.Unknown, tracker.WatchState, "Initial watch state should be Unknown");

        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(1, true, 10)), "Sample 1 ok");
        AssertEqual(HostWatchState.Online, tracker.WatchState, "Watch state becomes Online silently");
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(2, true, 20)), "Sample 2 ok");
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(3, true, 31)), "Sample 3 ok");

        AssertEqual(3, tracker.Sent, "Sent count");
        AssertEqual(3, tracker.Received, "Received count");
        AssertEqual(0, tracker.Lost, "Lost count");
        AssertEqual(0, tracker.LossPercent, "Loss percent");
        AssertEqual(10, tracker.MinRtt, "Min RTT");
        AssertEqual(31, tracker.MaxRtt, "Max RTT");
        AssertEqual(20, tracker.AvgRtt, "Avg RTT");

        // Transient 1-2 timeouts + reply stays silent (no false Offline/Online alert)
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(4, false, null)), "Transient fail 1");
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(5, false, null)), "Transient fail 2");
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(6, true, 12)), "Reply after 2 fails should not trigger alert");
        AssertEqual(HostWatchState.Online, tracker.WatchState, "Watch state remains Online");

        // 3 consecutive timeouts from Online trigger Down (Offline) alert once
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(7, false, null)), "Fail 1");
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(8, false, null)), "Fail 2");
        AssertEqual(WatchAlertKind.Down, tracker.RecordSample(MakeSample(9, false, null)), "Fail 3 triggers Down");
        AssertEqual(HostWatchState.Offline, tracker.WatchState, "Watch state is Offline");
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(10, false, null)), "Fail 4 should not duplicate Down");

        // Next success triggers Recovered (Aktif) alert once
        AssertEqual(WatchAlertKind.Recovered, tracker.RecordSample(MakeSample(11, true, 15)), "Recovery alert");
        AssertEqual(HostWatchState.Online, tracker.WatchState, "Watch state returns to Online");
        AssertEqual(WatchAlertKind.None, tracker.RecordSample(MakeSample(12, true, 15)), "No duplicate recovery");

        // Sliding 30-sample cap
        for (int i = 13; i <= 50; i++)
        {
            tracker.RecordSample(MakeSample(i, true, i));
        }
        AssertEqual(30, tracker.Samples.Count, "Samples should cap at 30");
        AssertEqual(21, tracker.Samples[0].Seq, "Oldest retained sample seq should be 21");
        AssertEqual(50, tracker.Samples[^1].Seq, "Newest retained sample seq should be 50");

        string header = tracker.BuildSummaryHeader("8.8.8.8", DiagnosticTool.Ping);
        Assert(header.Contains("8.8.8.8") && header.Contains("Gönderilen:"), "Summary header should contain stats");

        tracker.Reset();
        AssertEqual(0, tracker.Sent, "Reset should clear Sent");
        AssertEqual(0, tracker.Samples.Count, "Reset should clear Samples");
        Assert(tracker.LastSample is null, "Reset should clear LastSample");
        AssertEqual(HostWatchState.Unknown, tracker.WatchState, "Reset should restore WatchState to Unknown");

        // Scenario 2: Starting on an already-offline host -> first 3+ timeouts MUST NOT notify
        var offlineStart = new PingStatsTracker();
        AssertEqual(WatchAlertKind.None, offlineStart.RecordSample(MakeSample(1, false, null)), "Initial fail 1 silent");
        AssertEqual(WatchAlertKind.None, offlineStart.RecordSample(MakeSample(2, false, null)), "Initial fail 2 silent");
        AssertEqual(WatchAlertKind.None, offlineStart.RecordSample(MakeSample(3, false, null)), "Initial fail 3 silent");
        AssertEqual(HostWatchState.Offline, offlineStart.WatchState, "Watch state becomes Offline silently on initial 3 timeouts");
        AssertEqual(WatchAlertKind.None, offlineStart.RecordSample(MakeSample(4, false, null)), "Initial fail 4 silent");

        // When it finally answers, notify Aktif (Recovered)
        AssertEqual(WatchAlertKind.Recovered, offlineStart.RecordSample(MakeSample(5, true, 18)), "First reply after initial offline notifies Aktif");
        AssertEqual(HostWatchState.Online, offlineStart.WatchState, "Watch state is now Online");

        // Then if it goes down again, notify Offline (Down)
        AssertEqual(WatchAlertKind.None, offlineStart.RecordSample(MakeSample(6, false, null)), "Drop fail 1");
        AssertEqual(WatchAlertKind.None, offlineStart.RecordSample(MakeSample(7, false, null)), "Drop fail 2");
        AssertEqual(WatchAlertKind.Down, offlineStart.RecordSample(MakeSample(8, false, null)), "Drop fail 3 notifies Offline");

        // Scenario 3: Initial 1 timeout (e.g., ARP miss) followed by reply stays silent
        var arpMiss = new PingStatsTracker();
        AssertEqual(WatchAlertKind.None, arpMiss.RecordSample(MakeSample(1, false, null)), "Initial single timeout silent");
        AssertEqual(HostWatchState.Unknown, arpMiss.WatchState, "Still Unknown after 1 timeout");
        AssertEqual(WatchAlertKind.None, arpMiss.RecordSample(MakeSample(2, true, 5)), "Reply after 1 initial timeout transitions Unknown->Online silently");
        AssertEqual(HostWatchState.Online, arpMiss.WatchState, "Watch state is Online");
    }

    private static PingSample MakeSample(int seq, bool ok, int? rtt) =>
        new(seq, ok, rtt, ok ? 56 : null, "8.8.8.8", ok ? "Success" : "TimedOut", DateTimeOffset.UtcNow);

    private static void TestExtensionInstallerCore()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "pinger-inst-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string chromeJson = ExtensionInstallerCore.BuildChromiumManifestJson(@"C:\Users\Can\AppData\Local\Pinger\native-host\host.bat");
            using (JsonDocument doc = JsonDocument.Parse(chromeJson))
            {
                JsonElement root = doc.RootElement;
                AssertEqual("com.pinger.host", root.GetProperty("name").GetString(), "Chrome manifest name");
                AssertEqual("C:/Users/Can/AppData/Local/Pinger/native-host/host.bat", root.GetProperty("path").GetString(), "Forward slashes in path");
                AssertEqual("chrome-extension://gfepdmddjmpndndaacmopoppcpkcdfjb/", root.GetProperty("allowed_origins")[0].GetString(), "Fixed extension ID");
            }

            string ffJson = ExtensionInstallerCore.BuildFirefoxManifestJson(@"C:\Pinger\native-host\host.bat");
            using (JsonDocument doc = JsonDocument.Parse(ffJson))
            {
                AssertEqual("pinger@local", doc.RootElement.GetProperty("allowed_extensions")[0].GetString(), "Firefox ID");
            }

            var payload = new Dictionary<string, byte[]>
            {
                ["extension/manifest.json"] = Encoding.UTF8.GetBytes("{\"manifest_version\":3}"),
                ["extension/icons/icon16.png"] = [1, 2, 3, 4],
                ["native-host/host.bat"] = Encoding.ASCII.GetBytes("@echo off\r\n")
            };

            InstallFileResult result = ExtensionInstallerCore.InstallFilesToDirectory(tempRoot, payload);
            AssertEqual(3, result.ExtractedCount, "Extracted file count");

            byte[] manifestBytes = File.ReadAllBytes(result.ChromeManifestPath);
            bool hasBom = manifestBytes.Length >= 3 &&
                          manifestBytes[0] == 0xEF &&
                          manifestBytes[1] == 0xBB &&
                          manifestBytes[2] == 0xBF;
            Assert(!hasBom, "Native host manifest must NOT contain UTF-8 BOM");

            InstallFilesStatus status = ExtensionInstallerCore.InspectInstallationDirectory(tempRoot);
            Assert(status.ExtensionPresent, "Extension manifest should exist");
            Assert(status.HostBatPresent, "host.bat should exist");
            Assert(status.ChromeManifestPresent, "Chrome manifest should exist");
            Assert(status.FirefoxManifestPresent, "Firefox manifest should exist");

            bool blockedTraversal = false;
            try
            {
                ExtensionInstallerCore.InstallFilesToDirectory(tempRoot, new Dictionary<string, byte[]>
                {
                    ["../evil.txt"] = [1]
                });
            }
            catch (InvalidOperationException)
            {
                blockedTraversal = true;
            }
            Assert(blockedTraversal, "Path traversal must throw InvalidOperationException");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static void TestSettingsStore()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "pinger-cfg-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string cfgPath = Path.Combine(tempDir, "settings.json");
            var store = new SettingsStore(cfgPath);

            AppSettings defaults = store.Load();
            AssertEqual("basic", defaults.UiMode, "Default UI mode should be basic");
            Assert(defaults.NotifyEnabled, "Notify should default to true");

            for (int i = 1; i <= 10; i++)
            {
                SettingsStore.AddRecentTarget(defaults, $"10.0.0.{i}");
            }
            // Add duplicate with different case
            SettingsStore.AddRecentTarget(defaults, "LOCALHOST");
            SettingsStore.AddRecentTarget(defaults, "localhost");

            AssertEqual(8, defaults.RecentTargets.Count, "Recent targets capped at 8");
            AssertEqual("localhost", defaults.RecentTargets[0], "Most recent target first");
            AssertEqual(1, defaults.RecentTargets.Count(x => x.Equals("localhost", StringComparison.OrdinalIgnoreCase)), "Case-insensitive dedupe");

            defaults.UiMode = "advanced";
            defaults.MiniMode = true;
            defaults.MiniX = 900;
            defaults.MiniY = 700;
            store.Save(defaults);

            AppSettings reloaded = store.Load();
            AssertEqual("advanced", reloaded.UiMode, "Reloaded UI mode");
            Assert(reloaded.MiniMode, "Reloaded MiniMode");
            AssertEqual(900, reloaded.MiniX, "Reloaded MiniX");
            AssertEqual(700, reloaded.MiniY, "Reloaded MiniY");
            AssertEqual(8, reloaded.RecentTargets.Count, "Reloaded recents count");

            // Corrupt JSON should recover cleanly to defaults
            File.WriteAllText(cfgPath, "{ broken json");
            AppSettings recovered = store.Load();
            AssertEqual("basic", recovered.UiMode, "Corrupt settings should fall back to defaults");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static async Task TestDiagnosticsEngineAsync()
    {
        // 1. Port scan against an open local TcpListener + a closed ephemeral port
        using var openListener = new TcpListener(IPAddress.Loopback, 0);
        openListener.Start();
        int openPort = ((IPEndPoint)openListener.LocalEndpoint).Port;

        int closedPort;
        using (var closedProbe = new TcpListener(IPAddress.Loopback, 0))
        {
            closedProbe.Start();
            closedPort = ((IPEndPoint)closedProbe.LocalEndpoint).Port;
        }

        var portLines = new List<string>();
        await NetworkDiagnosticsEngine.RunPortScanAsync(
            "127.0.0.1",
            [openPort, closedPort],
            500,
            (line, _) => portLines.Add(line),
            CancellationToken.None);

        Assert(portLines.Any(l => l.Contains("[OPEN]") && l.Contains($":{openPort}")), "Open port should be detected");
        Assert(portLines.Any(l => l.Contains("[CLOSED]") && l.Contains($":{closedPort}")), "Closed port should be detected");
        Assert(portLines.Any(l => l.Contains("1/2 open")), "Port summary should report 1/2 open");

        // 2. DNS lookup for localhost
        var dnsLines = new List<string>();
        await NetworkDiagnosticsEngine.RunDnsLookupAsync(
            "localhost",
            (line, _) => dnsLines.Add(line),
            CancellationToken.None);

        Assert(dnsLines.Any(l => l.Contains("DNS lookup complete.")), "DNS lookup should complete");
        Assert(dnsLines.Any(l => l.Contains("HostName") || l.Contains("IPv4") || l.Contains("IPv6")), "DNS lookup should emit host or IP lines");

        // 3. Cancellation responsiveness during continuous ping loop
        using var cts = new CancellationTokenSource();
        var pingLines = new List<string>();
        Task pingTask = NetworkDiagnosticsEngine.RunPingAsync(
            "127.0.0.1",
            count: 0,
            timeoutMs: 500,
            intervalMs: 1000,
            onLine: (line, _) =>
            {
                pingLines.Add(line);
                cts.Cancel();
            },
            onSample: _ => { },
            cts.Token);

        Task completed = await Task.WhenAny(pingTask, Task.Delay(3000));
        Assert(completed == pingTask, "Cancelled continuous ping must exit promptly");
        await pingTask;
        Assert(pingLines.Count >= 1, "At least one ping line before cancel");
    }
}
