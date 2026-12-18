using System.Drawing;
using Pinger.Core;

namespace Pinger.Desktop;

internal sealed class SetupPanelControl : Panel
{
    private readonly WindowsExtensionInstaller _installer;
    private readonly Label _lblOverall;
    private readonly Label _lblPath;
    private readonly Label _lblFeedback;
    private readonly FlowLayoutPanel _browserStatusFlow;
    private readonly Dictionary<BrowserKind, Button> _browserOpenButtons = new();
    private readonly Button _btnInstall;
    private readonly Button _btnCopyPath;
    private readonly Button _btnOpenFolder;
    private readonly Button _btnUninstall;
    private readonly CheckBox _chkAutostart;

    public event Action? StatusChanged;
    public event Action? BeforeModalDialog;
    public event Action? AfterModalDialog;

    public SetupPanelControl(WindowsExtensionInstaller installer)
    {
        _installer = installer;

        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        AutoScroll = true;
        Padding = new Padding(2);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            BackColor = Theme.Bg,
            Padding = new Padding(0),
            Margin = new Padding(0)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        // 1. Status Card
        var statusCard = CreateCardPanel();
        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            BackColor = Theme.Panel
        };
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var headRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            BackColor = Theme.Panel
        };
        headRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        headRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblTitle = new Label
        {
            Text = "Tarayıcı Eklentisi & Native Host",
            Font = Theme.UiFont(9.5f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 2)
        };

        _lblOverall = new Label
        {
            Text = "Kontrol ediliyor...",
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            ForeColor = Theme.Warn,
            AutoSize = true,
            Margin = new Padding(6, 2, 0, 2)
        };

        headRow.Controls.Add(lblTitle, 0, 0);
        headRow.Controls.Add(_lblOverall, 1, 0);

        _lblPath = new Label
        {
            Text = Path.Combine(_installer.InstallRoot, "extension"),
            Font = Theme.MonoFont(8f),
            ForeColor = Theme.Muted,
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 6)
        };

        _browserStatusFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            BackColor = Theme.Panel,
            Margin = new Padding(0, 2, 0, 0)
        };

        statusLayout.Controls.Add(headRow, 0, 0);
        statusLayout.Controls.Add(_lblPath, 0, 1);
        statusLayout.Controls.Add(_browserStatusFlow, 0, 2);
        statusCard.Controls.Add(statusLayout);

        // 2. Primary Install Button
        _btnInstall = new Button
        {
            Text = "⚡ Eklentiyi ve Native Host'u Kur / Onar",
            Height = 36,
            Dock = DockStyle.Top,
            Font = Theme.UiFont(9.5f, FontStyle.Bold),
            Margin = new Padding(0, 8, 0, 6)
        };
        Theme.StyleButton(_btnInstall, primary: true);
        _btnInstall.Click += OnInstallClick;

        // 3. Utility Buttons Row
        var utilRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 32,
            ColumnCount = 3,
            BackColor = Theme.Bg,
            Margin = new Padding(0, 0, 0, 6)
        };
        utilRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        utilRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        utilRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));

        _btnCopyPath = new Button
        {
            Text = "📋 Yolu Kopyala",
            Dock = DockStyle.Fill,
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            Margin = new Padding(0, 0, 3, 0)
        };
        Theme.StyleButton(_btnCopyPath);
        _btnCopyPath.Click += OnCopyPathClick;

        _btnOpenFolder = new Button
        {
            Text = "📂 Klasörü Aç",
            Dock = DockStyle.Fill,
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            Margin = new Padding(3, 0, 3, 0)
        };
        Theme.StyleButton(_btnOpenFolder);
        _btnOpenFolder.Click += OnOpenFolderClick;

        _btnUninstall = new Button
        {
            Text = "🗑 Host Kaldır",
            Dock = DockStyle.Fill,
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            Margin = new Padding(3, 0, 0, 0)
        };
        Theme.StyleButton(_btnUninstall, danger: true);
        _btnUninstall.Click += OnUninstallClick;

        utilRow.Controls.Add(_btnCopyPath, 0, 0);
        utilRow.Controls.Add(_btnOpenFolder, 1, 0);
        utilRow.Controls.Add(_btnUninstall, 2, 0);

        // 4. Browser Quick Open Card
        var browserCard = CreateCardPanel();
        browserCard.Margin = new Padding(0, 2, 0, 6);
        var browserCardLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            BackColor = Theme.Panel
        };
        browserCardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var lblLaunchHint = new Label
        {
            Text = "Tarayıcı Eklenti Sayfasını Aç (extension yolu panoya kopyalanır):",
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            ForeColor = Theme.Text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };

        var browserButtonsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 30,
            ColumnCount = 4,
            BackColor = Theme.Panel
        };
        for (int i = 0; i < 4; i++)
        {
            browserButtonsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        }

        AddBrowserOpenButton(browserButtonsGrid, 0, BrowserKind.Chrome, "Chrome");
        AddBrowserOpenButton(browserButtonsGrid, 1, BrowserKind.Edge, "Edge");
        AddBrowserOpenButton(browserButtonsGrid, 2, BrowserKind.Brave, "Brave");
        AddBrowserOpenButton(browserButtonsGrid, 3, BrowserKind.Firefox, "Firefox");

        browserCardLayout.Controls.Add(lblLaunchHint, 0, 0);
        browserCardLayout.Controls.Add(browserButtonsGrid, 0, 1);
        browserCard.Controls.Add(browserCardLayout);

        // 5. 3-step Guide Card
        var guideCard = CreateCardPanel();
        guideCard.Margin = new Padding(0, 0, 0, 6);
        var lblGuide = new Label
        {
            Text =
                "Hızlı Kurulum Adımları:\n" +
                "1) 'Kur / Onar'a tıkla (dosyalar %LOCALAPPDATA%\\Pinger içine çıkarılır & yol kopyalanır).\n" +
                "2) Yukarıdan tarayıcını açıp sağ üstten 'Geliştirici modu'nu aktif et.\n" +
                "3) 'Paketlenmemiş öğe yükle' → Ctrl+V → Enter → Klasör Seç (Firefox: manifest.json).",
            Font = Theme.UiFont(8.2f),
            ForeColor = Theme.Muted,
            Dock = DockStyle.Top,
            AutoSize = true,
            MaximumSize = new Size(370, 0)
        };
        guideCard.Controls.Add(lblGuide);

        // 6. Autostart + Feedback
        _chkAutostart = new CheckBox
        {
            Text = "Windows ile sistem tepsisinde otomatik başlat",
            Font = Theme.UiFont(8.5f),
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            AutoSize = true,
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 2, 0, 4)
        };
        _chkAutostart.CheckedChanged += OnAutostartChanged;

        _lblFeedback = new Label
        {
            Text = "",
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            ForeColor = Theme.Ok,
            AutoSize = true,
            MaximumSize = new Size(385, 0),
            Margin = new Padding(2, 2, 0, 4)
        };

        root.Controls.Add(statusCard, 0, 0);
        root.Controls.Add(_btnInstall, 0, 1);
        root.Controls.Add(utilRow, 0, 2);
        root.Controls.Add(browserCard, 0, 3);
        root.Controls.Add(guideCard, 0, 4);
        root.Controls.Add(_chkAutostart, 0, 5);
        root.Controls.Add(_lblFeedback, 0, 6);

        Controls.Add(root);
        RefreshStatus();
    }

    public void RefreshStatus()
    {
        ExtensionSetupStatus status = _installer.GetStatus();

        if (status.IsReady)
        {
            _lblOverall.Text = "● Kurulu ve Hazır";
            _lblOverall.ForeColor = Theme.Ok;
        }
        else if (status.Files.ExtensionPresent)
        {
            _lblOverall.Text = "● Host Kaydı Eksik";
            _lblOverall.ForeColor = Theme.Warn;
        }
        else
        {
            _lblOverall.Text = "● Kurulu Değil";
            _lblOverall.ForeColor = Theme.Warn;
        }

        _lblPath.Text = status.Files.ExtensionDir;

        _browserStatusFlow.SuspendLayout();
        _browserStatusFlow.Controls.Clear();
        foreach (BrowserStatus b in status.Browsers)
        {
            string icon = b.HostRegistered ? "✓" : b.Installed ? "•" : "–";
            Color color = b.HostRegistered ? Theme.Ok : b.Installed ? Theme.Warn : Theme.Muted;
            string suffix = b.HostRegistered ? "Hazır" : b.Installed ? "Bekliyor" : "Yok";

            var chip = new Label
            {
                Text = $"{icon} {b.DisplayName}: {suffix}",
                Font = Theme.UiFont(8f, FontStyle.Bold),
                ForeColor = color,
                BackColor = Theme.Panel2,
                Padding = new Padding(6, 3, 6, 3),
                Margin = new Padding(0, 0, 5, 4),
                AutoSize = true
            };
            _browserStatusFlow.Controls.Add(chip);

            if (_browserOpenButtons.TryGetValue(b.Kind, out Button? btn))
            {
                btn.Enabled = b.Installed;
            }
        }
        _browserStatusFlow.ResumeLayout();

        _chkAutostart.CheckedChanged -= OnAutostartChanged;
        _chkAutostart.Checked = AutostartHelper.IsEnabled();
        _chkAutostart.CheckedChanged += OnAutostartChanged;
    }

    private void AddBrowserOpenButton(TableLayoutPanel grid, int col, BrowserKind kind, string label)
    {
        var btn = new Button
        {
            Text = label,
            Dock = DockStyle.Fill,
            Font = Theme.UiFont(8.5f, FontStyle.Bold),
            Margin = new Padding(col == 0 ? 0 : 3, 0, col == 3 ? 0 : 3, 0)
        };
        Theme.StyleButton(btn);
        btn.Click += (_, _) => OnOpenBrowserClick(kind);
        _browserOpenButtons[kind] = btn;
        grid.Controls.Add(btn, col, 0);
    }

    private static Panel CreateCardPanel()
    {
        var p = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            BackColor = Theme.Panel,
            Padding = new Padding(10, 8, 10, 8)
        };
        p.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        return p;
    }

    private void ShowFeedback(string text, bool ok)
    {
        _lblFeedback.Text = text;
        _lblFeedback.ForeColor = ok ? Theme.Ok : Theme.Bad;
    }

    private void OnInstallClick(object? sender, EventArgs e)
    {
        try
        {
            InstallFileResult res = _installer.InstallOrRepair();
            CopyTextToClipboard(res.ExtensionDir);
            RefreshStatus();
            StatusChanged?.Invoke();
            ShowFeedback(
                $"Kuruldu ({res.ExtractedCount} dosya). Extension klasör yolu panoya kopyalandı!",
                true);
        }
        catch (Exception ex)
        {
            ShowFeedback($"Kurulum hatası: {ex.Message}", false);
        }
    }

    private void OnCopyPathClick(object? sender, EventArgs e)
    {
        string extDir = Path.Combine(_installer.InstallRoot, "extension");
        CopyTextToClipboard(extDir);
        ShowFeedback($"Panoya kopyalandı: {extDir}", true);
    }

    private void OnOpenFolderClick(object? sender, EventArgs e)
    {
        bool ok = _installer.OpenExtensionFolder(out string msg);
        ShowFeedback(msg, ok);
    }

    private void OnUninstallClick(object? sender, EventArgs e)
    {
        BeforeModalDialog?.Invoke();
        try
        {
            DialogResult confirm = MessageBox.Show(
                "Tarayıcı Native Messaging Host kayıtları (Chrome, Edge, Brave, Firefox) silinsin mi?",
                "Pinger Host Kaldır",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;
        }
        finally
        {
            AfterModalDialog?.Invoke();
        }

        try
        {
            _installer.UninstallHostRegistration();
            RefreshStatus();
            StatusChanged?.Invoke();
            ShowFeedback("Tarayıcı Native Host kayıtları kaldırıldı.", true);
        }
        catch (Exception ex)
        {
            ShowFeedback($"Kaldırma hatası: {ex.Message}", false);
        }
    }

    private void OnOpenBrowserClick(BrowserKind kind)
    {
        ExtensionSetupStatus status = _installer.GetStatus();
        if (!status.Files.ExtensionPresent)
        {
            OnInstallClick(null, EventArgs.Empty);
        }
        else
        {
            CopyTextToClipboard(status.Files.ExtensionDir);
        }

        bool ok = _installer.OpenBrowserExtensionsPage(kind, out string msg);
        ShowFeedback(ok ? $"{msg} Extension yolu panoda (Ctrl+V)." : msg, ok);
    }

    private void OnAutostartChanged(object? sender, EventArgs e)
    {
        bool wanted = _chkAutostart.Checked;
        bool actual = AutostartHelper.SetEnabled(wanted);
        _chkAutostart.CheckedChanged -= OnAutostartChanged;
        _chkAutostart.Checked = actual;
        _chkAutostart.CheckedChanged += OnAutostartChanged;

        ShowFeedback(
            actual
                ? "Windows başlangıcında otomatik başlatma açıldı."
                : "Windows başlangıcında otomatik başlatma kapatıldı.",
            true);
    }

    private static void CopyTextToClipboard(string text)
    {
        try
        {
            Clipboard.SetText(text);
        }
        catch
        {
            // Clipboard may be temporarily locked by another app
        }
    }
}
