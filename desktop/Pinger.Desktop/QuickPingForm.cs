using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using Pinger.Core;

namespace Pinger.Desktop;

internal sealed class QuickPingForm : Form
{
    private const int BasicWidth = 368;
    private const int BasicHeight = 340;
    private const int AdvWidth = 456;
    private const int AdvHeight = 600;
    private const int MaxRichLogChars = 32000;

    private static readonly string[] SeedTargets = ["8.8.8.8", "1.1.1.1", "google.com"];

    private readonly TrayAppContext _app;
    private readonly ToolTip _toolTip;

    // Header
    private readonly Panel _headerPanel;
    private readonly Panel _dotPanel;
    private readonly Label _lblTitle;
    private readonly Label _lblBadge;
    private readonly Label _lblStatus;
    private readonly Button _btnMode;
    private readonly Button _btnHeaderSetup;
    private readonly Button _btnNotify;
    private readonly Button _btnPinMini;
    private readonly Button _btnHide;

    // Advanced tab bar
    private readonly TableLayoutPanel _tabsBar;
    private readonly Button _tabPing;
    private readonly Button _tabTracert;
    private readonly Button _tabPort;
    private readonly Button _tabDns;
    private readonly Button _tabSetup;

    // Diagnostic container
    private readonly Panel _diagContainer;
    private readonly Panel _inputRow;
    private readonly TextBox _txtTarget;
    private readonly Panel _txtTargetWrap;
    private readonly Button _btnRun;
    private readonly Button _btnStop;

    private readonly Panel _optionsRow;
    private readonly FlowLayoutPanel _pingOptsPanel;
    private readonly Button _pillContinuous;
    private readonly Button _pill4;
    private readonly Button _pill10;
    private readonly Panel _portOptsPanel;
    private readonly TextBox _txtPorts;
    private readonly Panel _txtPortsWrap;
    private readonly Label _lblHintOpt;

    private readonly FlowLayoutPanel _recentFlow;

    // Basic inline stats + sparkline
    private readonly Panel _basicChartCard;
    private readonly Label _lblBasicSummary;
    private readonly SparklineControl _basicSparkline;

    // Advanced 4-stat grid + sparkline card + log toolbar
    private readonly TableLayoutPanel _advStatsGrid;
    private readonly Label _statLossVal;
    private readonly Label _statLastVal;
    private readonly Label _statAvgVal;
    private readonly Label _statMinMaxVal;

    private readonly Panel _advChartCard;
    private readonly SparklineControl _advSparkline;

    private readonly Panel _logBar;
    private readonly Button _btnTimestamp;
    private readonly Button _btnCopy;
    private readonly Button _btnClear;

    private readonly Panel _logWrap;
    private readonly RichTextBox _rtbLog;

    // Setup tab panel
    private readonly SetupPanelControl _setupPanel;

    private Color _dotColor = Theme.Muted;
    private bool _setupTabSelected;
    private bool _suppressAutoHide;
    private bool _isModalOpen;

    public DateTime LastHiddenAtUtc { get; private set; } = DateTime.MinValue;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
            return cp;
        }
    }

    public QuickPingForm(TrayAppContext app)
    {
        _app = app;
        _toolTip = new ToolTip { InitialDelay = 300, ReshowDelay = 120 };

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Padding = new Padding(12);
        KeyPreview = true;
        Size = new Size(LogicalToDeviceUnits(BasicWidth), LogicalToDeviceUnits(BasicHeight));

        // 1. Header
        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = Theme.Bg
        };
        Theme.EnableDragMove(_headerPanel, this);

        var headerLeftFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Left,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 4, 0, 0)
        };
        Theme.EnableDragMove(headerLeftFlow, this);

        _dotPanel = new Panel
        {
            Size = new Size(10, 10),
            Margin = new Padding(0, 6, 6, 0),
            BackColor = Theme.Bg
        };
        _dotPanel.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(_dotColor);
            e.Graphics.FillEllipse(b, 0, 0, 9, 9);
        };

        _lblTitle = new Label
        {
            Text = "Pinger",
            Font = Theme.UiFont(11f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 0, 6, 0)
        };
        Theme.EnableDragMove(_lblTitle, this);

        _lblBadge = new Label
        {
            Text = "v2.1",
            Font = Theme.UiFont(7.5f, FontStyle.Bold),
            ForeColor = Theme.Info,
            BackColor = Color.FromArgb(20, 44, 78),
            Padding = new Padding(5, 2, 5, 2),
            AutoSize = true,
            Margin = new Padding(0, 2, 4, 0)
        };
        Theme.EnableDragMove(_lblBadge, this);

        headerLeftFlow.Controls.Add(_dotPanel);
        headerLeftFlow.Controls.Add(_lblTitle);
        headerLeftFlow.Controls.Add(_lblBadge);

        _lblStatus = new Label
        {
            Text = "Hazır",
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Margin = new Padding(0, 4, 4, 0)
        };

        var headerRightFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 2, 0, 0)
        };

        _btnMode = new Button
        {
            Text = "Advanced",
            Height = 25,
            AutoSize = true,
            Padding = new Padding(6, 0, 6, 0),
            Font = Theme.UiFont(8f, FontStyle.Bold),
            Margin = new Padding(4, 0, 0, 0)
        };
        Theme.StyleButton(_btnMode);
        _btnMode.Click += (_, _) =>
        {
            _setupTabSelected = false;
            _app.ToggleUiMode();
        };

        _btnHeaderSetup = new Button
        {
            Text = "🧩",
            Width = 28,
            Height = 25,
            Font = Theme.UiFont(8.5f),
            Margin = new Padding(4, 0, 0, 0)
        };
        Theme.StyleButton(_btnHeaderSetup);
        _btnHeaderSetup.Click += (_, _) => OpenSetupView();

        _btnNotify = new Button
        {
            Text = "🔔",
            Width = 28,
            Height = 25,
            Font = Theme.UiFont(8.5f),
            Margin = new Padding(4, 0, 0, 0)
        };
        Theme.StyleButton(_btnNotify);
        _btnNotify.Click += (_, _) => _app.SetNotifyEnabled(!_app.Settings.NotifyEnabled);

        _btnPinMini = new Button
        {
            Text = "📌",
            Width = 28,
            Height = 25,
            Font = Theme.UiFont(8.5f),
            Margin = new Padding(4, 0, 0, 0)
        };
        Theme.StyleButton(_btnPinMini);
        _btnPinMini.Click += (_, _) => _app.SwitchToMiniWidget();

        _btnHide = new Button
        {
            Text = "✕",
            Width = 26,
            Height = 25,
            Font = Theme.UiFont(8f, FontStyle.Bold),
            Margin = new Padding(4, 0, 0, 0)
        };
        Theme.StyleButton(_btnHide);
        _btnHide.Click += (_, _) => HideFlyout();

        headerRightFlow.Controls.Add(_lblStatus);
        headerRightFlow.Controls.Add(_btnMode);
        headerRightFlow.Controls.Add(_btnHeaderSetup);
        headerRightFlow.Controls.Add(_btnNotify);
        headerRightFlow.Controls.Add(_btnPinMini);
        headerRightFlow.Controls.Add(_btnHide);

        _headerPanel.Controls.Add(headerLeftFlow);
        _headerPanel.Controls.Add(headerRightFlow);

        // 2. Advanced 5-tab bar
        _tabsBar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            ColumnCount = 5,
            BackColor = Theme.Panel,
            Padding = new Padding(3),
            Margin = new Padding(0, 6, 0, 6)
        };
        _tabsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
        _tabsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 19f));
        _tabsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17f));
        _tabsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 17f));
        _tabsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 29f));
        _tabsBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _tabsBar.Width - 1, _tabsBar.Height - 1);
        };

        _tabPing = CreateTabButton("Ping", () => SelectToolTab(DiagnosticTool.Ping));
        _tabTracert = CreateTabButton("Tracert", () => SelectToolTab(DiagnosticTool.Tracert));
        _tabPort = CreateTabButton("Port", () => SelectToolTab(DiagnosticTool.Port));
        _tabDns = CreateTabButton("DNS", () => SelectToolTab(DiagnosticTool.Dns));
        _tabSetup = CreateTabButton("🧩 Eklenti Kur", () => OpenSetupView());

        _tabsBar.Controls.Add(_tabPing, 0, 0);
        _tabsBar.Controls.Add(_tabTracert, 1, 0);
        _tabsBar.Controls.Add(_tabPort, 2, 0);
        _tabsBar.Controls.Add(_tabDns, 3, 0);
        _tabsBar.Controls.Add(_tabSetup, 4, 0);

        // 3. Setup Panel (shown when Eklenti Kur tab is active)
        _setupPanel = new SetupPanelControl(_app.Installer)
        {
            Dock = DockStyle.Fill,
            Visible = false
        };
        _setupPanel.StatusChanged += () =>
        {
            _app.RefreshExtensionReadyStatus();
            UpdateHeaderBadges();
        };
        _setupPanel.BeforeModalDialog += () => _isModalOpen = true;
        _setupPanel.AfterModalDialog += () => _isModalOpen = false;

        // 4. Diagnostic Container
        _diagContainer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 6, 0, 0)
        };

        // 4a. Input Row
        _inputRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = Theme.Bg
        };

        _txtTarget = new TextBox
        {
            Font = Theme.MonoFont(10f),
            PlaceholderText = "8.8.8.8 veya google.com"
        };
        _txtTarget.KeyDown += OnTargetKeyDown;
        _txtTargetWrap = Theme.CreateDarkInputWrapper(_txtTarget, 32);
        _txtTargetWrap.Dock = DockStyle.Fill;

        var runBtnHost = new Panel
        {
            Dock = DockStyle.Right,
            Width = 148,
            BackColor = Theme.Bg
        };

        _btnRun = new Button
        {
            Text = "Pingle",
            Width = 72,
            Height = 32,
            Location = new Point(6, 0),
            Font = Theme.UiFont(9f, FontStyle.Bold)
        };
        Theme.StyleButton(_btnRun, primary: true);
        _btnRun.Click += (_, _) => OnRunClicked();

        _btnStop = new Button
        {
            Text = "Durdur",
            Width = 66,
            Height = 32,
            Location = new Point(82, 0),
            Font = Theme.UiFont(9f, FontStyle.Bold),
            Enabled = false
        };
        Theme.StyleButton(_btnStop, danger: true);
        _btnStop.Click += (_, _) => _app.StopDiagnostic();

        runBtnHost.Controls.Add(_btnRun);
        runBtnHost.Controls.Add(_btnStop);
        _inputRow.Controls.Add(_txtTargetWrap);
        _inputRow.Controls.Add(runBtnHost);

        // 4b. Tool Options Row (Advanced)
        _optionsRow = new Panel
        {
            Dock = DockStyle.Top,
            Height = 32,
            Padding = new Padding(0, 6, 0, 0),
            BackColor = Theme.Bg
        };

        _pingOptsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            BackColor = Theme.Bg
        };
        _pillContinuous = CreateCountPill("Sürekli (-t)", 0);
        _pill4 = CreateCountPill("4 Paket", 4);
        _pill10 = CreateCountPill("10 Paket", 10);
        _pingOptsPanel.Controls.Add(_pillContinuous);
        _pingOptsPanel.Controls.Add(_pill4);
        _pingOptsPanel.Controls.Add(_pill10);

        _portOptsPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Bg,
            Visible = false
        };
        var lblPorts = new Label
        {
            Text = "Portlar:",
            Dock = DockStyle.Left,
            Width = 52,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Theme.UiFont(8.5f),
            ForeColor = Theme.Muted
        };
        _txtPorts = new TextBox
        {
            Font = Theme.MonoFont(8.5f),
            Text = _app.Settings.DefaultPorts,
            PlaceholderText = "80,443,22,3389,8080"
        };
        _txtPorts.Leave += (_, _) => _app.SetDefaultPorts(_txtPorts.Text);
        _txtPortsWrap = Theme.CreateDarkInputWrapper(_txtPorts, 24);
        _txtPortsWrap.Dock = DockStyle.Fill;
        _portOptsPanel.Controls.Add(_txtPortsWrap);
        _portOptsPanel.Controls.Add(lblPorts);

        _lblHintOpt = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = Theme.UiFont(8.5f),
            ForeColor = Theme.Muted,
            Visible = false
        };

        _optionsRow.Controls.Add(_pingOptsPanel);
        _optionsRow.Controls.Add(_portOptsPanel);
        _optionsRow.Controls.Add(_lblHintOpt);

        // 4c. Recent Chips Row
        _recentFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 30,
            Padding = new Padding(0, 5, 0, 2),
            WrapContents = false,
            AutoScroll = false,
            BackColor = Theme.Bg
        };

        // 4d. Basic Chart + Inline Summary Card
        _basicChartCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = Theme.Panel,
            Padding = new Padding(8, 6, 8, 6)
        };
        _basicChartCard.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _basicChartCard.Width - 1, _basicChartCard.Height - 1);
        };

        _lblBasicSummary = new Label
        {
            Dock = DockStyle.Top,
            Height = 18,
            Text = "Son: -   •   Ort: -   •   Kayıp: 0 / %0",
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            ForeColor = Theme.Muted
        };
        _basicSparkline = new SparklineControl
        {
            Dock = DockStyle.Fill
        };
        _basicChartCard.Controls.Add(_basicSparkline);
        _basicChartCard.Controls.Add(_lblBasicSummary);

        // 4e. Advanced 4-stat Grid
        _advStatsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 52,
            ColumnCount = 4,
            BackColor = Theme.Bg,
            Padding = new Padding(0, 4, 0, 4)
        };
        for (int i = 0; i < 4; i++)
        {
            _advStatsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        }

        _statLossVal = AddStatCard(_advStatsGrid, 0, "Gönderilen / Kayıp", "0 / %0", hasRightGap: true);
        _statLastVal = AddStatCard(_advStatsGrid, 1, "Anlık", "-", hasRightGap: true);
        _statAvgVal = AddStatCard(_advStatsGrid, 2, "Ortalama", "-", hasRightGap: true);
        _statMinMaxVal = AddStatCard(_advStatsGrid, 3, "Min / Maks", "-", hasRightGap: false);

        // 4f. Advanced Sparkline Card
        _advChartCard = new Panel
        {
            Dock = DockStyle.Top,
            Height = 86,
            BackColor = Theme.Panel,
            Padding = new Padding(8, 6, 8, 6)
        };
        _advChartCard.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _advChartCard.Width - 1, _advChartCard.Height - 1);
        };

        var advChartHead = new Panel
        {
            Dock = DockStyle.Top,
            Height = 18,
            BackColor = Theme.Panel
        };
        var lblChartTitle = new Label
        {
            Text = "Canlı Gecikme (son 30 paket)",
            Dock = DockStyle.Left,
            AutoSize = true,
            Font = Theme.UiFont(8f),
            ForeColor = Theme.Muted
        };
        var lblLegend = new Label
        {
            Text = "■ <50ms   ■ 50-150ms   ■ Timeout",
            Dock = DockStyle.Right,
            AutoSize = true,
            Font = Theme.UiFont(8f),
            ForeColor = Theme.Muted
        };
        advChartHead.Controls.Add(lblChartTitle);
        advChartHead.Controls.Add(lblLegend);

        _advSparkline = new SparklineControl
        {
            Dock = DockStyle.Fill
        };
        _advChartCard.Controls.Add(_advSparkline);
        _advChartCard.Controls.Add(advChartHead);

        // 4g. Advanced Log Toolbar
        _logBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(0, 5, 0, 2),
            BackColor = Theme.Bg
        };
        var lblLogTitle = new Label
        {
            Text = "Çıktı",
            Dock = DockStyle.Left,
            AutoSize = true,
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            ForeColor = Theme.Muted,
            Padding = new Padding(0, 3, 0, 0)
        };
        var logToolsFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            BackColor = Theme.Bg
        };

        _btnTimestamp = CreateMiniToolButton("🕒 Saat", () => _app.SetShowTimestamp(!_app.Settings.ShowTimestamp));
        _btnCopy = CreateMiniToolButton("📋 Kopyala", () => { });
        _btnCopy.Click += (_, _) =>
        {
            _app.CopySummaryAndLog();
            _btnCopy.Text = "✓ Kopyalandı";
            var resetTimer = new System.Windows.Forms.Timer { Interval = 1300 };
            resetTimer.Tick += (_, _) =>
            {
                resetTimer.Stop();
                resetTimer.Dispose();
                if (!IsDisposed) _btnCopy.Text = "📋 Kopyala";
            };
            resetTimer.Start();
        };
        _btnClear = CreateMiniToolButton("🧹 Temizle", () => _app.ClearLog());

        logToolsFlow.Controls.Add(_btnTimestamp);
        logToolsFlow.Controls.Add(_btnCopy);
        logToolsFlow.Controls.Add(_btnClear);
        _logBar.Controls.Add(lblLogTitle);
        _logBar.Controls.Add(logToolsFlow);

        // 4h. Log Output Box
        _logWrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.LogBg,
            Padding = new Padding(8, 6, 8, 6)
        };
        _logWrap.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, _logWrap.Width - 1, _logWrap.Height - 1);
        };

        _rtbLog = new RichTextBox
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.LogBg,
            ForeColor = Theme.LogText,
            Font = Theme.MonoFont(8.5f),
            BorderStyle = BorderStyle.None,
            ReadOnly = true,
            DetectUrls = false,
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.Vertical
        };
        _logWrap.Controls.Add(_rtbLog);

        Panel logSpacer = new() { Dock = DockStyle.Top, Height = 6, BackColor = Theme.Bg };

        // Add bottom-most Dock=Fill first, then Top controls in reverse display order
        _diagContainer.Controls.Add(_logWrap);
        _diagContainer.Controls.Add(logSpacer);
        _diagContainer.Controls.Add(_logBar);
        _diagContainer.Controls.Add(_advChartCard);
        _diagContainer.Controls.Add(_advStatsGrid);
        _diagContainer.Controls.Add(_basicChartCard);
        _diagContainer.Controls.Add(_recentFlow);
        _diagContainer.Controls.Add(_optionsRow);
        _diagContainer.Controls.Add(_inputRow);

        Controls.Add(_diagContainer);
        Controls.Add(_setupPanel);
        Controls.Add(_tabsBar);
        Controls.Add(_headerPanel);

        _toolTip.SetToolTip(_btnMode, "Basic / Advanced görünüm geçişi");
        _toolTip.SetToolTip(_btnHeaderSetup, "Tarayıcı eklentisi ve Native Host kurulumu");
        _toolTip.SetToolTip(_btnNotify, "Durum değişikliği bildirimi (aktif / offline)");
        _toolTip.SetToolTip(_btnPinMini, "Sağ altta sabitlenebilir mini çubuğa geç");
        _toolTip.SetToolTip(_btnHide, "Sistem tepsisine gizle (Esc)");

        ApplyModeAndSyncAll();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyWindowChrome(Handle, smallRound: false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!Visible || _suppressAutoHide || _isModalOpen)
        {
            return;
        }
        HideFlyout();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideFlyout();
            return;
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    public void ShowAtBottomRight(bool openSetupTab = false)
    {
        if (openSetupTab)
        {
            _setupTabSelected = true;
            if (_app.Settings.UiMode != "advanced")
            {
                _app.SetUiModeSilently("advanced");
            }
        }

        _suppressAutoHide = true;
        try
        {
            ApplyModeAndSyncAll();
            PositionBottomRight();

            if (!Visible)
            {
                Show();
            }

            NativeMethods.SetForegroundWindow(Handle);
            Activate();

            if (!_setupTabSelected)
            {
                _txtTarget.Focus();
                _txtTarget.SelectAll();
            }
        }
        finally
        {
            _suppressAutoHide = false;
        }
    }

    public void HideFlyout()
    {
        LastHiddenAtUtc = DateTime.UtcNow;
        if (Visible)
        {
            Hide();
        }
    }

    public void ApplyModeAndSyncAll()
    {
        if (IsDisposed) return;

        bool isBasic = _app.Settings.UiMode != "advanced" && !_setupTabSelected;
        Size targetSize = isBasic
            ? new Size(LogicalToDeviceUnits(BasicWidth), LogicalToDeviceUnits(BasicHeight))
            : new Size(LogicalToDeviceUnits(AdvWidth), LogicalToDeviceUnits(AdvHeight));

        _suppressAutoHide = true;
        try
        {
            if (Size != targetSize)
            {
                Size = targetSize;
                if (Visible)
                {
                    PositionBottomRight();
                }
            }

            _lblBadge.Visible = !isBasic;
            _btnNotify.Visible = !isBasic;
            _btnHeaderSetup.Visible = isBasic;
            _tabsBar.Visible = !isBasic;

            _btnMode.Text = isBasic ? "Advanced" : "Basic";
            _setupPanel.Visible = !isBasic && _setupTabSelected;
            _diagContainer.Visible = !_setupPanel.Visible;

            if (_setupPanel.Visible)
            {
                _setupPanel.RefreshStatus();
            }

            _optionsRow.Visible = !isBasic;
            _basicChartCard.Visible = isBasic;
            _advStatsGrid.Visible = !isBasic;
            _advChartCard.Visible = !isBasic;
            _logBar.Visible = !isBasic;

            UpdateInputButtonsLayout(isBasic);
            UpdateToolTabsAndOptions();
            UpdateHeaderBadges();
            RefreshRecentChips();
            SyncMetricsAndStatus();
            RebuildLogFromApp();
        }
        finally
        {
            _suppressAutoHide = false;
        }
    }

    public void SyncMetricsAndStatus()
    {
        if (IsDisposed) return;

        bool running = _app.IsRunning;
        PingStatsSnapshot snap = _app.Stats.GetSnapshot();
        bool isBasic = _app.Settings.UiMode != "advanced" && !_setupTabSelected;

        // Running state controls
        _btnRun.Enabled = !running;
        _btnStop.Enabled = running;
        _tabPing.Enabled = !running;
        _tabTracert.Enabled = !running;
        _tabPort.Enabled = !running;
        _tabDns.Enabled = !running;

        if (!_txtTarget.Focused && !string.IsNullOrWhiteSpace(_app.CurrentTarget))
        {
            _txtTarget.Text = _app.CurrentTarget;
        }

        // Status label & dot
        if (running)
        {
            _dotColor = snap.LastSample is { Ok: false } ? Theme.Warn : Theme.Ok;
            _lblStatus.Text = "Çalışıyor";
            _lblStatus.ForeColor = _dotColor;
        }
        else if (!string.IsNullOrEmpty(_app.LastError))
        {
            _dotColor = Theme.Bad;
            _lblStatus.Text = "Hata";
            _lblStatus.ForeColor = Theme.Bad;
        }
        else
        {
            _dotColor = Theme.Muted;
            _lblStatus.Text = "Hazır";
            _lblStatus.ForeColor = Theme.Muted;
        }
        _dotPanel.Invalidate();

        // Sparklines
        _basicSparkline.SetSamples(snap.Samples);
        _advSparkline.SetSamples(snap.Samples);

        // Stats values
        string lastStr;
        Color lastColor;
        if (snap.LastSample is null)
        {
            lastStr = "-";
            lastColor = Theme.Text;
        }
        else if (!snap.LastSample.Ok || !snap.LastSample.RttMs.HasValue)
        {
            lastStr = "Timeout";
            lastColor = Theme.Bad;
        }
        else
        {
            int rtt = snap.LastSample.RttMs.Value;
            lastStr = $"{rtt} ms";
            lastColor = rtt < 50 ? Theme.Ok : rtt <= 150 ? Theme.Warn : Theme.Bad;
        }

        string avgStr = snap.AvgRtt.HasValue ? $"{snap.AvgRtt.Value} ms" : "-";
        string minMaxStr = snap.MinRtt.HasValue && snap.MaxRtt.HasValue
            ? $"{snap.MinRtt.Value} / {snap.MaxRtt.Value}"
            : "-";
        Color lossColor = snap.LossPercent > 20 ? Theme.Bad
            : snap.LossPercent > 0 ? Theme.Warn
            : snap.Sent > 0 ? Theme.Ok
            : Theme.Text;

        _statLossVal.Text = $"{snap.Sent} / %{snap.LossPercent}";
        _statLossVal.ForeColor = lossColor;
        _statLastVal.Text = lastStr;
        _statLastVal.ForeColor = lastColor;
        _statAvgVal.Text = avgStr;
        _statMinMaxVal.Text = minMaxStr;

        _lblBasicSummary.Text = isBasic
            ? $"Son: {lastStr}   •   Ort: {avgStr}   •   Kayıp: {snap.Sent} / %{snap.LossPercent}"
            : _lblBasicSummary.Text;
        _lblBasicSummary.ForeColor = snap.LastSample is null ? Theme.Muted : lastColor;
    }

    public void AppendLogEntry(TrayLogEntry entry)
    {
        if (IsDisposed) return;
        AppendFormattedLine(entry);
    }

    public void RebuildLogFromApp()
    {
        if (IsDisposed) return;
        _rtbLog.Clear();
        IReadOnlyList<TrayLogEntry> entries = _app.LogEntries;
        foreach (TrayLogEntry entry in entries)
        {
            AppendFormattedLine(entry);
        }
    }

    public void RefreshRecentChips()
    {
        if (IsDisposed) return;

        _recentFlow.SuspendLayout();
        _recentFlow.Controls.Clear();

        List<string> chips = _app.Settings.RecentTargets.Count > 0
            ? _app.Settings.RecentTargets.Take(5).ToList()
            : [.. SeedTargets];

        foreach (string target in chips)
        {
            var chip = new Button
            {
                Text = target,
                AutoSize = true,
                Height = 22,
                Padding = new Padding(6, 0, 6, 0),
                Margin = new Padding(0, 0, 5, 0),
                Font = Theme.MonoFont(8f)
            };
            Theme.StyleButton(chip);
            chip.Click += (_, _) =>
            {
                if (_app.IsRunning) return;
                _txtTarget.Text = target;
                StartCurrentTool();
            };
            _recentFlow.Controls.Add(chip);
        }

        _recentFlow.ResumeLayout();
    }

    private void PositionBottomRight()
    {
        Rectangle wa = (Screen.PrimaryScreen ?? Screen.FromPoint(Cursor.Position)).WorkingArea;
        int margin = LogicalToDeviceUnits(12);
        int minPad = LogicalToDeviceUnits(8);
        int x = Math.Max(wa.Left + minPad, wa.Right - Width - margin);
        int y = Math.Max(wa.Top + minPad, wa.Bottom - Height - margin);
        Location = new Point(x, y);
    }

    private void UpdateInputButtonsLayout(bool isBasic)
    {
        _btnRun.Text = isBasic ? "Pingle" : "Başlat";
        _btnStop.Visible = true;
    }

    private void UpdateToolTabsAndOptions()
    {
        DiagnosticTool active = _app.ActiveTool;
        _lblTitle.Text = _setupTabSelected
            ? "Eklenti Kur"
            : active switch
            {
                DiagnosticTool.Tracert => "Tracert",
                DiagnosticTool.Port => "Port Test",
                DiagnosticTool.Dns => "DNS Lookup",
                _ => "Pinger"
            };

        Theme.StyleButton(_tabPing, primary: !_setupTabSelected && active == DiagnosticTool.Ping);
        Theme.StyleButton(_tabTracert, primary: !_setupTabSelected && active == DiagnosticTool.Tracert);
        Theme.StyleButton(_tabPort, primary: !_setupTabSelected && active == DiagnosticTool.Port);
        Theme.StyleButton(_tabDns, primary: !_setupTabSelected && active == DiagnosticTool.Dns);
        Theme.StyleButton(_tabSetup, primary: _setupTabSelected);

        _pingOptsPanel.Visible = active == DiagnosticTool.Ping;
        _portOptsPanel.Visible = active == DiagnosticTool.Port;
        _lblHintOpt.Visible = active is DiagnosticTool.Tracert or DiagnosticTool.Dns;

        if (active == DiagnosticTool.Tracert)
        {
            _lblHintOpt.Text = "Hedefe giden yönlendirici adımlarını (maks. 30 hop) gösterir.";
        }
        else if (active == DiagnosticTool.Dns)
        {
            _lblHintOpt.Text = "IPv4 / IPv6 adreslerini veya IP için Reverse PTR kaydını çözer.";
        }

        int cnt = _app.Settings.PingCount;
        Theme.StyleButton(_pillContinuous, active: cnt == 0);
        Theme.StyleButton(_pill4, active: cnt == 4);
        Theme.StyleButton(_pill10, active: cnt == 10);

        Theme.StyleButton(_btnNotify, active: _app.Settings.NotifyEnabled);
        Theme.StyleButton(_btnTimestamp, active: _app.Settings.ShowTimestamp);
    }

    private void UpdateHeaderBadges()
    {
        if (_app.IsExtensionReady)
        {
            Theme.StyleButton(_btnHeaderSetup, active: true);
            _toolTip.SetToolTip(_btnHeaderSetup, "Eklenti ve Native Host hazır (Yönet)");
        }
        else
        {
            Theme.StyleButton(_btnHeaderSetup);
            _btnHeaderSetup.FlatAppearance.BorderColor = Theme.Warn;
            _btnHeaderSetup.ForeColor = Theme.Warn;
            _toolTip.SetToolTip(_btnHeaderSetup, "Tarayıcı eklentisini kur (tıkla)");
        }
    }

    private void OpenSetupView()
    {
        _setupTabSelected = true;
        if (_app.Settings.UiMode != "advanced")
        {
            _app.SetUiModeSilently("advanced");
        }
        ApplyModeAndSyncAll();
    }

    private void SelectToolTab(DiagnosticTool tool)
    {
        if (_app.IsRunning) return;
        _setupTabSelected = false;
        _app.SetActiveTool(tool);
        ApplyModeAndSyncAll();
    }

    private void OnRunClicked()
    {
        if (_app.IsRunning) return;
        StartCurrentTool();
    }

    private void StartCurrentTool()
    {
        string raw = _txtTarget.Text.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            _lblStatus.Text = "IP/Host gir";
            _lblStatus.ForeColor = Theme.Bad;
            _txtTarget.Focus();
            return;
        }

        DiagnosticTool tool = _app.Settings.UiMode == "advanced"
            ? _app.ActiveTool
            : DiagnosticTool.Ping;
        _app.StartDiagnostic(raw, tool, _app.Settings.PingCount, _txtPorts.Text);
    }

    private void OnTargetKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            if (_app.IsRunning)
            {
                _app.StopDiagnostic();
            }
            StartCurrentTool();
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            HideFlyout();
        }
    }

    private void AppendFormattedLine(TrayLogEntry entry)
    {
        if (_rtbLog.TextLength > MaxRichLogChars)
        {
            _rtbLog.Select(0, _rtbLog.TextLength / 3);
            _rtbLog.SelectedText = string.Empty;
        }

        string text = _app.Settings.ShowTimestamp && entry.Level != LogLevel.Meta
            ? $"[{entry.Timestamp:HH:mm:ss}] {entry.Text}"
            : entry.Text;
        if (!text.EndsWith('\n'))
        {
            text += Environment.NewLine;
        }

        _rtbLog.SelectionStart = _rtbLog.TextLength;
        _rtbLog.SelectionLength = 0;
        _rtbLog.SelectionColor = Theme.ColorForLogLevel(entry.Level);
        _rtbLog.AppendText(text);
        _rtbLog.SelectionColor = _rtbLog.ForeColor;
        _rtbLog.SelectionStart = _rtbLog.TextLength;
        _rtbLog.ScrollToCaret();
    }

    private Button CreateTabButton(string label, Action onClick)
    {
        var btn = new Button
        {
            Text = label,
            Dock = DockStyle.Fill,
            Margin = new Padding(1),
            Font = Theme.UiFont(8.2f, FontStyle.Bold)
        };
        Theme.StyleButton(btn);
        btn.FlatAppearance.BorderSize = 0;
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private Button CreateCountPill(string text, int count)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 23,
            Padding = new Padding(7, 0, 7, 0),
            Margin = new Padding(0, 0, 5, 0),
            Font = Theme.UiFont(8f, FontStyle.Bold)
        };
        Theme.StyleButton(btn);
        btn.Click += (_, _) =>
        {
            _app.SetPingCount(count);
            UpdateToolTabsAndOptions();
        };
        return btn;
    }

    private Button CreateMiniToolButton(string text, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 22,
            Padding = new Padding(5, 0, 5, 0),
            Margin = new Padding(4, 0, 0, 0),
            Font = Theme.UiFont(8f, FontStyle.Bold)
        };
        Theme.StyleButton(btn);
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static Label AddStatCard(
        TableLayoutPanel grid,
        int column,
        string title,
        string initialValue,
        bool hasRightGap)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Panel,
            Padding = new Padding(6, 5, 6, 4),
            Margin = new Padding(0, 0, hasRightGap ? 5 : 0, 0)
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lblKey = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 14,
            Font = Theme.UiFont(7.2f),
            ForeColor = Theme.Muted
        };

        var lblVal = new Label
        {
            Text = initialValue,
            Dock = DockStyle.Fill,
            Font = Theme.MonoFont(9f, FontStyle.Bold),
            ForeColor = Theme.Text,
            TextAlign = ContentAlignment.MiddleLeft
        };

        card.Controls.Add(lblVal);
        card.Controls.Add(lblKey);
        grid.Controls.Add(card, column, 0);
        return lblVal;
    }
}
