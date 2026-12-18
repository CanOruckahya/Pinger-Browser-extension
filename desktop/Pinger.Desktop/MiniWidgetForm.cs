using System.Drawing;
using System.Drawing.Drawing2D;
using Pinger.Core;

namespace Pinger.Desktop;

internal sealed class MiniWidgetForm : Form
{
    private readonly TrayAppContext _app;
    private readonly Panel _badgePanel;
    private readonly TextBox _txtTarget;
    private readonly Panel _inputWrap;
    private readonly Button _btnStartStop;
    private readonly Button _btnExpand;
    private readonly Button _btnSetup;
    private readonly Button _btnHide;
    private readonly ToolTip _toolTip;

    private Color _dotColor = Theme.Muted;
    private string _rttText = "---";
    private bool _dragging;
    private Point _dragStartCursor;
    private Point _dragStartForm;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ClassStyle |= NativeMethods.CS_DROPSHADOW;
            return cp;
        }
    }

    public MiniWidgetForm(TrayAppContext app)
    {
        _app = app;
        _toolTip = new ToolTip { InitialDelay = 250, ReshowDelay = 100 };

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Size = new Size(346, 46);
        Padding = new Padding(6);
        KeyPreview = true;

        _badgePanel = new Panel
        {
            Dock = DockStyle.Left,
            Width = 70,
            BackColor = Theme.Panel,
            Cursor = Cursors.SizeAll,
            Margin = new Padding(0)
        };
        _badgePanel.Paint += OnBadgePaint;
        _badgePanel.MouseDown += OnBadgeMouseDown;
        _badgePanel.MouseMove += OnBadgeMouseMove;
        _badgePanel.MouseUp += OnBadgeMouseUp;
        _badgePanel.DoubleClick += (_, _) => ResetToDefaultPosition();

        _txtTarget = new TextBox
        {
            Font = Theme.MonoFont(9.5f),
            PlaceholderText = "IP / Host...",
            Text = _app.CurrentTarget
        };
        _txtTarget.KeyDown += OnTargetKeyDown;
        _inputWrap = Theme.CreateDarkInputWrapper(_txtTarget, 32);
        _inputWrap.Dock = DockStyle.Fill;

        var rightPanel = new Panel
        {
            Dock = DockStyle.Right,
            Width = 122,
            BackColor = Theme.Bg,
            Padding = new Padding(5, 1, 0, 1)
        };

        _btnStartStop = new Button
        {
            Text = "▶",
            Width = 30,
            Height = 32,
            Location = new Point(5, 1),
            Font = Theme.UiFont(9f, FontStyle.Bold)
        };
        Theme.StyleButton(_btnStartStop, primary: true);
        _btnStartStop.Click += (_, _) => ToggleRun();

        _btnSetup = new Button
        {
            Text = "🧩",
            Width = 28,
            Height = 32,
            Location = new Point(38, 1),
            Font = Theme.UiFont(8.5f)
        };
        Theme.StyleButton(_btnSetup);
        _btnSetup.Click += (_, _) => _app.ExpandFromMiniWidget(openSetupTab: true);

        _btnExpand = new Button
        {
            Text = "⤢",
            Width = 26,
            Height = 32,
            Location = new Point(69, 1),
            Font = Theme.UiFont(9.5f, FontStyle.Bold)
        };
        Theme.StyleButton(_btnExpand);
        _btnExpand.Click += (_, _) => _app.ExpandFromMiniWidget(openSetupTab: false);

        _btnHide = new Button
        {
            Text = "✕",
            Width = 24,
            Height = 32,
            Location = new Point(98, 1),
            Font = Theme.UiFont(8.5f, FontStyle.Bold)
        };
        Theme.StyleButton(_btnHide);
        _btnHide.Click += (_, _) => Hide();

        rightPanel.Controls.Add(_btnStartStop);
        rightPanel.Controls.Add(_btnSetup);
        rightPanel.Controls.Add(_btnExpand);
        rightPanel.Controls.Add(_btnHide);

        var leftSpacer = new Panel
        {
            Dock = DockStyle.Left,
            Width = 5,
            BackColor = Theme.Bg
        };

        // Order of Dock=Fill/Left/Right matters in WinForms
        Controls.Add(_inputWrap);
        Controls.Add(leftSpacer);
        Controls.Add(_badgePanel);
        Controls.Add(rightPanel);

        _toolTip.SetToolTip(_badgePanel, "Sürükle: Taşı | Çift Tıkla: Sağ alta sabitle");
        _toolTip.SetToolTip(_btnStartStop, "Ping Başlat / Durdur (Enter)");
        _toolTip.SetToolTip(_btnSetup, "Tarayıcı Eklentisi Kurulumu");
        _toolTip.SetToolTip(_btnExpand, "Tam Paneli Aç");
        _toolTip.SetToolTip(_btnHide, "Tepsiye Gizle (Esc)");

        SyncFromApp();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ApplyWindowChrome(Handle, smallRound: true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border, 1f);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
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

    public void ShowAnchored()
    {
        SyncFromApp();
        PositionWidget();
        if (!Visible)
        {
            Show();
        }
        NativeMethods.SetForegroundWindow(Handle);
        Activate();
        _txtTarget.Focus();
        _txtTarget.SelectAll();
    }

    public void SyncFromApp()
    {
        if (IsDisposed) return;

        bool running = _app.IsRunning;
        PingStatsSnapshot snap = _app.Stats.GetSnapshot();
        PingSample? last = snap.LastSample;

        if (!_txtTarget.Focused && !string.IsNullOrWhiteSpace(_app.CurrentTarget))
        {
            _txtTarget.Text = _app.CurrentTarget;
        }

        if (!running && last is null)
        {
            _dotColor = Theme.Muted;
            _rttText = "---";
        }
        else if (last is null)
        {
            _dotColor = Theme.Info;
            _rttText = "...";
        }
        else if (!last.Ok || !last.RttMs.HasValue)
        {
            _dotColor = Theme.Bad;
            _rttText = "ERR";
        }
        else
        {
            int rtt = last.RttMs.Value;
            _dotColor = rtt < 50 ? Theme.Ok : rtt <= 150 ? Theme.Warn : Theme.Orange;
            _rttText = $"{rtt}ms";
        }

        if (running)
        {
            _btnStartStop.Text = "■";
            Theme.StyleButton(_btnStartStop, danger: true);
        }
        else
        {
            _btnStartStop.Text = "▶";
            Theme.StyleButton(_btnStartStop, primary: true);
        }

        if (_app.IsExtensionReady)
        {
            Theme.StyleButton(_btnSetup, active: true);
        }
        else
        {
            Theme.StyleButton(_btnSetup);
            _btnSetup.FlatAppearance.BorderColor = Theme.Warn;
            _btnSetup.ForeColor = Theme.Warn;
        }

        string avg = snap.AvgRtt.HasValue ? $"{snap.AvgRtt.Value}ms" : "-";
        string targetInfo = string.IsNullOrWhiteSpace(_app.CurrentTarget) ? "-" : _app.CurrentTarget;
        _toolTip.SetToolTip(
            _badgePanel,
            $"Hedef: {targetInfo} | Ort: {avg} | Kayıp: %{snap.LossPercent}\nSürükle: Taşı | Çift tıkla: Sağ alta sabitle");

        _badgePanel.Invalidate();
    }

    private void PositionWidget()
    {
        Rectangle wa = (Screen.PrimaryScreen ?? Screen.FromPoint(Cursor.Position)).WorkingArea;
        int margin = LogicalToDeviceUnits(12);
        int minPad = LogicalToDeviceUnits(4);
        int defaultX = wa.Right - Width - margin;
        int defaultY = wa.Bottom - Height - margin;

        if (_app.Settings.MiniX.HasValue && _app.Settings.MiniY.HasValue)
        {
            int x = Math.Clamp(_app.Settings.MiniX.Value, wa.Left + minPad, Math.Max(wa.Left + minPad, wa.Right - Width - minPad));
            int y = Math.Clamp(_app.Settings.MiniY.Value, wa.Top + minPad, Math.Max(wa.Top + minPad, wa.Bottom - Height - minPad));
            Location = new Point(x, y);
        }
        else
        {
            Location = new Point(defaultX, defaultY);
        }
    }

    private void ResetToDefaultPosition()
    {
        _app.ResetMiniWidgetPosition();
        PositionWidget();
    }

    private void ToggleRun()
    {
        if (_app.IsRunning)
        {
            _app.StopDiagnostic();
            return;
        }
        StartPingFromInput();
    }

    private void StartPingFromInput()
    {
        string raw = _txtTarget.Text.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            _txtTarget.Focus();
            return;
        }
        _app.StartDiagnostic(raw, DiagnosticTool.Ping, pingCount: 0, portsRaw: null);
    }

    private void OnTargetKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            StartPingFromInput();
        }
        else if (e.KeyCode == Keys.Escape)
        {
            e.SuppressKeyPress = true;
            e.Handled = true;
            Hide();
        }
    }

    private void OnBadgePaint(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        using (var borderPen = new Pen(Theme.Border, 1f))
        {
            g.DrawRectangle(borderPen, 0, 0, _badgePanel.Width - 1, _badgePanel.Height - 1);
        }

        using (var dotBrush = new SolidBrush(_dotColor))
        {
            g.FillEllipse(dotBrush, 8, (_badgePanel.Height - 9) / 2, 9, 9);
        }

        using var font = Theme.MonoFont(8.5f, FontStyle.Bold);
        Color textColor = _dotColor == Theme.Muted ? Theme.Muted : _dotColor;
        using var textBrush = new SolidBrush(textColor);
        var rect = new RectangleF(20, 0, _badgePanel.Width - 22, _badgePanel.Height);
        var sf = new StringFormat
        {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Center
        };
        g.DrawString(_rttText, font, textBrush, rect, sf);
    }

    private void OnBadgeMouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        _dragging = true;
        _dragStartCursor = Cursor.Position;
        _dragStartForm = Location;
    }

    private void OnBadgeMouseMove(object? sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        Point cur = Cursor.Position;
        int dx = cur.X - _dragStartCursor.X;
        int dy = cur.Y - _dragStartCursor.Y;
        Location = new Point(_dragStartForm.X + dx, _dragStartForm.Y + dy);
    }

    private void OnBadgeMouseUp(object? sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        _app.SaveMiniWidgetPosition(Location);
    }
}
