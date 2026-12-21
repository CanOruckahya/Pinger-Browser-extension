using System.Drawing;

namespace Pinger.Desktop;

internal static class Theme
{
    public static readonly Color Bg = ColorTranslator.FromHtml("#0b1017");
    public static readonly Color Panel = ColorTranslator.FromHtml("#131a24");
    public static readonly Color Panel2 = ColorTranslator.FromHtml("#18212e");
    public static readonly Color Hover = ColorTranslator.FromHtml("#232e3e");
    public static readonly Color Border = ColorTranslator.FromHtml("#253142");
    public static readonly Color Text = ColorTranslator.FromHtml("#e8eef7");
    public static readonly Color Muted = ColorTranslator.FromHtml("#8a9bb2");
    public static readonly Color Ok = ColorTranslator.FromHtml("#3ecf8e");
    public static readonly Color Bad = ColorTranslator.FromHtml("#ff6b6b");
    public static readonly Color Warn = ColorTranslator.FromHtml("#f0b429");
    public static readonly Color Orange = ColorTranslator.FromHtml("#fb923c");
    public static readonly Color Info = ColorTranslator.FromHtml("#58a6ff");
    public static readonly Color Accent = ColorTranslator.FromHtml("#2f81f7");
    public static readonly Color AccentHover = ColorTranslator.FromHtml("#3b8cff");
    public static readonly Color LogBg = ColorTranslator.FromHtml("#0d121a");
    public static readonly Color LogText = ColorTranslator.FromHtml("#c5d0dc");

    public static Font UiFont(float size, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", size, style, GraphicsUnit.Point);

    public static Font MonoFont(float size, FontStyle style = FontStyle.Regular) =>
        new("Consolas", size, style, GraphicsUnit.Point);

    public static void ApplyWindowChrome(IntPtr hwnd, bool smallRound = false)
    {
        if (hwnd == IntPtr.Zero) return;
        try
        {
            int dark = 1;
            NativeMethods.DwmSetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE,
                ref dark,
                sizeof(int));

            int corner = smallRound ? NativeMethods.DWMWCP_ROUNDSMALL : NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
                ref corner,
                sizeof(int));
        }
        catch
        {
            // Ignore on older Windows 10 builds that do not support DWMWA_WINDOW_CORNER_PREFERENCE
        }
    }

    public static void StyleButton(Button btn, bool primary = false, bool danger = false, bool active = false)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.UseVisualStyleBackColor = false;
        btn.Cursor = Cursors.Hand;
        btn.FlatAppearance.BorderSize = 1;

        if (primary)
        {
            btn.BackColor = Accent;
            btn.ForeColor = Color.White;
            btn.FlatAppearance.BorderColor = Color.FromArgb(37, 99, 199);
            btn.FlatAppearance.MouseOverBackColor = AccentHover;
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(35, 97, 196);
        }
        else if (danger)
        {
            btn.BackColor = Color.FromArgb(52, 23, 28);
            btn.ForeColor = Bad;
            btn.FlatAppearance.BorderColor = Color.FromArgb(120, 50, 55);
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(74, 30, 36);
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(90, 34, 42);
        }
        else if (active)
        {
            btn.BackColor = Color.FromArgb(24, 48, 82);
            btn.ForeColor = Info;
            btn.FlatAppearance.BorderColor = Accent;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(32, 62, 104);
            btn.FlatAppearance.MouseDownBackColor = Accent;
        }
        else
        {
            btn.BackColor = Panel2;
            btn.ForeColor = Text;
            btn.FlatAppearance.BorderColor = Border;
            btn.FlatAppearance.MouseOverBackColor = Hover;
            btn.FlatAppearance.MouseDownBackColor = Panel;
        }
    }

    public static Panel CreateDarkInputWrapper(TextBox textBox, int height = 32)
    {
        var borderPanel = new Panel
        {
            Height = height,
            BackColor = Panel,
            Padding = new Padding(9, 0, 9, 0)
        };

        bool focused = false;
        textBox.BorderStyle = BorderStyle.None;
        textBox.BackColor = Panel;
        textBox.ForeColor = Text;
        textBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;

        void PositionBox()
        {
            int y = Math.Max(4, (borderPanel.ClientSize.Height - textBox.PreferredHeight) / 2);
            textBox.Location = new Point(9, y);
            textBox.Width = Math.Max(30, borderPanel.ClientSize.Width - 18);
        }

        borderPanel.Controls.Add(textBox);
        borderPanel.Resize += (_, _) => PositionBox();
        borderPanel.Click += (_, _) => textBox.Focus();
        textBox.GotFocus += (_, _) =>
        {
            focused = true;
            borderPanel.Invalidate();
        };
        textBox.LostFocus += (_, _) =>
        {
            focused = false;
            borderPanel.Invalidate();
        };
        borderPanel.Paint += (_, e) =>
        {
            using var pen = new Pen(focused ? Accent : Border, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, borderPanel.Width - 1, borderPanel.Height - 1);
        };

        PositionBox();
        return borderPanel;
    }

    public static void EnableDragMove(Control control, Form targetForm)
    {
        control.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(
                    targetForm.Handle,
                    NativeMethods.WM_NCLBUTTONDOWN,
                    new IntPtr(NativeMethods.HTCAPTION),
                    IntPtr.Zero);
            }
        };
    }

    public static Color ColorForLogLevel(Pinger.Core.LogLevel level) => level switch
    {
        Pinger.Core.LogLevel.Ok => Ok,
        Pinger.Core.LogLevel.Fail => Bad,
        Pinger.Core.LogLevel.Info => Info,
        Pinger.Core.LogLevel.Warn => Warn,
        Pinger.Core.LogLevel.Meta => Muted,
        _ => LogText
    };
}

internal sealed class DarkColorTable : ProfessionalColorTable
{
    public override Color MenuBorder => Theme.Border;
    public override Color MenuItemBorder => Theme.Accent;
    public override Color MenuItemSelected => Theme.Hover;
    public override Color MenuItemSelectedGradientBegin => Theme.Hover;
    public override Color MenuItemSelectedGradientEnd => Theme.Hover;
    public override Color MenuItemPressedGradientBegin => Theme.Panel2;
    public override Color MenuItemPressedGradientEnd => Theme.Panel2;
    public override Color MenuStripGradientBegin => Theme.Panel;
    public override Color MenuStripGradientEnd => Theme.Panel;
    public override Color ToolStripDropDownBackground => Theme.Panel;
    public override Color ImageMarginGradientBegin => Theme.Panel;
    public override Color ImageMarginGradientMiddle => Theme.Panel;
    public override Color ImageMarginGradientEnd => Theme.Panel;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Theme.Border;
    public override Color CheckBackground => Color.FromArgb(24, 48, 82);
    public override Color CheckSelectedBackground => Color.FromArgb(35, 70, 120);
}

internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColorTable())
    {
        RoundedEdges = false;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item?.Enabled == true ? Theme.Muted : Theme.Border;
        base.OnRenderArrow(e);
    }
}
