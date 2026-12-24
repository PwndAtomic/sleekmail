using System.Collections.Concurrent;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SleekMail;

public class PhotoItem : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler PropertyChanged;
    void N(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    bool _fav, _sel, _cloud;
    double _cell = 120;
    public volatile bool Loading;
    public volatile bool Failed;
    public long LastRequest;
    public long ShownAt;

    public string Path { get; init; } = "";
    public string Rel { get; init; } = "";
    public string Name { get; init; } = "";
    public DateTime Taken { get; init; }
    public long Size { get; init; }
    public bool IsVideo { get; init; }
    public bool Cloud { get => _cloud; set { if (_cloud == value) return; _cloud = value; N(nameof(Cloud)); N(nameof(CloudVis)); } }
    public bool IsFav { get => _fav; set { if (_fav == value) return; _fav = value; N(nameof(IsFav)); N(nameof(FavVis)); } }
    public bool IsSelected { get => _sel; set { if (_sel == value) return; _sel = value; N(nameof(IsSelected)); N(nameof(SelVis)); } }
    public double Cell { get => _cell; set { if (Math.Abs(_cell - value) < 0.5) return; _cell = value; N(nameof(Cell)); } }
    public ImageSource Thumb => ThumbService.TryGet(this);
    public Visibility VideoVis => IsVideo ? Visibility.Visible : Visibility.Collapsed;
    public Visibility CloudVis => _cloud ? Visibility.Visible : Visibility.Collapsed;
    public Visibility FavVis => _fav ? Visibility.Visible : Visibility.Collapsed;
    public Visibility SelVis => _sel ? Visibility.Visible : Visibility.Collapsed;
    public void RaiseThumb() { ShownAt = Environment.TickCount64; N(nameof(Thumb)); }
}

public class HeaderRow { public string Title { get; set; } = ""; public string Sub { get; set; } = ""; public string Mode { get; set; } = ""; public int Year { get; set; } public int Month { get; set; } }
public class ThumbRow { public List<PhotoItem> Items { get; set; } = new(); public double Cell { get; set; } = 120; }
public class SideItem { public string Title { get; set; } = ""; public string Icon { get; set; } = ""; public string Kind { get; set; } = ""; public string Key { get; set; } = ""; public int Count { get; set; } }

// ------------------------------------------------------------------ Windows shell thumbnails (also works for videos / HEIC when codecs are installed)
static class ShellThumb
{
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [Flags] enum SIIGBF { ResizeToFit = 0, BiggerSizeOk = 1, MemoryOnly = 2, IconOnly = 4, ThumbnailOnly = 8, InCacheOnly = 16 }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage([In, MarshalAs(UnmanagedType.Struct)] SIZE size, [In] SIIGBF flags, out IntPtr phbm);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName([MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr pbc, ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

    public static BitmapSource Get(string path, int px)
    {
        try
        {
            var iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
            SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var f);
            int hr = f.GetImage(new SIZE { cx = px, cy = px }, SIIGBF.BiggerSizeOk | SIIGBF.ThumbnailOnly, out var hb);
            if (hr != 0 || hb == IntPtr.Zero) return null;
            try
            {
                var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(hb, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                bs.Freeze();
                return bs;
            }
            finally { DeleteObject(hb); }
        }
        catch { return null; }
    }
}

// ------------------------------------------------------------------ thumbnail pipeline: memory LRU -> disk JPEG cache -> shell thumbnail
public static class ThumbService
{
    static readonly ConcurrentDictionary<string, ImageSource> Mem = new();
    static readonly ConcurrentQueue<string> Order = new();
    static readonly ConcurrentStack<PhotoItem> Stack = new();
    static readonly string Dir = System.IO.Path.Combine(App.DataDir, "thumbs");
    static int _px = 256;
    static int _memLimit = 1000;
    static readonly ConcurrentQueue<PhotoItem> Ready = new();
    static int _flushPending;

    /// <summary>Picks the thumbnail resolution from the screen scale (4K screens get sharper thumbnails) and keeps memory use around 200 MB.</summary>
    public static void Configure(double dpiScale)
    {
        int px = dpiScale >= 2.5 ? 640 : dpiScale >= 1.75 ? 512 : dpiScale >= 1.25 ? 384 : 256;
        if (!Experimental.On("app.hiResThumbs")) px = Math.Min(px, 320);
        if (px == _px) return;
        _px = px;
        _memLimit = Math.Max(120, (int)(300_000_000L / ((long)px * px * 4)));
        Mem.Clear();
    }

    public static ImageSource Peek(PhotoItem p) => Mem.TryGetValue(p.Path, out var s) ? s : null;

    public static ImageSource TryGet(PhotoItem p)
    {
        if (Mem.TryGetValue(p.Path, out var s)) return s;
        p.LastRequest = Environment.TickCount64;
        if (!p.Loading && !p.Failed) { p.Loading = true; Push(p); }
        return null;
    }

    private static readonly SemaphoreSlim Signal = new(0);
    private static int _started;

    private static void Push(PhotoItem p)
    {
        Stack.Push(p);
        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            // a fixed pool of long-lived STA threads (shell thumbnail handlers expect STA); never spawn threads per request
            int count = Math.Clamp(Environment.ProcessorCount / 2, 2, 4);
            for (int i = 0; i < count; i++)
            {
                var th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "thumbs-" + i };
                th.SetApartmentState(ApartmentState.STA);
                th.Start();
            }
        }
        Signal.Release();
    }

    private static void Loop()
    {
        while (true)
        {
            try
            {
                Signal.Wait();
                if (!Stack.TryPop(out var p)) continue;
                Process(p);
            }
            catch (Exception ex) { try { App.LogCrash("ThumbWorker", ex); } catch { } }
        }
    }

    private static void Process(PhotoItem p)
    {
        if (Environment.TickCount64 - p.LastRequest > 5000) { p.Loading = false; return; }   // scrolled away meanwhile
        try
        {
            var img = Create(p);
            if (img != null)
            {
                Mem[p.Path] = img; Order.Enqueue(p.Path);
                while (Mem.Count > _memLimit && Order.TryDequeue(out var old)) Mem.TryRemove(old, out _);
            }
            p.Loading = false;
            Ready.Enqueue(p);
            if (Interlocked.Exchange(ref _flushPending, 1) == 0)
                Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Flush));
        }
        catch { p.Loading = false; p.Failed = true; }
    }

    // thumbnails that finished loading are shown in small batches, so the UI thread is never flooded while scrolling
    static void Flush()
    {
        int n = 0;
        while (n < 12 && Ready.TryDequeue(out var p)) { p.RaiseThumb(); n++; }
        if (!Ready.IsEmpty) { Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Flush)); return; }
        Interlocked.Exchange(ref _flushPending, 0);
        if (!Ready.IsEmpty && Interlocked.Exchange(ref _flushPending, 1) == 0)
            Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Flush));
    }

    static string Hash(PhotoItem p)
    {
        var h = SHA1.HashData(Encoding.UTF8.GetBytes($"{p.Path}|{p.Taken.Ticks}|{p.Size}|{_px}"));
        return Convert.ToHexString(h, 0, 10);
    }

    static ImageSource Create(PhotoItem p)
    {
        Directory.CreateDirectory(Dir);
        var cache = System.IO.Path.Combine(Dir, Hash(p) + ".jpg");
        if (File.Exists(cache))
        {
            try
            {
                using var fs = File.OpenRead(cache);
                var fr = BitmapDecoder.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                fr.Freeze();
                return fr;
            }
            catch { }
        }
        BitmapSource bs = ShellThumb.Get(p.Path, _px);
        if (bs == null && !p.IsVideo && !p.Cloud)
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = _px;
                bi.UriSource = new Uri(p.Path); bi.EndInit(); bi.Freeze();
                bs = bi;
            }
            catch { }
        }
        if (bs == null) { p.Failed = true; return null; }
        try
        {
            var enc = new JpegBitmapEncoder { QualityLevel = 93 };
            enc.Frames.Add(BitmapFrame.Create(bs));
            using var fs = File.Create(cache);
            enc.Save(fs);
        }
        catch { }
        return bs;
    }

    public static long CacheBytes() =>
        Directory.Exists(Dir) ? new DirectoryInfo(Dir).EnumerateFiles().Sum(f => f.Length) : 0;

    public static void ClearDisk()
    {
        try { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); } catch { }
        Mem.Clear();
    }
}

// ------------------------------------------------------------------ library scan + persisted index
public static class PhotoIndex
{
    static readonly HashSet<string> Img = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".heic", ".heif", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".dng", ".avif" };
    static readonly HashSet<string> Vid = new(StringComparer.OrdinalIgnoreCase)
        { ".mov", ".mp4", ".m4v", ".avi", ".mkv", ".wmv" };
    static string CacheFile(string root) =>
        System.IO.Path.Combine(App.DataDir, "photoindex-" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(root.ToLowerInvariant())), 0, 4) + ".json.gz");

    record Rec(string P, long T, long S, bool V, bool C);
    record Snap(string Root, List<Rec> Items);

    public static string Detect()
    {
        var pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var c in new[]
        {
            System.IO.Path.Combine(pics, "iCloud Photos", "Photos"),
            System.IO.Path.Combine(pics, "iCloud Photos"),
            System.IO.Path.Combine(user, "Pictures", "iCloud Photos", "Photos"),
            System.IO.Path.Combine(user, "Pictures", "iCloud Photos"),
            System.IO.Path.Combine(user, "iCloud Photos")
        })
            if (Directory.Exists(c)) return c;
        return null;
    }

    static PhotoItem Make(string root, Rec r) => new()
    {
        Path = r.P, Name = System.IO.Path.GetFileName(r.P), Rel = System.IO.Path.GetRelativePath(root, r.P),
        Taken = new DateTime(r.T), Size = r.S, IsVideo = r.V, Cloud = r.C,
        IsFav = Db.Data.PhotoFavs.Contains(System.IO.Path.GetRelativePath(root, r.P))
    };

    public static List<PhotoItem> Scan(string root)
    {
        var list = new List<PhotoItem>();
        var opt = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var fi in new DirectoryInfo(root).EnumerateFiles("*", opt))
        {
            var ext = fi.Extension;
            bool v = Vid.Contains(ext);
            if (!v && !Img.Contains(ext)) continue;
            var t = fi.LastWriteTime;
            if (t.Year < 1990) t = fi.CreationTime;
            int a = (int)fi.Attributes;
            bool cloud = (a & 0x400000) != 0 || (a & 0x40000) != 0 || (a & (int)FileAttributes.Offline) != 0;
            list.Add(Make(root, new Rec(fi.FullName, t.Ticks, fi.Length, v, cloud)));
        }
        return list;
    }

    public static long Signature(List<PhotoItem> l)
    {
        unchecked
        {
            long s = l.Count;
            foreach (var x in l) s += x.Path.GetHashCode() ^ x.Taken.Ticks ^ x.Size ^ (x.Cloud ? 7 : 0);
            return s;
        }
    }

    public static void SaveCache(string root, List<PhotoItem> items)
    {
        try
        {
            Directory.CreateDirectory(App.DataDir);
            var snap = new Snap(root, items.Select(x => new Rec(x.Path, x.Taken.Ticks, x.Size, x.IsVideo, x.Cloud)).ToList());
            using var fs = File.Create(CacheFile(root));
            using var gz = new GZipStream(fs, CompressionLevel.Fastest);
            JsonSerializer.Serialize(gz, snap);
        }
        catch { }
    }

    public static List<PhotoItem> LoadCache(string root)
    {
        try
        {
            if (!File.Exists(CacheFile(root))) return null;
            using var fs = File.OpenRead(CacheFile(root));
            using var gz = new GZipStream(fs, CompressionMode.Decompress);
            var snap = JsonSerializer.Deserialize<Snap>(gz);
            if (snap == null || !string.Equals(snap.Root, root, StringComparison.OrdinalIgnoreCase)) return null;
            return snap.Items.Select(r => Make(root, r)).ToList();
        }
        catch { return null; }
    }
}
