using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SleekMail;

public class PhotoViewer : Grid
{
    public Func<PhotoItem, bool> DeleteOne;
    public Action<PhotoItem> FavToggle, MailOne;
    public Action Closed;

    record Meta(int W, int H, string Camera, string Taken);

    List<PhotoItem> _list = new();
    int _i, _tok;
    readonly Image _img = new() { Stretch = Stretch.Uniform, RenderTransformOrigin = new Point(0.5, 0.5) };
    readonly MediaElement _vid = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual, Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
    readonly ScaleTransform _sc = new(1, 1);
    readonly TranslateTransform _tr = new();
    readonly RotateTransform _rot = new(0);
    readonly TextBlock _title = new() { FontSize = 16, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock _sub = new() { Foreground = Dim, FontSize = 12 };
    readonly TextBlock _msg = new() { FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
    readonly Button _favBtn, _playBtn, _slideBtn;
    readonly StackPanel _infoRows = new();
    readonly Border _infoPanel;
    readonly Grid _vidBar = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(40, 0, 40, 14) };
    readonly Slider _seek = new() { Minimum = 0, Maximum = 1, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _time = new() { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = Dim };
    readonly DispatcherTimer _slide = new() { Interval = TimeSpan.FromSeconds(3) };
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(250) };
    readonly ConcurrentDictionary<string, (ImageSource img, Meta meta)> _full = new();
    readonly ConcurrentQueue<string> _fullOrder = new();
    Point _panStart; bool _panning, _seeking;

    public PhotoViewer()
    {
        Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x0E, 0x0E, 0x10));
        Focusable = true;
        TextElement.SetForeground(this, Brushes.White);
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition());
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // top bar
        var back = IB("\uE72B", "Terug (Esc)", (_, _) => Close());
        back.Margin = new Thickness(0, 0, 12, 0);
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(_title); names.Children.Add(_sub);
        var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        _favBtn = IB("\u2661", "Favoriet (F)", (_, _) => { if (Cur != null) { FavToggle?.Invoke(Cur); UpdateFav(); } });
        ((TextBlock)_favBtn.Content).FontFamily = new FontFamily("Segoe UI Symbol");
        _slideBtn = IB("\uE768", "Diavoorstelling (spatie)", (_, _) => ToggleSlide());
        acts.Children.Add(_favBtn);
        acts.Children.Add(IB("\uE946", "Info (I)", (_, _) => _infoPanel.Visibility = _infoPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible));
        acts.Children.Add(IB("\uE7AD", "Draaien (R)", (_, _) => _rot.Angle = (_rot.Angle + 90) % 360));
        acts.Children.Add(_slideBtn);
        acts.Children.Add(IB("\uE715", "Versturen per mail", (_, _) => { if (Cur != null) MailOne?.Invoke(Cur); }));
        acts.Children.Add(IB("\uE74E", "Opslaan als…", (_, _) => SaveAs()));
        acts.Children.Add(IB("\uE838", "Tonen in map", (_, _) => { if (Cur != null) Process.Start("explorer.exe", $"/select,\"{Cur.Path}\""); }));
        acts.Children.Add(IB("\uE74D", "Verwijderen (Del)", (_, _) => DeleteCurrent()));
        var top = new DockPanel { Margin = new Thickness(18, 14, 18, 8), LastChildFill = true };
        DockPanel.SetDock(back, Dock.Left); DockPanel.SetDock(acts, Dock.Right);
        top.Children.Add(back); top.Children.Add(acts); top.Children.Add(names);
        SetRow(top, 0); Children.Add(top);

        // stage
        _img.RenderTransform = new TransformGroup { Children = { _rot, _sc, _tr } };
        RenderOptions.SetBitmapScalingMode(_img, BitmapScalingMode.HighQuality);
        var stage = new Grid { ClipToBounds = true, Background = Brushes.Transparent };
        _stage = stage;
        stage.Children.Add(_img); stage.Children.Add(_vid); stage.Children.Add(_msg);
        var prev = NavButton("‹", -1); prev.HorizontalAlignment = HorizontalAlignment.Left;
        var next = NavButton("›", 1); next.HorizontalAlignment = HorizontalAlignment.Right;
        stage.Children.Add(prev); stage.Children.Add(next);
        _infoPanel = new Border
        {
            Width = 290, HorizontalAlignment = HorizontalAlignment.Right, Visibility = Visibility.Collapsed,
            Background = new SolidColorBrush(Color.FromArgb(0xE0, 0x1C, 0x1C, 0x1E)), Padding = new Thickness(18),
            Child = new ScrollViewer { Content = _infoRows }
        };
        stage.Children.Add(_infoPanel);
        SetRow(stage, 1); Children.Add(stage);

        stage.MouseWheel += (_, e) => { ZoomAt(e.GetPosition(stage), e.Delta > 0 ? 1.22 : 1 / 1.22); e.Handled = true; };
        stage.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount == 2) { if (_sc.ScaleX > 1.05) ZoomTo(1, 0, 0); else ZoomAt(e.GetPosition(stage), 2.5 / Math.Max(1, _sc.ScaleX)); return; }
            if (_sc.ScaleX > 1.01) { _panning = true; _panStart = e.GetPosition(stage); stage.CaptureMouse(); }
        };
        stage.MouseMove += (s, e) =>
        {
            if (!_panning) return;
            var p = e.GetPosition(stage);
            _tr.X += p.X - _panStart.X; _tr.Y += p.Y - _panStart.Y; _panStart = p;
        };
        stage.MouseLeftButtonUp += (s, e) => { _panning = false; stage.ReleaseMouseCapture(); };

        // video bar
        _playBtn = IB("\uE769", "Afspelen / pauzeren", (_, _) => TogglePlay()); _playBtn.Margin = new Thickness(0, 0, 10, 0);
        _vidBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _vidBar.ColumnDefinitions.Add(new ColumnDefinition());
        _vidBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        SetColumn(_seek, 1); SetColumn(_time, 2);
        _vidBar.Children.Add(_playBtn); _vidBar.Children.Add(_seek); _vidBar.Children.Add(_time);
        SetRow(_vidBar, 2); Children.Add(_vidBar);
        _seek.PreviewMouseDown += (_, _) => _seeking = true;
        _seek.PreviewMouseUp += (_, _) => { _vid.Position = TimeSpan.FromSeconds(_seek.Value); _seeking = false; };
        _vid.MediaOpened += (_, _) =>
        {
            if (_vid.NaturalDuration.HasTimeSpan) _seek.Maximum = Math.Max(1, _vid.NaturalDuration.TimeSpan.TotalSeconds);
            _msg.Visibility = Visibility.Collapsed;
        };
        _vid.MediaFailed += (_, e) =>
        {
            _msg.Text = "Deze video kan niet worden afgespeeld (codec ontbreekt?). Gebruik 'Tonen in map' om hem extern te openen.";
            _msg.Visibility = Visibility.Visible;
        };
        _vid.MediaEnded += (_, _) => { _vid.Position = TimeSpan.Zero; _vid.Pause(); SetG(_playBtn, "\uE768"); };
        _tick.Tick += (_, _) =>
        {
            if (_vid.Visibility != Visibility.Visible || _seeking) return;
            _seek.Value = Math.Min(_seek.Maximum, _vid.Position.TotalSeconds);
            _time.Text = $"{_vid.Position:mm\\:ss}";
        };
        _slide.Tick += (_, _) => Step(1, true);

        PreviewKeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Escape: Close(); break;
                case Key.Left: Step(-1); break;
                case Key.Right: Step(1); break;
                case Key.Space: if (Cur?.IsVideo == true) TogglePlay(); else ToggleSlide(); break;
                case Key.Delete: DeleteCurrent(); break;
                case Key.F: if (Cur != null) { FavToggle?.Invoke(Cur); UpdateFav(); } break;
                case Key.I: _infoPanel.Visibility = _infoPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; break;
                case Key.R: _rot.Angle = (_rot.Angle + 90) % 360; break;
                case Key.Home: _i = 0; Show(); break;
                case Key.End: _i = _list.Count - 1; Show(); break;
                default: return;
            }
            e.Handled = true;
        };
    }

    static Button VB(string text, RoutedEventHandler click)
    {
        var b = PUI.B(text, click);
        b.Foreground = Brushes.White;
        b.Background = new SolidColorBrush(Color.FromArgb(0x26, 255, 255, 255));
        return b;
    }

    static Button IB(string glyph, string tip, RoutedEventHandler click, double size = 16)
    {
        var b = VB("", click);
        b.Content = new TextBlock { Text = glyph, FontFamily = PUI.Icons, FontSize = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        b.ToolTip = tip;
        b.Padding = new Thickness(11, 8, 11, 8);
        b.Margin = new Thickness(3, 0, 3, 0);
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        return b;
    }

    static void SetG(Button b, string glyph) { if (b.Content is TextBlock t) t.Text = glyph; }

    static readonly Brush Dim = new SolidColorBrush(Color.FromArgb(0xB4, 255, 255, 255));

    PhotoItem Cur => _i >= 0 && _i < _list.Count ? _list[_i] : null;

    Button NavButton(string glyph, int dir)
    {
        var b = IB(glyph == "‹" ? "\uE76B" : "\uE76C", dir < 0 ? "Vorige (←)" : "Volgende (→)", (_, _) => Step(dir), 18);
        b.Width = 46; b.Height = 46; b.Padding = new Thickness(0);
        b.Margin = new Thickness(14, 0, 14, 0);
        b.VerticalAlignment = VerticalAlignment.Center;
        b.Background = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0));
        b.Opacity = .85;
        return b;
    }

    // ---------------------------------------------------------------- open / close
    public void Open(List<PhotoItem> list, int index)
    {
        _list = new List<PhotoItem>(list); _i = index;
        try { _cap = (int)Math.Clamp(SystemParameters.PrimaryScreenWidth * VisualTreeHelper.GetDpi(this).DpiScaleX, 3000, 7680); } catch { _cap = 3840; }
        Visibility = Visibility.Visible;
        if (Experimental.On("photos.viewerFadeIn"))
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(190)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        _tick.Start();
        Focus();
        Show();
    }

    public void Close()
    {
        _slide.Stop(); _tick.Stop(); StopVideo();
        SetG(_slideBtn, "\uE768");
        if (!Experimental.On("photos.viewerFadeIn")) { Visibility = Visibility.Collapsed; Closed?.Invoke(); return; }
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(130)) { FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) => { BeginAnimation(OpacityProperty, null); Opacity = 1; Visibility = Visibility.Collapsed; Closed?.Invoke(); };
        BeginAnimation(OpacityProperty, fade);
    }

    void Step(int d, bool skipVideos = false)
    {
        if (_list.Count == 0) return;
        int n = _list.Count, i = _i;
        for (int k = 0; k < n; k++)
        {
            i = (i + d + n) % n;
            if (!skipVideos || !_list[i].IsVideo) break;
        }
        if (!skipVideos && (_i + d < 0 || _i + d >= n)) return;
        _i = i; Show();
    }

    // ---------------------------------------------------------------- display
    async void Show()
    {
        var p = Cur;
        if (p == null) { Close(); return; }
        int tok = ++_tok;
        _title.Text = p.Name;
        _sub.Text = $"{p.Taken:f} · {_i + 1} van {_list.Count}";
        UpdateFav(); ResetZoom(); _rot.Angle = 0;
        _msg.Visibility = Visibility.Collapsed;
        StopVideo();
        _infoRows.Children.Clear();
        AddInfo("Naam", p.Name); AddInfo("Datum", p.Taken.ToString("f")); AddInfo("Grootte", $"{p.Size / 1048576.0:0.0} MB");
        AddInfo("Map", System.IO.Path.GetDirectoryName(p.Path));
        if (p.IsVideo)
        {
            _img.Visibility = Visibility.Collapsed; _vid.Visibility = Visibility.Visible; _vidBar.Visibility = Visibility.Visible;
            if (p.Cloud) { _msg.Text = "Downloaden van iCloud…"; _msg.Visibility = Visibility.Visible; }
            _vid.Source = new Uri(p.Path); _vid.Play(); SetG(_playBtn, "\uE769");
            return;
        }
        _vid.Visibility = Visibility.Collapsed; _vidBar.Visibility = Visibility.Collapsed; _img.Visibility = Visibility.Visible;
        _img.Source = ThumbService.Peek(p);
        if (!_full.TryGetValue(p.Path, out var hit))
        {
            if (p.Cloud) { _msg.Text = "Downloaden van iCloud…"; _msg.Visibility = Visibility.Visible; }
            try { hit = await Task.Run(() => LoadFull(p.Path, _cap)); Remember(p.Path, hit); }
            catch
            {
                if (tok != _tok) return;
                _msg.Text = p.Name.EndsWith(".heic", StringComparison.OrdinalIgnoreCase) || p.Name.EndsWith(".heif", StringComparison.OrdinalIgnoreCase)
                    ? "HEIC kan niet worden weergegeven. Installeer 'HEIF-afbeeldingsextensies' en 'HEVC-video-extensies' uit de Microsoft Store."
                    : "Deze afbeelding kan niet worden geladen.";
                _msg.Visibility = Visibility.Visible;
                return;
            }
        }
        if (tok != _tok) return;
        _img.Source = hit.img; _msg.Visibility = Visibility.Collapsed;
        _img.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(170)));
        if (hit.meta != null)
        {
            AddInfo("Afmetingen", $"{hit.meta.W} × {hit.meta.H}");
            if (!string.IsNullOrWhiteSpace(hit.meta.Camera)) AddInfo("Camera", hit.meta.Camera);
            if (!string.IsNullOrWhiteSpace(hit.meta.Taken)) AddInfo("Opgenomen", hit.meta.Taken);
        }
        Preload(_i + 1); Preload(_i - 1); Preload(_i + 2);
    }

    void AddInfo(string k, string v)
    {
        if (string.IsNullOrWhiteSpace(v)) return;
        _infoRows.Children.Add(new TextBlock { Text = k, Foreground = Dim, FontSize = 11.5, Margin = new Thickness(0, 10, 0, 2) });
        _infoRows.Children.Add(new TextBlock { Text = v, TextWrapping = TextWrapping.Wrap });
    }

    void UpdateFav()
    {
        if (_favBtn.Content is not TextBlock t) return;
        bool f = Cur?.IsFav == true;
        t.Text = f ? "\u2665" : "\u2661";
        t.Foreground = f ? new SolidColorBrush(Color.FromRgb(0xFF, 0x37, 0x5F)) : Brushes.White;
    }

    void Remember(string path, (ImageSource, Meta) r)
    {
        if (_full.TryAdd(path, r))
        {
            _fullOrder.Enqueue(path);
            while (_full.Count > 4 && _fullOrder.TryDequeue(out var old)) _full.TryRemove(old, out _);
        }
    }

    void Preload(int idx)
    {
        if (idx < 0 || idx >= _list.Count) return;
        var p = _list[idx];
        if (p.IsVideo || p.Cloud || _full.ContainsKey(p.Path)) return;
        _ = Task.Run(() => { try { Remember(p.Path, LoadFull(p.Path, _cap)); } catch { } });
    }

    int _cap = 3840;
    Grid _stage = null!;

    static (ImageSource img, Meta meta) LoadFull(string path, int cap)
    {
        var uri = new Uri(path);
        var dec = BitmapDecoder.Create(uri, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
        var fr = dec.Frames[0];
        int pw = fr.PixelWidth, ph = fr.PixelHeight, ori = 1;
        string cam = null, dt = null;
        if (fr.Metadata is BitmapMetadata md)
        {
            try { cam = string.Join(" ", new[] { md.CameraManufacturer, md.CameraModel }.Where(x => !string.IsNullOrWhiteSpace(x))); } catch { }
            try { dt = md.DateTaken; } catch { }
            try { if (md.GetQuery("/app1/ifd/{ushort=274}") is ushort u) ori = u; } catch { }
        }
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        if (pw > cap) bi.DecodePixelWidth = cap;
        bi.UriSource = uri;
        bi.EndInit(); bi.Freeze();
        ImageSource img = bi;
        int angle = ori switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 };
        if (angle != 0)
        {
            var tb = new TransformedBitmap(bi, new RotateTransform(angle)); tb.Freeze(); img = tb;
            if (angle != 180) (pw, ph) = (ph, pw);
        }
        return (img, new Meta(pw, ph, cam, dt));
    }

    // ---------------------------------------------------------------- zoom, video, slideshow
    static void Animate(Animatable a, DependencyProperty dp, double to)
    {
        double from = (double)a.GetValue(dp);
        a.BeginAnimation(dp, null);
        a.SetValue(dp, to);
        if (Math.Abs(from - to) < 0.001 || !Experimental.On("photos.viewerZoomAnim")) return;
        a.BeginAnimation(dp, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(190))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        });
    }

    void ZoomTo(double scale, double tx, double ty)
    {
        Animate(_sc, ScaleTransform.ScaleXProperty, scale);
        Animate(_sc, ScaleTransform.ScaleYProperty, scale);
        Animate(_tr, TranslateTransform.XProperty, tx);
        Animate(_tr, TranslateTransform.YProperty, ty);
    }

    /// <summary>Zooms towards the mouse position, so the point under the cursor stays under the cursor.</summary>
    void ZoomAt(Point m, double factor)
    {
        double s1 = _sc.ScaleX, s2 = Math.Clamp(s1 * factor, 1, 8);
        if (Math.Abs(s2 - s1) < 0.0001) return;
        if (s2 <= 1.001) { ZoomTo(1, 0, 0); return; }
        double mx = m.X - _stage.ActualWidth / 2, my = m.Y - _stage.ActualHeight / 2, k = s2 / s1;
        ZoomTo(s2, mx - k * (mx - _tr.X), my - k * (my - _tr.Y));
    }

    void ResetZoom()
    {
        _sc.BeginAnimation(ScaleTransform.ScaleXProperty, null); _sc.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _tr.BeginAnimation(TranslateTransform.XProperty, null); _tr.BeginAnimation(TranslateTransform.YProperty, null);
        _sc.ScaleX = _sc.ScaleY = 1; _tr.X = 0; _tr.Y = 0;
    }

    void TogglePlay()
    {
        if ((_playBtn.Content as TextBlock)?.Text == "\uE769") { _vid.Pause(); SetG(_playBtn, "\uE768"); }
        else { _vid.Play(); SetG(_playBtn, "\uE769"); }
    }

    void StopVideo()
    {
        try { _vid.Stop(); _vid.Source = null; } catch { }
        _seek.Value = 0; _time.Text = "";
    }

    void ToggleSlide()
    {
        if (_slide.IsEnabled) { _slide.Stop(); SetG(_slideBtn, "\uE768"); }
        else { { _slide.Interval = TimeSpan.FromSeconds(Math.Clamp(Db.Settings.SlideshowSeconds, 1, 30)); _slide.Start(); }; SetG(_slideBtn, "\uE769"); }
    }

    // ---------------------------------------------------------------- file actions
    void SaveAs()
    {
        var p = Cur; if (p == null) return;
        var d = new Microsoft.Win32.SaveFileDialog { FileName = p.Name };
        if (d.ShowDialog() != true) return;
        try { File.Copy(p.Path, d.FileName, true); } catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    void DeleteCurrent()
    {
        var p = Cur; if (p == null) return;
        if (DeleteOne?.Invoke(p) != true) return;
        _list.Remove(p);
        if (_list.Count == 0) { Close(); return; }
        if (_i >= _list.Count) _i = _list.Count - 1;
        Show();
    }
}
