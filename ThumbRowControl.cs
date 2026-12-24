using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SleekMail;

/// <summary>
/// One row of photo thumbnails drawn directly with a DrawingContext. A single lightweight element per row (instead of
/// ~10 WPF elements and several bindings per photo) keeps scrolling smooth with thousands of photos.
/// </summary>
public sealed class ThumbRowControl : FrameworkElement
{
    private const double X0 = 6;     // left padding of the row
    public static double GapPx => Math.Clamp(Db.Settings.PhotoGap, 4, 40);
    private static double Gap => GapPx;    // total space around a cell (half on each side)
    private static double Radius => Experimental.On("photos.roundCorners") ? Math.Clamp(Db.Settings.PhotoRadius, 0, 30) : 2;

    private ThumbRow? _row;
    private bool _attached, _animPending;
    private int _hover = -1;
    // ---- hover animation: every cell has an amount 0..1 that eases in slowly and out even more slowly
    private readonly Dictionary<int, (double From, double To, long T0)> _amt = new();
    internal static double Speed => Math.Clamp(Db.Settings.HoverSpeed, 0.2, 4);
    internal static double Strength => Math.Clamp(Db.Settings.HoverStrength, 0, 3);
    internal static double InMs => 360 / Speed;
    internal static double OutMs => 600 / Speed;
    private bool _raised;
    private static readonly Dictionary<string, FormattedText> _extText = new();

    private double AmountAt(int idx, long now)
    {
        if (!_amt.TryGetValue(idx, out var a)) return 0;
        double dur = a.To > a.From ? InMs : OutMs;
        double p = Math.Clamp((now - a.T0) / dur, 0, 1);
        p = p * p * (3 - 2 * p);   // smoothstep
        return a.From + (a.To - a.From) * p;
    }

    private void SetTarget(int idx, double to)
    {
        if (idx < 0) return;
        long now = Environment.TickCount64;
        double cur = AmountAt(idx, now);
        if (to <= 0 && cur <= 0.0005) { _amt.Remove(idx); return; }
        _amt[idx] = (cur, to, now);
    }

    private static string _hzKey = "";
    private static Color _hzCol = Color.FromRgb(236, 243, 255);

    internal static Color HazeColor()
    {
        var k = Db.Settings.HoverColor ?? "";
        if (k != _hzKey)
        {
            _hzKey = k;
            try { _hzCol = (Color)ColorConverter.ConvertFromString(k); } catch { _hzCol = Color.FromRgb(236, 243, 255); }
        }
        return _hzCol;
    }

    /// <summary>How far the photo rises and grows for a given hover amount (0..1).</summary>
    internal static Rect Lifted(Rect r, double a)
    {
        double s = Strength;
        r.Inflate(6 * s * a, 6 * s * a);
        r.Y -= 4 * s * a;
        return r;
    }

    /// <summary>Soft haze around the hovered photo: strongest at the photo edge, fading away outwards over the neighbours.</summary>
    internal static void DrawHaze(DrawingContext dc, Rect r, double a)
    {
        double s = Strength, op = Math.Clamp(Db.Settings.HoverOpacity, 0, 1);
        double k = a * op * Math.Min(1.5, 0.55 + 0.45 * s);
        var col = HazeColor();
        var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        double rx = r.Width / 2 + 64 * s * a, ry = r.Height / 2 + 64 * s * a;
        if (k > 0.003 && rx > 1 && ry > 1)
        {
            var haze = new RadialGradientBrush { Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.5, RadiusY = 0.5 };
            haze.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(150 * k, 0, 255), col.R, col.G, col.B), 0.0));
            haze.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(120 * k, 0, 255), col.R, col.G, col.B), 0.52));
            haze.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Clamp(56 * k, 0, 255), col.R, col.G, col.B), 0.76));
            haze.GradientStops.Add(new GradientStop(Color.FromArgb(0, col.R, col.G, col.B), 1.0));
            dc.DrawEllipse(haze, null, c, rx, ry);
        }
        double sh = 11 * a * Math.Min(1.5, s);
        if (sh > 0.5)
            for (int i = 5; i >= 1; i--)   // very soft shadow under the raised photo
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(sh, 0, 255), 0, 0, 0)), null,
                    new Rect(r.X - i * 2, r.Y - i * 1.5 + 9 * a, r.Width + i * 4, r.Height + i * 3), Radius + i * 2, Radius + i * 2);
    }

    private void SetRaised(bool raised)
    {
        if (_raised == raised) return;
        _raised = raised;
        DependencyObject? d = this;
        while (d != null && d is not ListBoxItem) d = VisualTreeHelper.GetParent(d);
        if (d is ListBoxItem item) Panel.SetZIndex(item, raised ? 50 : 0);
    }
    public static PhotoItem? HoverItem { get; private set; }
    private static FormattedText? _heartOutline;

    private static readonly Brush SelFill = Frozen(new SolidColorBrush(Color.FromArgb(0x38, 10, 132, 255)));
    private static readonly Brush Dark = Frozen(new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)));
    private static readonly Brush HeartBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0x37, 0x5F)));
    private static readonly Geometry Play = Frozen(Geometry.Parse("M 0,0 L 7,4.5 L 0,9 Z"));
    private static FormattedText? _cloud, _heart, _check;

    private static T Frozen<T>(T f) where T : Freezable { f.Freeze(); return f; }

    public ThumbRowControl()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        Cursor = Cursors.Hand;
        DataContextChanged += (_, e) =>
        {
            Detach();
            _row = e.NewValue as ThumbRow;
            Attach();
            InvalidateMeasure();
            InvalidateVisual();
        };
        Loaded += (_, _) => Attach();
        Unloaded += (_, _) => Detach();
    }

    private double Cell => _row?.Cell ?? 120;

    private void Attach()
    {
        if (_row == null || _attached) return;
        foreach (var it in _row.Items) it.PropertyChanged += OnItem;
        _attached = true;
    }

    private void Detach()
    {
        if (_row == null || !_attached) return;
        foreach (var it in _row.Items) it.PropertyChanged -= OnItem;
        _attached = false;
    }

    private void OnItem(object? s, PropertyChangedEventArgs e) => InvalidateVisual();

    protected override Size MeasureOverride(Size c) => new(double.IsInfinity(c.Width) ? 400 : c.Width, Cell + Gap);

    private int IndexAt(Point p)
    {
        if (_row == null) return -1;
        double stride = Cell + Gap, rel = p.X - X0;
        if (rel < 0) return -1;
        int i = (int)(rel / stride);
        if (i < 0 || i >= _row.Items.Count) return -1;
        double within = rel - i * stride;
        return within >= Gap / 2 && within <= Gap / 2 + Cell ? i : -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = IndexAt(e.GetPosition(this));
        Cursor = i >= 0 && Experimental.On("photos.hoverHandCursor") ? Cursors.Hand : null;
        if (i != _hover)
        {
            SetTarget(_hover, 0);
            _hover = i;
            SetTarget(i, 1);
            if (i >= 0) SetRaised(true);
            HoverItem = i >= 0 && _row != null ? _row.Items[i] : null;
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Cursor = null;
        if (_hover != -1) { SetTarget(_hover, 0); _hover = -1; HoverItem = null; InvalidateVisual(); }
    }

    /// <summary>True when the point is on the quick-favourite heart (bottom-right corner of a cell).</summary>
    public bool HitHeart(Point p)
    {
        if (!Experimental.On("photos.hoverHeart")) return false;
        int i = IndexAt(p);
        if (i < 0) return false;
        double cell = Cell, x = X0 + i * (cell + Gap) + Gap / 2, y = Gap / 2;
        return new Rect(x + cell - 34, y + cell - 34, 34, 34).Contains(p);
    }

    public PhotoItem? HitItem(Point p)
    {
        if (_row == null) return null;
        double stride = Cell + Gap, rel = p.X - X0;
        if (rel < 0) return null;
        int i = (int)(rel / stride);
        if (i < 0 || i >= _row.Items.Count) return null;
        double within = rel - i * stride;
        return within >= Gap / 2 && within <= Gap / 2 + Cell ? _row.Items[i] : null;
    }

    private FormattedText Text(string s, string font, double size, Brush brush, bool bold = false) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(font), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
            size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static bool _renderLogged;

    protected override void OnRender(DrawingContext dc)
    {
        try { Draw(dc); }
        catch (Exception ex)
        {
            if (!_renderLogged) { _renderLogged = true; App.LogCrash("ThumbRow.OnRender", ex); }
        }
    }

    private void Draw(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (_row == null) return;

        var res = Application.Current.Resources;
        var chip = (Brush)res["Chip"];
        var accent = (Brush)res["Accent"];
        double cell = Cell, stride = cell + Gap;
        long now = Environment.TickCount64;
        bool animate = false;
        double dimK = 0;

        void DrawCell(int i)
        {
            var it = _row.Items[i];
            var r = new Rect(X0 + i * stride + Gap / 2, Gap / 2, cell, cell);
            double a = AmountAt(i, now);
            bool dimmed = dimK > 0.002 && a <= 0.002;
            if (dimmed) dc.PushOpacity(1 - 0.38 * dimK);   // the other photos step back while one is raised
            if (a > 0.002 && Experimental.On("photos.hoverLift"))
            {
                // hovered photo slowly rises and gets a soft haze that fades out over its neighbours
                r = Lifted(r, a);
                DrawHaze(dc, r, a);
            }
            dc.DrawRoundedRectangle(chip, null, r, Radius, Radius);

            var img = it.Thumb;
            if (img != null && img.Width > 0 && img.Height > 0)
            {
                double op = it.ShownAt == 0 || !Experimental.On("photos.fadeIn") ? 1 : Math.Clamp((now - it.ShownAt) / 220.0, 0, 1);
                if (op < 1) animate = true;
                double sc = Math.Max(r.Width / img.Width, r.Height / img.Height) * (a > 0.002 && Experimental.On("photos.hoverImageZoom") ? 1 + 0.08 * a : 1), w = img.Width * sc, h = img.Height * sc;
                dc.PushClip(new RectangleGeometry(r, Radius, Radius));
                if (op < 1) dc.PushOpacity(op);
                dc.DrawImage(img, new Rect(r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h));
                if (op < 1) dc.Pop();
                dc.Pop();
            }

            if (Experimental.On("photos.fileTypeBadge"))
            {
                var ext = Path.GetExtension(it.Path).TrimStart('.').ToUpperInvariant();
                if (ext.Length > 0 && ext != "JPG" && ext != "JPEG")
                {
                    if (!_extText.TryGetValue(ext, out var eft)) _extText[ext] = eft = Text(ext, "Segoe UI Variable Text, Segoe UI", 9.5, Brushes.White, true);
                    dc.DrawRoundedRectangle(Dark, null, new Rect(r.X + 6, r.Y + 6, eft.Width + 12, 17), 8.5, 8.5);
                    dc.DrawText(eft, new Point(r.X + 12, r.Y + 6 + (17 - eft.Height) / 2));
                }
            }
            if (it.IsVideo && Experimental.On("photos.videoBadge"))
            {
                dc.DrawRoundedRectangle(Dark, null, new Rect(r.X + 6, r.Bottom - 24, 26, 18), 9, 9);
                dc.PushTransform(new TranslateTransform(r.X + 15, r.Bottom - 19.5));
                dc.DrawGeometry(Brushes.White, null, Play);
                dc.Pop();
            }
            if (it.Cloud && Experimental.On("photos.cloudBadge"))
            {
                _cloud ??= Text("\uE753", "Segoe Fluent Icons, Segoe MDL2 Assets", 11, Brushes.White);
                dc.DrawRoundedRectangle(Dark, null, new Rect(r.Right - 30, r.Y + 6, 24, 18), 9, 9);
                dc.DrawText(_cloud, new Point(r.Right - 30 + (24 - _cloud.Width) / 2, r.Y + 6 + (18 - _cloud.Height) / 2));
            }
            if (a > 0.002)
            {
                dc.PushOpacity(Math.Min(1, a));
                if (Experimental.On("photos.hoverRing"))
                    dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(0x90, 255, 255, 255)), 1.5), r, Radius, Radius);
                bool showDate = Experimental.On("photos.hoverDate"), showName = Experimental.On("photos.hoverName");
                if (showDate || showName)
                {
                    double ty = r.Bottom - 8;
                    dc.DrawRoundedRectangle(Dark, null, new Rect(r.X + 5, r.Bottom - (showDate && showName ? 40 : 26), Math.Max(10, r.Width - 10), showDate && showName ? 34 : 20), 7, 7);
                    if (showDate)
                    {
                        var ft = Text(it.Taken.ToString("d MMMM yyyy"), "Segoe UI Variable Text, Segoe UI", 11, Brushes.White);
                        ty -= ft.Height; dc.DrawText(ft, new Point(r.X + 11, ty)); ty -= 2;
                    }
                    if (showName)
                    {
                        var ft = Text(it.Name, "Segoe UI Variable Text, Segoe UI", 11, Brushes.White, true);
                        ft.MaxTextWidth = Math.Max(10, r.Width - 22); ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis;
                        ty -= ft.Height; dc.DrawText(ft, new Point(r.X + 11, ty));
                    }
                }
                if (!it.IsFav && Experimental.On("photos.hoverHeart"))
                {
                    _heartOutline ??= Text("\u2661", "Segoe UI Symbol", 16, Brushes.White);
                    dc.DrawRoundedRectangle(Dark, null, new Rect(r.Right - 31, r.Bottom - 31, 25, 25), 12.5, 12.5);
                    dc.DrawText(_heartOutline, new Point(r.Right - 31 + (25 - _heartOutline.Width) / 2, r.Bottom - 31 + (25 - _heartOutline.Height) / 2));
                }
                dc.Pop();
            }
            if (it.IsFav)
            {
                _heart ??= Text("\u2665", "Segoe UI Symbol", 16, HeartBrush);
                dc.DrawText(_heart, new Point(r.Right - _heart.Width - 7, r.Bottom - _heart.Height - 4));
            }
            if (it.IsSelected)
            {
                dc.DrawRoundedRectangle(SelFill, new Pen(accent, 3), r, Radius, Radius);
                dc.DrawEllipse(accent, null, new Point(r.X + 17, r.Y + 17), 11, 11);
                _check ??= Text("\u2713", "Segoe UI Symbol", 13, Brushes.White, true);
                dc.DrawText(_check, new Point(r.X + 17 - _check.Width / 2, r.Y + 17 - _check.Height / 2));
            }
            if (dimmed) dc.Pop();
        }

        int n = _row.Items.Count;
        var active = new List<(int Idx, double A)>();
        foreach (var k in _amt.Keys.ToList())
        {
            double av = AmountAt(k, now);
            var st = _amt[k];
            bool settled = now - st.T0 >= (st.To > st.From ? InMs : OutMs);
            if (settled && st.To <= 0) { _amt.Remove(k); continue; }
            if (settled && st.To >= 1) { _amt[k] = (1, 1, now - 100000); }
            else if (!settled) animate = true;
            if (k < n && av > 0.002) { active.Add((k, av)); if (Experimental.On("photos.hoverDimOthers")) dimK = Math.Max(dimK, av); }
        }
        var activeSet = active.Select(x => x.Idx).ToHashSet();
        for (int i = 0; i < n; i++) if (!activeSet.Contains(i)) DrawCell(i);
        foreach (var x in active.OrderBy(x => x.A)) DrawCell(x.Idx);   // raised cells last so they sit above their neighbours
        if (_amt.Count == 0 && _hover < 0) SetRaised(false);

        if (animate && !_animPending)
        {
            _animPending = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => { _animPending = false; InvalidateVisual(); }));
        }
    }
}
