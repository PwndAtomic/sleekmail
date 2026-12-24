using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace SleekMail;

/// <summary>Small looping preview of the Photos hover effect, used in Settings so every slider change is visible immediately.</summary>
public sealed class HoverPreview : FrameworkElement
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private long _t0;

    public HoverPreview()
    {
        Height = 150;
        MinWidth = 300;
        Margin = new Thickness(0, 0, 0, 10);
        Loaded += (_, _) => { _t0 = Environment.TickCount64; _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => InvalidateVisual();
    }

    private static double Smooth(double p) { p = Math.Clamp(p, 0, 1); return p * p * (3 - 2 * p); }

    private double Phase()
    {
        double inMs = ThumbRowControl.InMs, outMs = ThumbRowControl.OutMs;
        double total = 400 + inMs + 900 + outMs + 300;
        double t = (Environment.TickCount64 - _t0) % total;
        if (t < 400) return 0;
        t -= 400;
        if (t < inMs) return Smooth(t / inMs);
        t -= inMs;
        if (t < 900) return 1;
        t -= 900;
        if (t < outMs) return 1 - Smooth(t / outMs);
        return 0;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 50 || h < 50) return;
        dc.DrawRoundedRectangle((Brush)Application.Current.Resources["Soft"], null, new Rect(0, 0, w, h), 12, 12);

        double cell = Math.Min(80, h - 50), gap = 18, total = 3 * cell + 2 * gap;
        double x0 = (w - total) / 2, y0 = (h - cell) / 2;
        double a = Phase();
        Color[][] tints =
        {
            new[] { Color.FromRgb(0x5E, 0x5C, 0xE6), Color.FromRgb(0x0A, 0x84, 0xFF) },
            new[] { Color.FromRgb(0xFF, 0x9F, 0x0A), Color.FromRgb(0xFF, 0x37, 0x5F) },
            new[] { Color.FromRgb(0x30, 0xD1, 0x58), Color.FromRgb(0x64, 0xD2, 0xFF) }
        };

        void Cell(int i, Rect r)
        {
            var br = new LinearGradientBrush(tints[i][0], tints[i][1], 45);
            dc.DrawRoundedRectangle(br, null, r, 9, 9);
        }

        for (int i = 0; i < 3; i++)
            if (i != 1) Cell(i, new Rect(x0 + i * (cell + gap), y0, cell, cell));

        var mid = new Rect(x0 + (cell + gap), y0, cell, cell);
        if (a > 0.002) { mid = ThumbRowControl.Lifted(mid, a); ThumbRowControl.DrawHaze(dc, mid, a); }
        Cell(1, mid);
    }
}
