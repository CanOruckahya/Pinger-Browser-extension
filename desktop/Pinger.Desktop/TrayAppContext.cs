using System.Drawing;
using System.Text;
using Pinger.Core;

namespace Pinger.Desktop;

internal readonly record struct TrayLogEntry(string Text, LogLevel Level, DateTimeOffset Timestamp);

internal sealed class TrayAppContext : ApplicationContext
{
    private const int MaxStoredLogEntries = 400;

    private readonly Control _marshalControl;
    private readonly SettingsStore _settingsStore;
    private readonly List<TrayLogEntry> _logEntries = new();
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly ToolStripMenuItem _statusMenuItem;
    private readonly ToolStripMenuItem _stopMenuItem;
    private readonly ToolStripMenuItem _miniToggleMenuItem;
    private readonly ToolStripMenuItem _quickPingSubMenu;
    private readonly ToolStripMenuItem _autostartMenuItem;
    private readonly HotkeyWindow _hotkeyWindow;
    private readonly QuickPingForm _quickForm;
    private readonly MiniWidgetForm _miniForm;
    private readonly EventWaitHandle? _showSignal;
    private readonly RegisteredWaitHandle? _showWaitRegistration;

    private Icon? _currentTrayIcon;
    private TrayVisualState _currentTrayState = TrayVisualState.Idle;
    private CancellationTokenSource? _runCts;
    private int _runGeneration;

    public AppSettings Settings { get; }
    public PingStatsTracker Stats { get; } = new();
    public WindowsExtensionInstaller Installer { get; } = new();
    public bool IsExtensionReady { get; private set; }
    public bool IsRunning { get; private set; }
    public DiagnosticTool ActiveTool { get; private set; } = DiagnosticTool.Ping;
    public string CurrentTarget { get; private set; } = string.Empty;
    public string LastError { get; private set; } = string.Empty;
    public IReadOnlyList<TrayLogEntry> LogEntries => _logEntries;

    public TrayAppContext(bool startMinimized, EventWaitHandle? showSignal)
    {
        _marshalControl = new Control();
        _ = _marshalControl.Handle;

        _settingsStore = new SettingsStore();
        Settings = _settingsStore.Load();
        CurrentTarget = string.IsNullOrWhiteSpace(Settings.LastTarget)
            ? (Settings.RecentTargets.FirstOrDefault() ?? string.Empty)
            : Settings.LastTarget;
        IsExtensionReady = Installer.GetStatus().IsReady;

        _showSignal = showSignal;
        if (_showSignal is not null)
        {
            _showWaitRegistration = ThreadPool.RegisterWaitForSingleObject(
                _showSignal,
                (_, timedOut) =>
                {
                    if (!timedOut)
                    {
                        RunOnUi(() => ShowPrimaryUi());
                    }
                },
                state: null,
                millisecondsTimeOutInterval: -1,
                executeOnlyOnce: false);
        }

        _hotkeyWindow = new HotkeyWindow();
        _hotkeyWindow.HotkeyPressed += (_, _) => TogglePrimaryUi();
        if (Settings.HotkeyEnabled)
        {
            _hotkeyWindow.Register();
        }

        _quickForm = new QuickPingForm(this);
        _miniForm = new MiniWidgetForm(this);

        // Tray context menu
        _trayMenu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = false,
            Font = Theme.UiFont(9f),
            BackColor = Theme.Panel,
            ForeColor = Theme.Text
        };

        _statusMenuItem = new ToolStripMenuItem("Pinger — Hazır") { Enabled = false };
        _stopMenuItem = new ToolStripMenuItem("Aktif İşlemi Durdur", null, (_, _) => StopDiagnostic())
        {
            Visible = false
        };
        var openItem = new ToolStripMenuItem("Hızlı Ping Aç (Ctrl+Alt+P)", null, (_, _) => ShowFlyout(openSetupTab: false));
        _miniToggleMenuItem = new ToolStripMenuItem("Sabit Mini Çubuk (📌)", null, (_, _) => ToggleMiniMode())
        {
            Checked = Settings.MiniMode
        };
        _quickPingSubMenu = new ToolStripMenuItem("Hızlı Pingle");
        var setupItem = new ToolStripMenuItem("Tarayıcı Eklentisi Kurulumu (🧩)...", null, (_, _) => OpenExtensionSetup());
        _autostartMenuItem = new ToolStripMenuItem("Windows ile Başlat", null, OnToggleAutostart)
        {
            Checked = AutostartHelper.IsEnabled()
        };
        var exitItem = new ToolStripMenuItem("Çıkış", null, (_, _) => ExitApplication());

        _trayMenu.Items.Add(_statusMenuItem);
        _trayMenu.Items.Add(_stopMenuItem);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(openItem);
        _trayMenu.Items.Add(_miniToggleMenuItem);
        _trayMenu.Items.Add(_quickPingSubMenu);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(setupItem);
        _trayMenu.Items.Add(_autostartMenuItem);
        _trayMenu.Items.Add(new ToolStripSeparator());
        _trayMenu.Items.Add(exitItem);
        _trayMenu.Opening += (_, _) => RefreshContextMenuState();

        _currentTrayIcon = TrayIconRenderer.CreateTrayIcon(TrayVisualState.Idle);
        _trayIcon = new NotifyIcon
        {
            Icon = _currentTrayIcon,
            ContextMenuStrip = _trayMenu,
            Visible = true,
            Text = ClampTooltip("Pinger — Hazır (Ctrl+Alt+P)")
        };
        _trayIcon.MouseClick += OnTrayMouseClick;

        RefreshQuickPingSubMenu();
        UpdateTrayVisuals();

        if (!startMinimized)
        {
            RunOnUi(() =>
            {
                if (Settings.MiniMode)
                {
                    _miniForm.ShowAnchored();
                }
                else
                {
                    _quickForm.ShowAtBottomRight(openSetupTab: false);
                }
            });
        }
        else if (Settings.MiniMode)
        {
            RunOnUi(() => _miniForm.ShowAnchored());
        }
        else
        {
            _trayIcon.ShowBalloonTip(
                2200,
                "Pinger Desktop Hazır",
                "Sağ alt tepsiden veya Ctrl+Alt+P ile hızlı ping açabilirsiniz.",
                ToolTipIcon.Info);
        }
    }

    public void RefreshExtensionReadyStatus()
    {
        IsExtensionReady = Installer.GetStatus().IsReady;
        SyncAllViews();
    }

    public void SetActiveTool(DiagnosticTool tool)
    {
        if (IsRunning) return;
        ActiveTool = tool;
    }

    public void ToggleUiMode()
    {
        Settings.UiMode = Settings.UiMode == "advanced" ? "basic" : "advanced";
        if (Settings.UiMode == "basic" && !IsRunning)
        {
            ActiveTool = DiagnosticTool.Ping;
        }
        SaveSettingsSafe();
        _quickForm.ApplyModeAndSyncAll();
    }

    public void SetUiModeSilently(string mode)
    {
        Settings.UiMode = mode == "advanced" ? "advanced" : "basic";
        SaveSettingsSafe();
    }

    public void SetNotifyEnabled(bool enabled)
    {
        Settings.NotifyEnabled = enabled;
        SaveSettingsSafe();
        _quickForm.ApplyModeAndSyncAll();
    }

    public void SetShowTimestamp(bool enabled)
    {
        Settings.ShowTimestamp = enabled;
        SaveSettingsSafe();
        _quickForm.ApplyModeAndSyncAll();
    }

    public void SetPingCount(int count)
    {
        Settings.PingCount = count is 4 or 10 ? count : 0;
        SaveSettingsSafe();
    }

    public void SetDefaultPorts(string portsRaw)
    {
        string trimmed = string.IsNullOrWhiteSpace(portsRaw) ? "80,443,22,3389,8080" : portsRaw.Trim();
        Settings.DefaultPorts = trimmed;
        SaveSettingsSafe();
    }

    public void SaveMiniWidgetPosition(Point location)
    {
        Settings.MiniX = location.X;
        Settings.MiniY = location.Y;
        SaveSettingsSafe();
    }

    public void ResetMiniWidgetPosition()
    {
        Settings.MiniX = null;
        Settings.MiniY = null;
        SaveSettingsSafe();
    }

    public void SwitchToMiniWidget()
    {
        Settings.MiniMode = true;
        SaveSettingsSafe();
        _miniToggleMenuItem.Checked = true;
        _quickForm.HideFlyout();
        _miniForm.ShowAnchored();
    }

    public void ExpandFromMiniWidget(bool openSetupTab)
    {
        if (!openSetupTab)
        {
            Settings.MiniMode = false;
            SaveSettingsSafe();
            _miniToggleMenuItem.Checked = false;
            _miniForm.Hide();
        }
        _quickForm.ShowAtBottomRight(openSetupTab);
    }

    public void OpenExtensionSetup()
    {
        _quickForm.ShowAtBottomRight(openSetupTab: true);
    }

    public void StartDiagnostic(string rawTarget, DiagnosticTool tool, int pingCount, string? portsRaw)
    {
        StopDiagnosticInternal(logStopLine: false);

        string? validTarget = TargetValidator.ValidateTarget(rawTarget);
        if (validTarget is null)
        {
            LastError = "Geçersiz hedef (IP veya hostname girin).";
            AppendLog(LastError, LogLevel.Fail);
            SyncAllViews();
            return;
        }

        IReadOnlyList<int> ports = Array.Empty<int>();
        if (tool == DiagnosticTool.Port)
        {
            string sourcePorts = string.IsNullOrWhiteSpace(portsRaw) ? Settings.DefaultPorts : portsRaw;
            ports = TargetValidator.ParsePorts(sourcePorts);
            if (ports.Count == 0)
            {
                LastError = "Geçerli port bulunamadı (1-65535).";
                AppendLog(LastError, LogLevel.Fail);
                SyncAllViews();
                return;
            }
            Settings.DefaultPorts = sourcePorts.Trim();
        }

        LastError = string.Empty;
        ActiveTool = tool;
        CurrentTarget = validTarget;
        Stats.Reset();
        _logEntries.Clear();
        _quickForm.RebuildLogFromApp();

        SettingsStore.AddRecentTarget(Settings, validTarget);
        SaveSettingsSafe();
        RefreshQuickPingSubMenu();
        _quickForm.RefreshRecentChips();

        int gen = ++_runGeneration;
        _runCts = new CancellationTokenSource();
        CancellationToken ct = _runCts.Token;
        IsRunning = true;

        AppendLog($"[{ToolLabel(tool)}] {validTarget} başlatılıyor...", LogLevel.Meta);
        UpdateTrayVisuals();
        SyncAllViews();

        _ = Task.Run(async () =>
        {
            try
            {
                switch (tool)
                {
                    case DiagnosticTool.Tracert:
                        await NetworkDiagnosticsEngine.RunTracertAsync(
                            validTarget,
                            maxHops: 30,
                            timeoutMs: 2000,
                            onLine: (line, lvl) => RunOnUi(() =>
                            {
                                if (gen == _runGeneration) AppendLog(line, lvl);
                            }),
                            ct).ConfigureAwait(false);
                        break;

                    case DiagnosticTool.Port:
                        await NetworkDiagnosticsEngine.RunPortScanAsync(
                            validTarget,
                            ports,
                            timeoutMs: 2000,
                            onLine: (line, lvl) => RunOnUi(() =>
                            {
                                if (gen == _runGeneration) AppendLog(line, lvl);
                            }),
                            ct).ConfigureAwait(false);
                        break;

                    case DiagnosticTool.Dns:
                        await NetworkDiagnosticsEngine.RunDnsLookupAsync(
                            validTarget,
                            onLine: (line, lvl) => RunOnUi(() =>
                            {
                                if (gen == _runGeneration) AppendLog(line, lvl);
                            }),
                            ct).ConfigureAwait(false);
                        break;

                    default:
                        await NetworkDiagnosticsEngine.RunPingAsync(
                            validTarget,
                            count: pingCount,
                            timeoutMs: 2000,
                            intervalMs: 1000,
                            onLine: (line, lvl) => RunOnUi(() =>
                            {
                                if (gen == _runGeneration) AppendLog(line, lvl);
                            }),
                            onSample: sample => RunOnUi(() =>
                            {
                                if (gen == _runGeneration) HandlePingSample(sample);
                            }),
                            ct).ConfigureAwait(false);
                        break;
                }
            }
            catch (OperationCanceledException)
            {
                // Expected when user stops or starts a new run
            }
            catch (Exception ex)
            {
                RunOnUi(() =>
                {
                    if (gen == _runGeneration)
                    {
                        LastError = ex.Message;
                        AppendLog($"Hata: {ex.Message}", LogLevel.Fail);
                    }
                });
            }
            finally
            {
                RunOnUi(() =>
                {
                    if (gen == _runGeneration)
                    {
                        FinishDiagnosticRun();
                    }
                });
            }
        });
    }

    public void StopDiagnostic()
    {
        StopDiagnosticInternal(logStopLine: true);
    }

    public void ClearLog()
    {
        _logEntries.Clear();
        _quickForm.RebuildLogFromApp();
    }

    public void CopySummaryAndLog()
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(CurrentTarget))
        {
            sb.Append(Stats.BuildSummaryHeader(CurrentTarget, ActiveTool));
            sb.AppendLine();
        }

        foreach (TrayLogEntry entry in _logEntries)
        {
            string line = Settings.ShowTimestamp && entry.Level != LogLevel.Meta
                ? $"[{entry.Timestamp:HH:mm:ss}] {entry.Text}"
                : entry.Text;
            sb.AppendLine(line);
        }

        try
        {
            Clipboard.SetText(sb.ToString());
        }
        catch
        {
            // Clipboard unavailable
        }
    }

    private void StopDiagnosticInternal(bool logStopLine)
    {
        _runGeneration++;
        CancellationTokenSource? cts = _runCts;
        _runCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { /* ignore */ }
            cts.Dispose();
        }

        if (IsRunning)
        {
            IsRunning = false;
            if (logStopLine)
            {
                AppendLog("İşlem durduruldu.", LogLevel.Meta);
            }
        }

        UpdateTrayVisuals();
        SyncAllViews();
    }

    private void FinishDiagnosticRun()
    {
        CancellationTokenSource? cts = _runCts;
        _runCts = null;
        cts?.Dispose();

        IsRunning = false;
        AppendLog("Tamamlandı.", LogLevel.Meta);
        UpdateTrayVisuals();
        SyncAllViews();
    }

    private void HandlePingSample(PingSample sample)
    {
        WatchAlertKind alert = Stats.RecordSample(sample);
        UpdateTrayVisuals();
        SyncAllViews();

        if (!Settings.NotifyEnabled)
        {
            return;
        }

        if (alert == WatchAlertKind.Down)
        {
            _trayIcon.ShowBalloonTip(
                5000,
                "Pinger — Kesinti Uyarısı",
                $"{CurrentTarget} yanıt vermiyor (3+ ardışık timeout).",
                ToolTipIcon.Warning);
        }
        else if (alert == WatchAlertKind.Recovered)
        {
            _trayIcon.ShowBalloonTip(
                5000,
                "Pinger — Bağlantı Geri Döndü",
                $"{CurrentTarget} tekrar cevap vermeye başladı.",
                ToolTipIcon.Info);
        }
    }

    private void AppendLog(string text, LogLevel level)
    {
        var entry = new TrayLogEntry(text, level, DateTimeOffset.Now);
        if (_logEntries.Count >= MaxStoredLogEntries)
        {
            _logEntries.RemoveRange(0, _logEntries.Count - MaxStoredLogEntries + 1);
            _logEntries.Add(entry);
            _quickForm.RebuildLogFromApp();
        }
        else
        {
            _logEntries.Add(entry);
            _quickForm.AppendLogEntry(entry);
        }
    }

    private void SyncAllViews()
    {
        _quickForm.SyncMetricsAndStatus();
        _miniForm.SyncFromApp();
    }

    private void UpdateTrayVisuals()
    {
        PingStatsSnapshot snap = Stats.GetSnapshot();
        TrayVisualState nextState = TrayIconRenderer.ClassifySample(IsRunning, snap.LastSample);

        if (nextState != _currentTrayState)
        {
            _currentTrayState = nextState;
            Icon nextIcon = TrayIconRenderer.CreateTrayIcon(nextState);
            Icon? oldIcon = _currentTrayIcon;
            _trayIcon.Icon = nextIcon;
            _currentTrayIcon = nextIcon;
            oldIcon?.Dispose();
        }

        string tooltip;
        if (IsRunning && ActiveTool == DiagnosticTool.Ping)
        {
            string rttPart = snap.LastSample is null
                ? "..."
                : snap.LastSample.Ok && snap.LastSample.RttMs.HasValue
                    ? $"{snap.LastSample.RttMs.Value}ms"
                    : "Timeout";
            tooltip = $"Pinger: {CurrentTarget} | {rttPart} (Kayıp %{snap.LossPercent})";
        }
        else if (IsRunning)
        {
            tooltip = $"Pinger: {ToolLabel(ActiveTool)} → {CurrentTarget}";
        }
        else if (snap.LastSample is not null && !string.IsNullOrWhiteSpace(CurrentTarget))
        {
            string lastPart = snap.LastSample.Ok && snap.LastSample.RttMs.HasValue
                ? $"{snap.LastSample.RttMs.Value}ms"
                : "Timeout";
            tooltip = $"Pinger: {CurrentTarget} (Son: {lastPart})";
        }
        else
        {
            tooltip = "Pinger — Hazır (Ctrl+Alt+P)";
        }

        _trayIcon.Text = ClampTooltip(tooltip);
    }

    private void RefreshContextMenuState()
    {
        PingStatsSnapshot snap = Stats.GetSnapshot();
        if (IsRunning)
        {
            string detail = snap.LastSample is { Ok: true, RttMs: not null }
                ? $"{snap.LastSample.RttMs.Value}ms"
                : snap.LastSample is { Ok: false }
                    ? "Timeout"
                    : "Çalışıyor";
            _statusMenuItem.Text = $"{ToolLabel(ActiveTool)}: {CurrentTarget} ({detail})";
        }
        else
        {
            _statusMenuItem.Text = string.IsNullOrWhiteSpace(CurrentTarget)
                ? "Pinger — Hazır"
                : $"Son Hedef: {CurrentTarget}";
        }

        _stopMenuItem.Visible = IsRunning;
        _miniToggleMenuItem.Checked = Settings.MiniMode;
        _autostartMenuItem.Checked = AutostartHelper.IsEnabled();
        RefreshQuickPingSubMenu();
    }

    private void RefreshQuickPingSubMenu()
    {
        _quickPingSubMenu.DropDownItems.Clear();

        var targets = new List<string>(Settings.RecentTargets);
        foreach (string fallback in new[] { "8.8.8.8", "1.1.1.1", "google.com" })
        {
            if (!targets.Contains(fallback, StringComparer.OrdinalIgnoreCase))
            {
                targets.Add(fallback);
            }
        }

        foreach (string target in targets.Take(8))
        {
            string captured = target;
            _quickPingSubMenu.DropDownItems.Add(captured, null, (_, _) =>
            {
                StartDiagnostic(captured, DiagnosticTool.Ping, Settings.PingCount, null);
                ShowPrimaryUi();
            });
        }
    }

    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;

        // Prevent Deactivate-then-Click bounce when clicking tray icon to close an open flyout
        if ((DateTime.UtcNow - _quickForm.LastHiddenAtUtc).TotalMilliseconds < 260)
        {
            return;
        }

        TogglePrimaryUi();
    }

    private void TogglePrimaryUi()
    {
        if (Settings.MiniMode)
        {
            if (_miniForm.Visible)
            {
                _miniForm.Hide();
            }
            else
            {
                _miniForm.ShowAnchored();
            }
            return;
        }

        if (_quickForm.Visible)
        {
            _quickForm.HideFlyout();
        }
        else
        {
            _quickForm.ShowAtBottomRight(openSetupTab: false);
        }
    }

    private void ShowPrimaryUi()
    {
        if (Settings.MiniMode)
        {
            _miniForm.ShowAnchored();
        }
        else
        {
            _quickForm.ShowAtBottomRight(openSetupTab: false);
        }
    }

    private void ShowFlyout(bool openSetupTab)
    {
        _quickForm.ShowAtBottomRight(openSetupTab);
    }

    private void ToggleMiniMode()
    {
        if (Settings.MiniMode)
        {
            ExpandFromMiniWidget(openSetupTab: false);
        }
        else
        {
            SwitchToMiniWidget();
        }
    }

    private void OnToggleAutostart(object? sender, EventArgs e)
    {
        bool wanted = !AutostartHelper.IsEnabled();
        bool actual = AutostartHelper.SetEnabled(wanted);
        _autostartMenuItem.Checked = actual;
    }

    private void SaveSettingsSafe()
    {
        try
        {
            _settingsStore.Save(Settings);
        }
        catch
        {
            // Ignore transient disk write failures
        }
    }

    private void RunOnUi(Action action)
    {
        if (_marshalControl.IsDisposed || !_marshalControl.IsHandleCreated)
        {
            return;
        }
        try
        {
            if (_marshalControl.InvokeRequired)
            {
                _marshalControl.BeginInvoke(action);
            }
            else
            {
                action();
            }
        }
        catch
        {
            // Ignore if message loop is tearing down
        }
    }

    private void ExitApplication()
    {
        StopDiagnosticInternal(logStopLine: false);
        _trayIcon.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopDiagnosticInternal(logStopLine: false);
            _showWaitRegistration?.Unregister(null);
            _hotkeyWindow.Dispose();
            _quickForm.Dispose();
            _miniForm.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _currentTrayIcon?.Dispose();
            _trayMenu.Dispose();
            _marshalControl.Dispose();
        }
        base.Dispose(disposing);
    }

    private static string ClampTooltip(string text) =>
        text.Length <= 63 ? text : text[..63];

    private static string ToolLabel(DiagnosticTool tool) => tool switch
    {
        DiagnosticTool.Ping => "Ping",
        DiagnosticTool.Tracert => "Tracert",
        DiagnosticTool.Port => "Port",
        DiagnosticTool.Dns => "DNS",
        _ => "Pinger"
    };
}
