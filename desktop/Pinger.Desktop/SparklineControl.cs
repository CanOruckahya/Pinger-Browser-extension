using System.Drawing;
using System.Drawing.Drawing2D;
using Pinger.Core;

namespace Pinger.Desktop;

internal sealed class SparklineControl : Control
{
    private PingSample[] _samples = Array.Empty<PingSample>();

    public SparklineControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Theme.Panel;
    }

    public void SetSamples(IReadOnlyList<PingSample> samples)
    {
        _samples = samples.Count <= PingStatsTracker.MaxStoredSamples
            ? samples.ToArray()
            : samples.Skip(samples.Count - PingStatsTracker.MaxStoredSamples).ToArray();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.None;
        g.Clear(Theme.Panel);

        int w = ClientSize.Width;
        int h = ClientSize.Height;
        if (w <= 4 || h <= 4) return;

        using (var gridPen = new Pen(Color.FromArgb(36, 138, 155, 178), 1f))
        {
            foreach (float frac in new[] { 0.25f, 0.5f, 0.75f })
            {
                int y = (int)Math.Round(h * frac);
                g.DrawLine(gridPen, 0, y, w, y);
            }
        }

        if (_samples.Length == 0)
        {
            using var font = Theme.UiFont(8.5f);
            using var brush = new SolidBrush(Color.FromArgb(130, Theme.Muted));
            var sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString("Paket bekleniyor...", font, brush, new RectangleF(0, 0, w, h), sf);
            return;
        }

        const int maxSlots = PingStatsTracker.MaxStoredSamples;
        const int gap = 3;
        int barW = Math.Max(3, (w - gap * (maxSlots - 1)) / maxSlots);

        int maxRtt = 50;
        foreach (PingSample s in _samples)
        {
            if (s.Ok && s.RttMs.HasValue && s.RttMs.Value > maxRtt)
            {
                maxRtt = s.RttMs.Value;
            }
        }

        for (int i = 0; i < _samples.Length; i++)
        {
            PingSample sample = _samples[i];
            int x = i * (barW + gap);
            if (x >= w) break;

            if (!sample.Ok || !sample.RttMs.HasValue)
            {
                using var failBrush = new SolidBrush(Theme.Bad);
                g.FillRectangle(failBrush, x, 3, barW, Math.Max(4, h - 6));
                continue;
            }

            int rtt = sample.RttMs.Value;
            int barH = Math.Max(4, (int)Math.Round((double)rtt / maxRtt * (h - 8)));
            int y = h - barH - 3;

            Color barColor = rtt < 50 ? Theme.Ok : rtt <= 150 ? Theme.Warn : Theme.Orange;
            using var okBrush = new SolidBrush(barColor);
            g.FillRectangle(okBrush, x, y, barW, barH);
        }
    }
}
