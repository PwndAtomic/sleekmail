using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace SleekMail;

public class CloudRow : System.ComponentModel.INotifyPropertyChanged
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    private readonly ICloudProvider _p;
    private ImageSource? _thumb;
    private bool _requested;

    public CloudItem Item { get; }
    public CloudRow(CloudItem i, ICloudProvider p) { Item = i; _p = p; }
    public string Name => Item.Name;
    public bool IsFolder => Item.IsFolder;
    public string SizeText => Item.IsFolder ? "" : Item.Size >= 1048576 ? (Item.Size / 1048576.0).ToString("0.0") + " MB" : Math.Max(1, Item.Size / 1024) + " KB";
    public string DateText => Item.Modified?.ToString("d MMM yyyy HH:mm") ?? "";

    /// <summary>Thumbnail (loaded in the background the first time it is bound).</summary>
    public ImageSource? Thumb
    {
        get
        {
            if (_thumb == null && !_requested && !string.IsNullOrEmpty(Item.ThumbUrl) && Experimental.On("drive.thumbs")) { _requested = true; _ = LoadAsync(); }
            return _thumb;
        }
    }
    public Visibility GlyphVis => _thumb == null ? Visibility.Visible : Visibility.Collapsed;

    private async Task LoadAsync()
    {
        try
        {
            var img = await CloudThumbs.GetAsync(_p, Item);
            if (img == null) return;
            _thumb = img;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Thumb)));
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(GlyphVis)));
        }
        catch { }
    }

    public string Glyph
    {
        get
        {
            if (Item.IsFolder) return "\uE8B7";
            var e = Path.GetExtension(Item.Name).ToLowerInvariant();
            return e switch
            {
                ".jpg" or ".jpeg" or ".png" or ".gif" or ".heic" or ".webp" or ".bmp" => "\uE91B",
                ".mp4" or ".mov" or ".mkv" or ".avi" => "\uE714",
                ".mp3" or ".wav" or ".m4a" or ".flac" => "\uE8D6",
                ".pdf" or ".doc" or ".docx" or ".txt" or ".xls" or ".xlsx" or ".ppt" or ".pptx" => "\uE8A5",
                ".zip" or ".rar" or ".7z" => "\uF012",
                _ => "\uE7C3"
            };
        }
    }
}

/// <summary>Downloads Drive thumbnails (4 at a time), keeps them on disk and in memory.</summary>
public static class CloudThumbs
{
    private static readonly SemaphoreSlim Gate = new(4);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource> Mem = new();
    private static readonly System.Collections.Concurrent.ConcurrentQueue<string> Order = new();
    private static string Dir => Path.Combine(App.DataDir, "drivethumbs");
    private static int _px = 320;

    public static void Configure(double dpiScale)
    {
        int px = dpiScale >= 2.5 ? 640 : dpiScale >= 1.75 ? 512 : dpiScale >= 1.25 ? 384 : 320;
        if (!Experimental.On("app.hiResThumbs")) px = Math.Min(px, 320);
        if (px == _px) return;
        _px = px;
        Mem.Clear();
    }

    private static ImageSource? Decode(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            var bi = new System.Windows.Media.Imaging.BitmapImage();
            bi.BeginInit();
            bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bi.DecodePixelWidth = _px;
            bi.StreamSource = ms;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    public static async Task<ImageSource?> GetAsync(ICloudProvider p, CloudItem item)
    {
        var key = item.Id + "|" + (item.Modified?.Ticks ?? 0) + "|" + _px;
        if (Mem.TryGetValue(key, out var hit)) return hit;

        var file = Path.Combine(Dir, Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(key)), 0, 10) + ".img");
        ImageSource? img = null;
        if (File.Exists(file)) img = await Task.Run(() => Decode(File.ReadAllBytes(file)));
        if (img == null)
        {
            await Gate.WaitAsync();
            try
            {
                var bytes = await p.GetThumbnailAsync(item, _px, CancellationToken.None);
                if (bytes == null || bytes.Length == 0) return null;
                try { Directory.CreateDirectory(Dir); File.WriteAllBytes(file, bytes); } catch { }
                img = await Task.Run(() => Decode(bytes));
            }
            finally { Gate.Release(); }
        }
        if (img != null)
        {
            Mem[key] = img; Order.Enqueue(key);
            while (Mem.Count > 400 && Order.TryDequeue(out var old)) Mem.TryRemove(old, out _);
        }
        return img;
    }
}

/// <summary>File browser for Google Drive.</summary>
public class CloudBrowserWindow : Window
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
    private readonly ICloudProvider _p;
    private readonly Action<List<string>> _mail;
    private readonly List<(string Id, string Name)> _trail = new();
    private readonly ListBox _list = new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0), SelectionMode = SelectionMode.Extended };
    private readonly TextBlock _path = new() { FontSize = 18, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _status = new() { FontSize = 12, Margin = new Thickness(20, 6, 20, 10) };
    private CancellationTokenSource? _cts;
    private DataTemplate _listTpl = null!, _tileTpl = null!;
    private Style _listStyle = null!, _tileStyle = null!;

    private bool Tiles => Db.Settings.CloudView == "Tegels";

    private void ApplyView()
    {
        bool tiles = Tiles;
        _list.ItemTemplate = tiles ? _tileTpl : _listTpl;
        _list.ItemContainerStyle = tiles ? _tileStyle : _listStyle;
        _list.ItemsPanel = (ItemsPanelTemplate)XamlReader.Parse(tiles
            ? "<ItemsPanelTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><WrapPanel Margin=\"10,0,10,0\"/></ItemsPanelTemplate>"
            : "<ItemsPanelTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><VirtualizingStackPanel/></ItemsPanelTemplate>");
        ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
    }

    public CloudBrowserWindow(ICloudProvider provider, Action<List<string>> mail)
    {
        _p = provider; _mail = mail;
        Title = provider.Title + " – SleekMail";
        var wa = SystemParameters.WorkArea;
        Width = Math.Min(860, wa.Width * 0.7); Height = Math.Min(560, wa.Height * 0.72); MinWidth = 600; MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = Brushes.Transparent;
        SetResourceReference(ForegroundProperty, "Fg");
        _status.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        Loaded += (_, _) => { try { CloudThumbs.Configure(System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX); } catch { } UI.ApplyMica(this, Db.Settings.UseMica); if (Content is UIElement ui) UI.FadeIn(ui, 180); _ = GoAsync(_p.RootId, _p.Title, true); };
        Closed += (_, _) => _cts?.Cancel();

        VirtualizingPanel.SetScrollUnit(_list, ScrollUnit.Pixel);
        SmoothScroll.Attach(_list);
        _listTpl = (DataTemplate)XamlReader.Parse("""
<DataTemplate XMLNS>
  <Grid>
    <Grid.ColumnDefinitions><ColumnDefinition Width="52"/><ColumnDefinition Width="*"/><ColumnDefinition Width="90"/><ColumnDefinition Width="150"/></Grid.ColumnDefinitions>
    <Border Width="40" Height="40" CornerRadius="9" ClipToBounds="True" Background="{DynamicResource Chip}" HorizontalAlignment="Left">
      <Grid>
        <TextBlock Text="{Binding Glyph}" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="17" HorizontalAlignment="Center" VerticalAlignment="Center" Visibility="{Binding GlyphVis}"/>
        <Image Source="{Binding Thumb}" Stretch="UniformToFill" RenderOptions.BitmapScalingMode="HighQuality"/>
      </Grid>
    </Border>
    <TextBlock Grid.Column="1" Text="{Binding Name}" TextTrimming="CharacterEllipsis" VerticalAlignment="Center" FontWeight="Medium"/>
    <TextBlock Grid.Column="2" Text="{Binding SizeText}" Opacity=".6" FontSize="12" HorizontalAlignment="Right" Margin="0,0,14,0" VerticalAlignment="Center"/>
    <TextBlock Grid.Column="3" Text="{Binding DateText}" Opacity=".6" FontSize="12" VerticalAlignment="Center"/>
  </Grid>
</DataTemplate>
""".Replace("XMLNS", Ns));
        _tileTpl = (DataTemplate)XamlReader.Parse("""
<DataTemplate XMLNS>
  <StackPanel Width="150">
    <Border Height="104" CornerRadius="12" ClipToBounds="True" Background="{DynamicResource Chip}">
      <Grid>
        <TextBlock Text="{Binding Glyph}" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="30" Opacity=".6" HorizontalAlignment="Center" VerticalAlignment="Center" Visibility="{Binding GlyphVis}"/>
        <Image Source="{Binding Thumb}" Stretch="UniformToFill" RenderOptions.BitmapScalingMode="HighQuality"/>
      </Grid>
    </Border>
    <TextBlock Text="{Binding Name}" TextTrimming="CharacterEllipsis" Margin="2,7,2,0" FontWeight="Medium" FontSize="12.5"/>
    <TextBlock Text="{Binding SizeText}" Opacity=".55" FontSize="11" Margin="2,1,2,0"/>
  </StackPanel>
</DataTemplate>
""".Replace("XMLNS", Ns));
        _tileStyle = PhotosView.MakeStyle(PhotosView.SideItemXaml.Replace("Value=\"8,1\"", "Value=\"3\"").Replace("Margin=\"10,7,10,7\"", "Margin=\"7\""));
        _listStyle = PhotosView.MakeStyle(PhotosView.SideItemXaml);
        ApplyView();
        _list.MouseDoubleClick += async (_, e) =>
        {
            if (FindRow(e.OriginalSource as DependencyObject) is { } row) await OpenAsync(row);
        };
        _list.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && _list.SelectedItem is CloudRow r) { e.Handled = true; await OpenAsync(r); }
            else if (e.Key == Key.Back) { e.Handled = true; await UpAsync(); }
        };

        var menu = new ContextMenu();
        void Add(string h, Action a) { var mi = new MenuItem { Header = h }; mi.Click += (_, _) => a(); menu.Items.Add(mi); }
        Add("Openen", () => { if (_list.SelectedItem is CloudRow r) _ = OpenAsync(r); });
        Add("Downloaden…", () => _ = DownloadSelectedAsync());
        Add("Versturen als bijlage", () => _ = MailSelectedAsync());
        _list.ContextMenu = menu;

        var bar = new DockPanel { Margin = new Thickness(20, 16, 20, 8) };
        var tools = new StackPanel { Orientation = Orientation.Horizontal };
        tools.Children.Add(Tool("\uE72B", "Omhoog (Backspace)", () => _ = UpAsync()));
        tools.Children.Add(Tool("\uE72C", "Vernieuwen", () => _ = LoadAsync()));
        tools.Children.Add(Tool("\uE80A", "Tegels / lijst", () => { Db.Settings.CloudView = Tiles ? "Lijst" : "Tegels"; Db.Save(); ApplyView(); }));
        tools.Children.Add(Tool("\uE898", "Uploaden…", () => _ = UploadAsync()));
        tools.Children.Add(Tool("\uE8F4", "Nieuwe map…", () => _ = NewFolderAsync()));
        tools.Children.Add(Tool("\uE896", "Downloaden…", () => _ = DownloadSelectedAsync()));
        DockPanel.SetDock(tools, Dock.Right);
        bar.Children.Add(tools);
        bar.Children.Add(_path);

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top); root.Children.Add(bar);
        DockPanel.SetDock(_status, Dock.Bottom); root.Children.Add(_status);
        root.Children.Add(_list);
        var border = new Border { Child = root };
        border.SetResourceReference(Border.BackgroundProperty, "Bg");
        Content = border;
    }

    private static Button Tool(string glyph, string tip, Action click)
    {
        var b = PUI.B("", (_, _) => click());
        b.Content = new TextBlock { Text = glyph, FontFamily = PUI.Icons, FontSize = 15 };
        b.ToolTip = tip; b.Padding = new Thickness(10, 7, 10, 7); b.Margin = new Thickness(6, 0, 0, 0);
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        return b;
    }

    private static CloudRow? FindRow(DependencyObject? d)
    {
        while (d != null)
        {
            if (d is ListBoxItem li) return li.DataContext as CloudRow;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    private (string Id, string Name) Cur => _trail[^1];

    private async Task GoAsync(string id, string name, bool reset = false)
    {
        if (reset) _trail.Clear();
        _trail.Add((id, name));
        await LoadAsync();
    }

    private async Task UpAsync()
    {
        if (_trail.Count <= 1) return;
        _trail.RemoveAt(_trail.Count - 1);
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        _path.Text = string.Join("  ›  ", _trail.Select(t => t.Name));
        _status.Text = "Laden…";
        try
        {
            var items = await _p.ListAsync(Cur.Id, cts.Token);
            if (cts.IsCancellationRequested) return;
            var rows = items.OrderByDescending(i => i.IsFolder).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).Select(i => new CloudRow(i, _p)).ToList();
            _list.ItemsSource = rows;
            _status.Text = rows.Count + " items";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _status.Text = ex.Message; App.LogCrash("Cloud list", ex); }
    }

    private async Task<string?> DownloadToTempAsync(CloudRow row)
    {
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "SleekMail", "cloud", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var name = row.Name;
            if (!Path.HasExtension(name) && row.Item.Mime.StartsWith("application/vnd.google-apps.", StringComparison.Ordinal)) name += ".pdf";
            var path = Path.Combine(dir, name);
            _status.Text = "Downloaden: " + row.Name + "…";
            await using (var fs = File.Create(path)) await _p.DownloadAsync(row.Item, fs, CancellationToken.None);
            _status.Text = row.Name + " gedownload";
            return path;
        }
        catch (Exception ex) { _status.Text = ex.Message; App.LogCrash("Cloud download", ex); return null; }
    }

    private async Task OpenAsync(CloudRow row)
    {
        if (row.IsFolder) { await GoAsync(row.Item.Id, row.Name); return; }
        var path = await DownloadToTempAsync(row);
        if (path != null) try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch (Exception ex) { _status.Text = ex.Message; }
    }

    private List<CloudRow> Selected() => _list.SelectedItems.OfType<CloudRow>().Where(r => !r.IsFolder).ToList();

    private async Task DownloadSelectedAsync()
    {
        var sel = Selected();
        if (sel.Count == 0) { _status.Text = "Selecteer eerst een of meer bestanden."; return; }
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Opslaan in…" };
        if (dlg.ShowDialog() != true) return;
        int ok = 0;
        foreach (var r in sel)
        {
            try
            {
                _status.Text = "Downloaden: " + r.Name + "…";
                await using var fs = File.Create(Path.Combine(dlg.FolderName, r.Name));
                await _p.DownloadAsync(r.Item, fs, CancellationToken.None);
                ok++;
            }
            catch (Exception ex) { _status.Text = ex.Message; }
        }
        _status.Text = ok + " van " + sel.Count + " bestand(en) opgeslagen";
    }

    private async Task MailSelectedAsync()
    {
        var paths = new List<string>();
        foreach (var r in Selected())
        {
            var p = await DownloadToTempAsync(r);
            if (p != null) paths.Add(p);
        }
        if (paths.Count > 0) _mail(paths);
    }

    private async Task UploadAsync()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = "Bestanden uploaden" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            foreach (var f in dlg.FileNames)
            {
                _status.Text = "Uploaden: " + Path.GetFileName(f) + "…";
                await _p.UploadAsync(Cur.Id, f, CancellationToken.None);
            }
            await LoadAsync();
        }
        catch (Exception ex) { _status.Text = ex.Message; App.LogCrash("Cloud upload", ex); }
    }

    private async Task NewFolderAsync()
    {
        var name = UI.Prompt(this, "Nieuwe map", "Naam van de map:");
        if (string.IsNullOrWhiteSpace(name)) return;
        try { await _p.CreateFolderAsync(Cur.Id, name.Trim(), CancellationToken.None); await LoadAsync(); }
        catch (Exception ex) { _status.Text = ex.Message; }
    }
}
