using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SleekMail;

/// <summary>
/// Experimental moving background: a slow Ken-Burns slideshow of high-quality public photos behind the whole window,
/// with an optional soft blur (pre-rendered once, so it costs nothing per frame) and a dimming layer.
/// </summary>
public sealed class BackgroundLayer : Panel
{
    public static BackgroundLayer? Instance { get; private set; }

    private static readonly HttpClient Http = CreateHttp();
    private static readonly int[] PicsumIds = { 10, 11, 15, 16, 17, 18, 19, 28, 29, 37, 39, 42, 43, 47, 48, 57, 58, 59, 76, 77, 88, 90, 100, 102, 103, 110, 111, 114, 116, 122, 129, 133, 142, 143, 152, 164, 169, 175, 177, 178, 188, 190, 200, 204, 211, 214, 216, 218, 219, 220 };

    private readonly Image[] _img = { new Image(), new Image() };
    private readonly Border _dim = new() { IsHitTestVisible = false };
    private readonly DispatcherTimer _timer = new();
    private readonly DispatcherTimer _touch = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly Random _rnd = new();
    private readonly List<string> _files = new();
    private List<int> _order = new();
    private int _pos = -1, _front = 1;
    private CancellationTokenSource? _cts;
    private Window? _owner;
    private string _loadedKey = "";
    private string _shownPath = "";
    private bool _paused;
    private bool _busy;

    public string Status { get; private set; } = "";

    private static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(120), MaxResponseContentBufferSize = 40_000_000 };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("SleekMail/5.4 (personal desktop app)");
        return h;
    }

    public static string CacheDir => Path.Combine(App.DataDir, "backgrounds");

    public BackgroundLayer()
    {
        Instance = this;
        IsHitTestVisible = false;
        ClipToBounds = true;
        Visibility = Visibility.Collapsed;
        foreach (var img in _img)
        {
            img.Stretch = Stretch.UniformToFill;
            img.Opacity = 0;
            img.IsHitTestVisible = false;
            img.RenderTransformOrigin = new Point(0.5, 0.5);
            img.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1), new TranslateTransform() } };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            Children.Add(img);
        }
        Children.Add(_dim);
        _timer.Tick += async (_, _) => await ShowNextAsync();
        _touch.Tick += async (_, _) => { _touch.Stop(); await ShowCurrentAsync(); };
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement c in InternalChildren) c.Measure(new Size(0, 0));
        return new Size(0, 0);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement c in InternalChildren) c.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
        return finalSize;
    }

    /// <summary>Connects the layer to the main window so it can pause while the window is minimised or hidden.</summary>
    public void Attach(Window owner)
    {
        _owner = owner;
        owner.StateChanged += (_, _) => UpdateRunState();
        owner.IsVisibleChanged += (_, _) => UpdateRunState();
        Apply();
    }

    private void UpdateRunState()
    {
        bool hidden = _owner == null || !_owner.IsVisible || _owner.WindowState == WindowState.Minimized;
        if (hidden == _paused) return;
        _paused = hidden;
        if (!Experimental.On("app.movingBackground")) return;
        if (hidden) { _timer.Stop(); Visibility = Visibility.Collapsed; }
        else { Visibility = Visibility.Visible; _timer.Start(); }
    }

    private static Color TintColor()
    {
        var t = Db.Settings.BgTint ?? "auto";
        if (t.Equals("auto", StringComparison.OrdinalIgnoreCase)) return App.IsDark ? Color.FromRgb(0, 0, 0) : Color.FromRgb(255, 255, 255);
        try { return (Color)ColorConverter.ConvertFromString(t); } catch { return Colors.Black; }
    }

    private void ApplyVisuals()
    {
        var s = Db.Settings;
        Opacity = Math.Clamp(s.BgOpacity, 0.05, 1);
        var c = TintColor();
        _dim.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(s.BgDim * 255, 0, 255), c.R, c.G, c.B));
    }

    private string SourceKey()
    {
        var s = Db.Settings;
        return string.Join("|", s.BgSource, s.BgQuality, s.BgFolder, s.BgUrls, s.BgNasaKey, Loc.Lang);
    }

    /// <summary>Applies the current settings (on/off, source, look).</summary>
    public void Apply()
    {
        try
        {
            bool on = Experimental.On("app.movingBackground") && !Db.Settings.HighContrast;
            if (!on) { Stop(); return; }
            Visibility = _paused ? Visibility.Collapsed : Visibility.Visible;
            ApplyVisuals();
            var key = SourceKey();
            if (key != _loadedKey || _files.Count == 0)
            {
                _loadedKey = key;
                _ = ReloadAsync();
            }
            else
            {
                _timer.Interval = TimeSpan.FromSeconds(Math.Clamp(Db.Settings.BgInterval, 8, 3600));
                if (!_paused) _timer.Start();
            }
        }
        catch (Exception ex) { App.LogCrash("Background.Apply", ex); }
    }

    /// <summary>Cheap update for slider changes: opacity and dimming right away, blur / motion after a short pause.</summary>
    public void Touch()
    {
        if (!Experimental.On("app.movingBackground")) return;
        ApplyVisuals();
        _timer.Interval = TimeSpan.FromSeconds(Math.Clamp(Db.Settings.BgInterval, 8, 3600));
        _touch.Stop();
        _touch.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        _touch.Stop();
        _cts?.Cancel();
        Visibility = Visibility.Collapsed;
        foreach (var img in _img) { img.BeginAnimation(OpacityProperty, null); img.Opacity = 0; img.Source = null; }
        _shownPath = "";
    }

    public async void NextNow()
    {
        if (!Experimental.On("app.movingBackground")) return;
        await ShowNextAsync();
        if (!_paused) { _timer.Stop(); _timer.Start(); }
    }

    public async void Refresh()
    {
        _loadedKey = "";
        _files.Clear();
        Apply();
        await Task.CompletedTask;
    }

    public static string CacheText()
    {
        long total = 0;
        try { if (Directory.Exists(CacheDir)) total = new DirectoryInfo(CacheDir).EnumerateFiles().Sum(f => f.Length); } catch { }
        return (total / 1048576.0).ToString("0.0") + " MB";
    }

    public static void ClearCache()
    {
        try { if (Directory.Exists(CacheDir)) Directory.Delete(CacheDir, true); } catch { }
    }

    // ---------------------------------------------------------------- sources

    private async Task ReloadAsync()
    {
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        var ct = cts.Token;
        Status = Loc.T("Achtergronden ophalen…");
        try
        {
            _files.Clear();
            _order.Clear();
            _pos = -1;
            var s = Db.Settings;

            if (s.BgSource == "folder")
            {
                if (!string.IsNullOrWhiteSpace(s.BgFolder) && Directory.Exists(s.BgFolder))
                {
                    var exts = new[] { ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".gif" };
                    _files.AddRange(Directory.EnumerateFiles(s.BgFolder, "*.*", SearchOption.AllDirectories)
                        .Where(f => exts.Contains(Path.GetExtension(f).ToLowerInvariant())).Take(300));
                }
            }
            else
            {
                // pictures that are already on disk can be shown immediately
                var urls = await ListUrlsAsync(ct);
                foreach (var u in urls)
                {
                    ct.ThrowIfCancellationRequested();
                    var local = CachePath(u);
                    if (File.Exists(local) && new FileInfo(local).Length > 20000) _files.Add(local);
                }
                if (_files.Count > 0) { Status = _files.Count + " " + Loc.T("afbeeldingen"); await ShowNextAsync(); Restart(); }
                foreach (var u in urls)
                {
                    ct.ThrowIfCancellationRequested();
                    var local = CachePath(u);
                    if (_files.Contains(local)) continue;
                    var got = await DownloadAsync(u, local, ct);
                    if (got == null) continue;
                    _files.Add(got);
                    Status = _files.Count + " " + Loc.T("afbeeldingen");
                    if (_files.Count == 1) { await ShowNextAsync(); Restart(); }
                }
                PruneCache();
            }

            if (_files.Count == 0) { Status = Loc.T("Geen afbeeldingen gevonden"); return; }
            Status = _files.Count + " " + Loc.T("afbeeldingen");
            if (_shownPath.Length == 0) await ShowNextAsync();
            Restart();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Status = ex.Message;
            App.LogCrash("Background.Reload", ex);
        }
    }

    private void Restart()
    {
        _timer.Interval = TimeSpan.FromSeconds(Math.Clamp(Db.Settings.BgInterval, 8, 3600));
        _timer.Stop();
        if (!_paused && Experimental.On("app.movingBackground")) _timer.Start();
    }

    private async Task<List<string>> ListUrlsAsync(CancellationToken ct)
    {
        var s = Db.Settings;
        bool uhd = s.BgQuality != "hd";
        var urls = new List<string>();
        switch (s.BgSource)
        {
            case "picsum":
                foreach (var id in PicsumIds.OrderBy(_ => _rnd.Next()).Take(16))
                    urls.Add("https://picsum.photos/id/" + id + "/" + (uhd ? "3840/2160" : "1920/1080") + ".jpg");
                break;
            case "nasa":
            {
                var topics = new[] { "nebula", "galaxy", "earth from space", "aurora", "hubble", "webb telescope", "milky way", "solar eclipse", "mars surface", "moon surface" };
                foreach (var topic in topics.OrderBy(_ => _rnd.Next()).Take(3))
                {
                    try
                    {
                        var json = await Http.GetStringAsync("https://images-api.nasa.gov/search?media_type=image&page_size=40&year_start=2008&q=" + Uri.EscapeDataString(topic), ct);
                        using var doc = JsonDocument.Parse(json);
                        var found = new List<string>();
                        foreach (var it in doc.RootElement.GetProperty("collection").GetProperty("items").EnumerateArray())
                        {
                            var data = it.GetProperty("data")[0];
                            if (data.GetProperty("media_type").GetString() != "image") continue;
                            var nid = data.GetProperty("nasa_id").GetString();
                            if (string.IsNullOrEmpty(nid) || nid.Contains(' ')) continue;
                            if (it.TryGetProperty("links", out var lk) && lk.GetArrayLength() > 0 && lk[0].TryGetProperty("width", out var lw) && lk[0].TryGetProperty("height", out var lh) && lw.GetInt32() < lh.GetInt32() * 1.2) continue;
                            found.Add("https://images-assets.nasa.gov/image/" + nid + "/" + nid + (uhd ? "~orig.jpg" : "~large.jpg"));
                        }
                        urls.AddRange(found.OrderBy(_ => _rnd.Next()).Take(6));
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { }
                }
                break;
            }
            case "wiki":
            {
                var api = "https://commons.wikimedia.org/w/api.php?action=query&generator=categorymembers&gcmtitle=Category:Featured_pictures_on_Wikimedia_Commons&gcmtype=file&gcmlimit=60&prop=imageinfo&iiprop=url|size&iiurlwidth=" + (uhd ? 3840 : 1920) + "&format=json&origin=*";
                var json = await Http.GetStringAsync(api, ct);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("query", out var q) && q.TryGetProperty("pages", out var pages))
                {
                    var found = new List<string>();
                    foreach (var p in pages.EnumerateObject())
                    {
                        if (!p.Value.TryGetProperty("imageinfo", out var ii) || ii.GetArrayLength() == 0) continue;
                        var info = ii[0];
                        if (info.TryGetProperty("width", out var w) && info.TryGetProperty("height", out var h) && w.GetInt32() < h.GetInt32()) continue;   // landscape only
                        if (info.TryGetProperty("thumburl", out var tu) && tu.GetString() is { Length: > 0 } t) found.Add(t);
                    }
                    urls.AddRange(found.OrderBy(_ => _rnd.Next()).Take(14));
                }
                break;
            }
            case "urls":
                urls.AddRange((s.BgUrls ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim()).Where(l => l.StartsWith("http", StringComparison.OrdinalIgnoreCase)).Take(60));
                break;
            default:   // bing
            {
                var mkt = Loc.Lang == "nl" ? "nl-NL" : Loc.Lang == "fr" ? "fr-FR" : "en-US";
                var json = await Http.GetStringAsync("https://www.bing.com/HPImageArchive.aspx?format=js&idx=0&n=8&mkt=" + mkt, ct);
                using var doc = JsonDocument.Parse(json);
                foreach (var im in doc.RootElement.GetProperty("images").EnumerateArray())
                    if (im.TryGetProperty("urlbase", out var ub) && ub.GetString() is { Length: > 0 } b)
                        urls.Add("https://www.bing.com" + b + (uhd ? "_UHD.jpg" : "_1920x1080.jpg"));
                break;
            }
        }
        return urls;
    }

    private static string CachePath(string url)
    {
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(url))).Substring(0, 16).ToLowerInvariant();
        return Path.Combine(CacheDir, hash + ".img");
    }

    private static async Task<string?> DownloadAsync(string url, string path, CancellationToken ct)
    {
        try
        {
            Directory.CreateDirectory(CacheDir);
            byte[] bytes;
            try { bytes = await Http.GetByteArrayAsync(url, ct); }
            catch (OperationCanceledException) { throw; }
            catch when (url.Contains("~orig.")) { bytes = await Http.GetByteArrayAsync(url.Replace("~orig.", "~large."), ct); }
            if (bytes.Length < 20000) return null;
            var tmp = path + ".part";
            await File.WriteAllBytesAsync(tmp, bytes, ct);
            File.Move(tmp, path, true);
            return path;
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }

    private static void PruneCache()
    {
        try
        {
            var files = new DirectoryInfo(CacheDir).GetFiles("*.img").OrderByDescending(f => f.LastWriteTimeUtc).ToList();
            foreach (var f in files.Skip(60)) try { f.Delete(); } catch { }
        }
        catch { }
    }

    // ---------------------------------------------------------------- showing pictures

    private static Task<BitmapSource?> DecodeAsync(string path, bool blurred)
    {
        return Task.Run<BitmapSource?>(() =>
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bi.DecodePixelWidth = blurred ? 1920 : (Db.Settings.BgQuality == "hd" ? 1920 : 3840);
                bi.UriSource = new Uri(path);
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        });
    }

    /// <summary>Renders a gaussian blur once into a bitmap, so the slow motion afterwards costs almost nothing.</summary>
    private static BitmapSource Blur(BitmapSource src, double radius)
    {
        int w = Math.Min(src.PixelWidth, 1920);
        int h = Math.Max(1, (int)Math.Round(w * (double)src.PixelHeight / src.PixelWidth));
        double pad = radius * 2;
        var img = new Image
        {
            Source = src, Stretch = Stretch.Fill, Width = w + 2 * pad, Height = h + 2 * pad,
            Effect = new BlurEffect { Radius = radius, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Quality }
        };
        var host = new Canvas { Width = w, Height = h, ClipToBounds = true };
        Canvas.SetLeft(img, -pad);
        Canvas.SetTop(img, -pad);
        host.Children.Add(img);
        host.Measure(new Size(w, h));
        host.Arrange(new Rect(0, 0, w, h));
        host.UpdateLayout();
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(host);
        rtb.Freeze();
        return rtb;
    }

    private async Task ShowNextAsync()
    {
        if (_busy || _files.Count == 0) return;
        _pos++;
        if (_order.Count != _files.Count || _pos >= _order.Count)
        {
            _order = Enumerable.Range(0, _files.Count).ToList();
            if (Db.Settings.BgShuffle) _order = _order.OrderBy(_ => _rnd.Next()).ToList();
            _pos = 0;
        }
        await ShowAsync(_files[_order[_pos]]);
    }

    private async Task ShowCurrentAsync()
    {
        if (_shownPath.Length == 0) { await ShowNextAsync(); return; }
        await ShowAsync(_shownPath, instant: true);
    }

    private async Task ShowAsync(string path, bool instant = false)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            double blur = Math.Clamp(Db.Settings.BgBlur, 0, 40);
            var src = await DecodeAsync(path, blur > 0.4);
            if (src == null) return;
            if (blur > 0.4) src = Blur(src, blur);

            var old = _img[_front];
            _front = 1 - _front;
            var next = _img[_front];
            next.Source = src;
            _shownPath = path;

            double fade = instant ? 0.4 : Math.Clamp(Db.Settings.BgFade, 0.3, 10);
            double life = Math.Clamp(Db.Settings.BgInterval, 8, 3600) + fade + 2;
            StartMotion(next, life);
            next.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromSeconds(fade)) { FillBehavior = FillBehavior.HoldEnd });
            var fadeOut = new DoubleAnimation(old.Opacity, 0, TimeSpan.FromSeconds(fade)) { FillBehavior = FillBehavior.HoldEnd };
            fadeOut.Completed += (_, _) =>
            {
                if (!ReferenceEquals(old, _img[_front])) { old.BeginAnimation(OpacityProperty, null); old.Opacity = 0; old.Source = null; }
            };
            old.BeginAnimation(OpacityProperty, fadeOut);
        }
        catch (Exception ex) { App.LogCrash("Background.Show", ex); }
        finally { _busy = false; }
    }

    private void StartMotion(Image img, double seconds)
    {
        var tg = (TransformGroup)img.RenderTransform;
        var sc = (ScaleTransform)tg.Children[0];
        var tr = (TranslateTransform)tg.Children[1];
        foreach (var dp in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) sc.BeginAnimation(dp, null);
        tr.BeginAnimation(TranslateTransform.XProperty, null);
        tr.BeginAnimation(TranslateTransform.YProperty, null);

        double k = Math.Clamp(Db.Settings.BgMotion, 0, 3);
        string mode = Db.Settings.BgMotionStyle ?? "kenburns";
        sc.ScaleX = sc.ScaleY = 1; tr.X = tr.Y = 0;
        if (mode == "none" || k <= 0.01) return;

        double w = ActualWidth > 50 ? ActualWidth : 1600, h = ActualHeight > 50 ? ActualHeight : 900;
        double z = 0.06 * k;
        double s0, s1, fx, fy, tx, ty;
        double Dir() => _rnd.Next(2) == 0 ? -1 : 1;
        if (mode == "zoom")
        {
            s0 = 1.0; s1 = 1.0 + z * 1.8;
            fx = fy = tx = ty = 0;
        }
        else if (mode == "drift")
        {
            s0 = s1 = 1.0 + z;
            double ax = z * w / 2 * 0.95;
            double d = Dir();
            fx = -ax * d; tx = ax * d; fy = ty = (_rnd.NextDouble() - 0.5) * z * h * 0.4;
        }
        else
        {
            bool zoomIn = _rnd.Next(2) == 0;
            double a = 1.0 + z * 0.15, b = 1.0 + z * 1.4;
            s0 = zoomIn ? a : b; s1 = zoomIn ? b : a;
            double minS = Math.Min(s0, s1);
            double ax = (minS - 1) * w / 2 * 0.9, ay = (minS - 1) * h / 2 * 0.9;
            fx = (_rnd.NextDouble() * 2 - 1) * ax; fy = (_rnd.NextDouble() * 2 - 1) * ay;
            tx = (_rnd.NextDouble() * 2 - 1) * ax; ty = (_rnd.NextDouble() * 2 - 1) * ay;
        }

        var dur = TimeSpan.FromSeconds(seconds);
        DoubleAnimation Anim(double from, double to) => new(from, to, dur) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.HoldEnd };
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(s0, s1));
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(s0, s1));
        tr.BeginAnimation(TranslateTransform.XProperty, Anim(fx, tx));
        tr.BeginAnimation(TranslateTransform.YProperty, Anim(fy, ty));
    }
}
