using System.Drawing;
using System.Drawing.Drawing2D;

namespace Pinger.Desktop;

internal enum TrayVisualState
{
    Idle,
    Good,
    Warn,
    Slow,
    Down
}

internal static class TrayIconRenderer
{
    public static TrayVisualState ClassifySample(bool isRunning, Pinger.Core.PingSample? sample)
    {
        if (!isRunning || sample is null)
        {
            return TrayVisualState.Idle;
        }

        if (!sample.Ok || !sample.RttMs.HasValue)
        {
            return TrayVisualState.Down;
        }

        int rtt = sample.RttMs.Value;
        if (rtt < 50) return TrayVisualState.Good;
        if (rtt <= 150) return TrayVisualState.Warn;
        return TrayVisualState.Slow;
    }

    public static Icon CreateTrayIcon(TrayVisualState state)
    {
        Color ringColor = state switch
        {
            TrayVisualState.Good => Theme.Ok,
            TrayVisualState.Warn => Theme.Warn,
            TrayVisualState.Slow => Theme.Orange,
            TrayVisualState.Down => Theme.Bad,
            _ => Theme.Accent
        };

        using var bmp = new Bitmap(32, 32);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using (var bgBrush = new SolidBrush(Theme.Bg))
            {
                g.FillEllipse(bgBrush, 2, 2, 28, 28);
            }

            using (var ringPen = new Pen(ringColor, 3f))
            {
                g.DrawEllipse(ringPen, 3, 3, 26, 26);
            }

            using (var innerPen = new Pen(Color.FromArgb(140, ringColor), 1.6f))
            {
                g.DrawEllipse(innerPen, 8, 8, 16, 16);
            }

            using (var centerBrush = new SolidBrush(state == TrayVisualState.Idle ? Theme.Info : ringColor))
            {
                g.FillEllipse(centerBrush, 12, 12, 8, 8);
            }
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using Icon temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }
}
