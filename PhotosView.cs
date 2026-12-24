using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Controls.Primitives;

namespace SleekMail;

public class PhotosView : Grid
{
    const string Ns = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

    readonly Action<List<string>> _mail;
    string _root;
    List<PhotoItem> _all = new(), _view = new();
    readonly ListBox _grid = new(), _lib = new(), _albums = new();
    readonly TextBox _search = PUI.T();
    readonly Slider _zoom = new() { Minimum = 90, Maximum = 320, Width = 110, VerticalAlignment = VerticalAlignment.Center };
    readonly ListBox _mode = PUI.Choice("Jaren", "Maanden", "Dagen", "Alles");
    readonly TextBlock _count = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
    readonly Border _selBar = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(14, 0, 14, 6), Padding = new Thickness(12, 6, 8, 6), CornerRadius = new CornerRadius(10) };
    readonly TextBlock _selText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), FontWeight = FontWeights.SemiBold };
    readonly Grid _empty = new() { Visibility = Visibility.Collapsed };
    readonly TextBlock _emptyText = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 460, Margin = new Thickness(0, 8, 0, 16) };
    readonly PhotoViewer _viewer = new() { Visibility = Visibility.Collapsed };
    readonly DispatcherTimer _rebuildT = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly DispatcherTimer _filterT = new() { Interval = TimeSpan.FromMilliseconds(160) };
    readonly DispatcherTimer _watchT = new() { Interval = TimeSpan.FromSeconds(2) };
    FileSystemWatcher _watch;
    PhotoItem _anchor;
    string _kind = "lib", _key = "";
    double _target, _lastW;
    bool _inited, _busy, _syncSel;

    readonly TextBlock _heading = new() { FontSize = 22, FontWeight = FontWeights.SemiBold };

    Style ParseStyle(string xaml) => MakeStyle(xaml);
    internal static Style MakeStyle(string xaml) => (Style)XamlReader.Parse(xaml.Replace("XMLNS", Ns));

    static Button IconBtn(string glyph, string tip, RoutedEventHandler click)
    {
        var b = PUI.B("", click);
        b.Content = new TextBlock { Text = glyph, FontFamily = PUI.Icons, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center };
        b.ToolTip = tip; b.Padding = new Thickness(9, 6, 9, 6); b.Margin = new Thickness(8, 0, 0, 0);
        System.Windows.Automation.AutomationProperties.SetName(b, tip);
        return b;
    }

    internal const string SideItemXaml = """
<Style XMLNS TargetType="ListBoxItem">
  <Setter Property="Foreground" Value="{DynamicResource Fg}"/>
  <Setter Property="Margin" Value="8,1"/>
  <Setter Property="Cursor" Value="Hand"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="ListBoxItem">
        <Grid>
          <Border x:Name="Hov" CornerRadius="10" Background="{DynamicResource Tint}" Opacity="0"/>
          <Border x:Name="Sel" CornerRadius="10" Background="{DynamicResource Accent}" Opacity="0"/>
          <ContentPresenter Margin="10,7,10,7"/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Hov" Property="Opacity" Value="0.08"/></Trigger>
          <Trigger Property="IsSelected" Value="True">
            <Setter TargetName="Sel" Property="Opacity" Value="1"/>
            <Setter Property="Foreground" Value="White"/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";

    internal const string SegItemXaml = """
<Style XMLNS TargetType="ListBoxItem">
  <Setter Property="Foreground" Value="{DynamicResource Muted}"/>
  <Setter Property="Cursor" Value="Hand"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="ListBoxItem">
        <Grid>
          <Border x:Name="Sel" CornerRadius="9" Background="{DynamicResource Accent}" Opacity="0"/>
          <ContentPresenter Margin="14,5,14,5" HorizontalAlignment="Center"/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{DynamicResource Fg}"/></Trigger>
          <Trigger Property="IsSelected" Value="True">
            <Setter TargetName="Sel" Property="Opacity" Value="1"/>
            <Setter Property="Foreground" Value="White"/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";

    const string SliderXaml = """
<Style XMLNS TargetType="Slider">
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="Slider">
        <Grid Height="24" Background="Transparent">
          <Border Height="4" CornerRadius="2" Background="{DynamicResource Chip}" VerticalAlignment="Center"/>
          <Track x:Name="PART_Track">
            <Track.DecreaseRepeatButton>
              <RepeatButton Command="Slider.DecreaseLarge" Focusable="False">
                <RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Height="4" CornerRadius="2" Background="{DynamicResource Accent}" VerticalAlignment="Center"/></ControlTemplate></RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command="Slider.IncreaseLarge" Focusable="False">
                <RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Height="24" Background="Transparent"/></ControlTemplate></RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb Width="16" Height="16" Focusable="False">
                <Thumb.Template><ControlTemplate TargetType="Thumb"><Ellipse Fill="White" Stroke="#40000000" StrokeThickness="1"/></ControlTemplate></Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""";

    sealed class RowSelector : DataTemplateSelector
    {
        public DataTemplate Header, Thumbs;
        public override DataTemplate SelectTemplate(object item, DependencyObject c) => item is HeaderRow ? Header : Thumbs;
    }

    readonly string? _fixedRoot;
    readonly Func<Task>? _import;
    readonly string? _emptyHint;
    readonly DispatcherTimer _clickT = new() { Interval = TimeSpan.FromMilliseconds(210) };
    PhotoItem? _pendingOpen;

    static TextBlock Muted(TextBlock t) { t.SetResourceReference(TextBlock.ForegroundProperty, "Muted"); return t; }

    public PhotosView(Action<List<string>> mail, string? fixedRoot = null, Func<Task>? import = null, string? emptyHint = null)
    {
        _mail = mail;
        _fixedRoot = fixedRoot; _import = import; _emptyHint = emptyHint;
        _count.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        _clickT.Tick += (_, _) => { _clickT.Stop(); var pp = _pendingOpen; _pendingOpen = null; if (pp != null) OpenViewer(pp); };
        _target = Db.Settings.PhotoTarget;
        _zoom.Value = _target;
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        ColumnDefinitions.Add(new ColumnDefinition());
        Background = Brushes.Transparent;
        Focusable = true;

        // ---- sidebar
        var sideStyle = ParseStyle(SideItemXaml);
        var sideTpl = (DataTemplate)XamlReader.Parse("""
<DataTemplate XMLNS>
  <Grid>
    <Grid.ColumnDefinitions><ColumnDefinition Width="26"/><ColumnDefinition Width="*"/><ColumnDefinition Width="Auto"/></Grid.ColumnDefinitions>
    <TextBlock Text="{Binding Icon}" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="14" VerticalAlignment="Center"/>
    <TextBlock Grid.Column="1" Text="{Binding Title}" TextTrimming="CharacterEllipsis" VerticalAlignment="Center" FontWeight="Medium"/>
    <TextBlock Grid.Column="2" Text="{Binding Count}" Opacity=".55" FontSize="11.5" VerticalAlignment="Center"/>
  </Grid>
</DataTemplate>
""".Replace("XMLNS", Ns));
        foreach (var lb in new[] { _lib, _albums })
        {
            lb.ItemTemplate = sideTpl; lb.ItemContainerStyle = sideStyle;
            lb.Background = Brushes.Transparent; lb.BorderThickness = new Thickness(0);
        }
        _lib.SelectionChanged += (_, _) => SideChanged(_lib, _albums);
        _albums.SelectionChanged += (_, _) => SideChanged(_albums, _lib);
        var side = new DockPanel();
        side.SetResourceReference(Panel.BackgroundProperty, "Side");
        var title = new TextBlock { Text = "Foto's", FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(18, 20, 0, 10) };
        DockPanel.SetDock(title, Dock.Top); side.Children.Add(title);
        DockPanel.SetDock(_lib, Dock.Top); side.Children.Add(_lib);
        var albTitle = Muted(new TextBlock { Text = "ALBUMS", FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(18, 18, 0, 6) });
        DockPanel.SetDock(albTitle, Dock.Top); side.Children.Add(albTitle);
        var foot = new StackPanel { Margin = new Thickness(10, 6, 10, 12) };
        if (_fixedRoot == null)
        {
            foot.Children.Add(PUI.B("Map kiezen…", (_, _) => PickFolder()));
            foot.Children.Add(PUI.B("iCloud.com/photos", (_, _) => Open("https://www.icloud.com/photos")));
        }
        else
        {
            if (_import != null)
                foot.Children.Add(PUI.B("Foto's kiezen in Google Foto's…", async (_, _) => { try { await _import(); } catch (Exception ex) { _count.Text = ex.Message; } await Rescan(); }, true));
            foot.Children.Add(PUI.B("Map openen", (_, _) => Open(_fixedRoot)));
        }
        DockPanel.SetDock(foot, Dock.Bottom); side.Children.Add(foot);
        side.Children.Add(_albums);
        Children.Add(side);

        // ---- main column
        var main = new DockPanel();
        SetColumn(main, 1);
        var bar = new Grid { Margin = new Thickness(20, 16, 20, 10) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        _count.Margin = new Thickness(0, 1, 0, 0); _count.FontSize = 12;
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(_heading); left.Children.Add(_count);
        bar.Children.Add(left);

        _mode.ItemContainerStyle = ParseStyle(SegItemXaml);
        _mode.ItemsPanel = (ItemsPanelTemplate)XamlReader.Parse("<ItemsPanelTemplate " + Ns + "><StackPanel Orientation=\"Horizontal\"/></ItemsPanelTemplate>");
        var seg = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = _mode };
        seg.SetResourceReference(Border.BackgroundProperty, "Soft");
        SetColumn(seg, 1); bar.Children.Add(seg);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(Muted(new TextBlock { Text = "\uE80A", FontFamily = PUI.Icons, FontSize = 10, VerticalAlignment = VerticalAlignment.Center }));
        _zoom.Style = ParseStyle(SliderXaml);
        _zoom.Margin = new Thickness(8, 0, 8, 0);
        right.Children.Add(_zoom);
        right.Children.Add(Muted(new TextBlock { Text = "\uE80A", FontFamily = PUI.Icons, FontSize = 16, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }));
        _search.Width = 190; _search.Height = 30; _search.FontSize = 12.5; _search.Padding = new Thickness(10, 2, 10, 2); _search.VerticalContentAlignment = VerticalAlignment.Center;
        _search.ToolTip = "Zoek op bestandsnaam of datum (bv. 2024 of juli)";
        right.Children.Add(_search);
        right.Children.Add(IconBtn("\uE72C", "Vernieuwen", (_, _) => _ = Rescan()));
        SetColumn(right, 2); bar.Children.Add(right);
        DockPanel.SetDock(bar, Dock.Top); main.Children.Add(bar);

        // selection bar
        var selRow = new StackPanel { Orientation = Orientation.Horizontal };
        selRow.Children.Add(_selText);
        selRow.Children.Add(PUI.B("♥ Favoriet", (_, _) => ToggleFav(Selected())));
        selRow.Children.Add(PUI.B("Mail", (_, _) => { var s = Selected(); if (s.Count > 0) _mail(s.Select(x => x.Path).ToList()); }));
        selRow.Children.Add(PUI.B("Exporteren…", (_, _) => Export(Selected())));
        selRow.Children.Add(PUI.B("Verwijderen", (_, _) => DeleteMany(Selected())));
        selRow.Children.Add(PUI.B("Wissen", (_, _) => ClearSel()));
        _selBar.CornerRadius = new CornerRadius(13);
        _selBar.Background = new SolidColorBrush(Color.FromArgb(0x33, 0x0A, 0x84, 0xFF));
        _selBar.Child = selRow;
        DockPanel.SetDock(_selBar, Dock.Top); main.Children.Add(_selBar);

        // grid
        var hdrTpl = (DataTemplate)XamlReader.Parse("""
<DataTemplate XMLNS>
  <StackPanel Tag="hdr" Margin="14,26,10,8" Background="Transparent" Cursor="Hand">
    <StackPanel Orientation="Horizontal">
      <Border Width="4" Height="22" CornerRadius="2" Background="{DynamicResource Accent}" Margin="0,2,11,0" VerticalAlignment="Center"/>
      <TextBlock Text="{Binding Title}" FontFamily="Segoe UI Variable Display, Segoe UI" FontSize="22" FontWeight="SemiBold" Foreground="{DynamicResource Fg}" TextOptions.TextFormattingMode="Ideal"/>
      <TextBlock Text="{Binding Sub}" FontFamily="Segoe UI Variable Text, Segoe UI" FontSize="13" Margin="12,0,0,3" VerticalAlignment="Bottom" Foreground="{DynamicResource Muted}"/>
    </StackPanel>
  </StackPanel>
</DataTemplate>
""".Replace("XMLNS", Ns));
        var rowTpl = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(ThumbRowControl)) };
        _grid.ItemTemplateSelector = new RowSelector { Header = hdrTpl, Thumbs = rowTpl };
        _grid.ItemContainerStyle = (Style)XamlReader.Parse("""
<Style XMLNS TargetType="ListBoxItem">
  <Setter Property="Padding" Value="0"/><Setter Property="Margin" Value="0"/><Setter Property="Focusable" Value="False"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ListBoxItem"><ContentPresenter/></ControlTemplate></Setter.Value></Setter>
</Style>
""".Replace("XMLNS", Ns));
        VirtualizingPanel.SetIsVirtualizing(_grid, true);
        VirtualizingPanel.SetVirtualizationMode(_grid, VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(_grid, ScrollUnit.Pixel);
        VirtualizingPanel.SetCacheLength(_grid, new VirtualizationCacheLength(1.0, 1.0));
        VirtualizingPanel.SetCacheLengthUnit(_grid, VirtualizationCacheLengthUnit.Page);
        ScrollViewer.SetIsDeferredScrollingEnabled(_grid, false);
        _grid.Background = Brushes.Transparent; _grid.BorderThickness = new Thickness(0);
        _grid.PreviewMouseWheel += (_, e) =>
        {
            if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control) || !Experimental.On("photos.ctrlWheelZoom")) return;
            _zoom.Value = Math.Clamp(_zoom.Value + (e.Delta > 0 ? 18 : -18), _zoom.Minimum, _zoom.Maximum);   // Ctrl + wheel = thumbnail size
            e.Handled = true;
        };
        SmoothScroll.Attach(_grid);   // switched on/off live by app.smoothScroll
        _grid.PreviewMouseDown += Grid_MouseDown;
        _grid.PreviewMouseRightButtonDown += Grid_RightClick;
        _grid.SizeChanged += (_, e) => { if (Math.Abs(e.NewSize.Width - _lastW) > 8) { _lastW = e.NewSize.Width; _rebuildT.Stop(); _rebuildT.Start(); } };
        var gridHost = new Grid();
        gridHost.Children.Add(_grid);

        // empty state
        var es = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        es.Children.Add(new TextBlock { Text = "\uEB9F", FontFamily = PUI.Icons, FontSize = 54, Opacity = .4, HorizontalAlignment = HorizontalAlignment.Center });
        es.Children.Add(new TextBlock { Text = "iCloud-foto's", FontSize = 22, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) });
        es.Children.Add(_emptyText);
        var eb = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        eb.Children.Add(PUI.B("Map kiezen…", (_, _) => PickFolder(), true));
        eb.Children.Add(PUI.B("Opnieuw zoeken", (_, _) => { _inited = false; Activate(); }));
        eb.Children.Add(PUI.B("iCloud voor Windows downloaden", (_, _) => Open("https://apps.microsoft.com/detail/9pktq5699m62")));
        es.Children.Add(eb);
        _empty.Children.Add(es);
        gridHost.Children.Add(_empty);
        main.Children.Add(gridHost);
        Children.Add(main);

        // viewer overlay
        SetColumnSpan(_viewer, 2);
        Children.Add(_viewer);
        _viewer.DeleteOne = DeleteOne;
        _viewer.FavToggle = p => ToggleFav(new List<PhotoItem> { p });
        _viewer.MailOne = p => _mail(new List<string> { p.Path });
        _viewer.Closed = () => { Focus(); };

        // events
        _mode.SelectedItem = Db.Settings.PhotoMode;
        if (_mode.SelectedItem == null) _mode.SelectedIndex = 2;
        _mode.SelectionChanged += (_, _) => { Db.Settings.PhotoMode = _mode.SelectedItem as string ?? "Dagen"; Db.Save(); Rebuild(); };
        _zoom.ValueChanged += (_, _) => { _target = _zoom.Value; Db.Settings.PhotoTarget = (int)_target; _rebuildT.Stop(); _rebuildT.Start(); };
        _rebuildT.Tick += (_, _) => { _rebuildT.Stop(); Rebuild(true); };
        _search.TextChanged += (_, _) => { _filterT.Stop(); _filterT.Start(); };
        _filterT.Tick += (_, _) => { _filterT.Stop(); ApplyFilter(); };
        _watchT.Tick += (_, _) => { _watchT.Stop(); _ = Rescan(); };
        KeyDown += OnKeyDown;
    }

    // ------------------------------------------------------------------ lifecycle
    public event Action<int>? SelectionCountChanged;

    public bool IsIdle => _viewer.Visibility != Visibility.Visible && !_all.Any(x => x.IsSelected);

    public void Activate()
    {
        try { ThumbService.Configure(VisualTreeHelper.GetDpi(this).DpiScaleX); } catch (Exception ex) { App.LogCrash("Photos.Configure", ex); }
        try
        {
            if (!_inited) { _inited = true; Init(); }
            else _ = Rescan();
            Focus();
        }
        catch (Exception ex) { App.LogCrash("Photos.Activate", ex); }
    }

    static void Open(string uri) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true }); } catch { } }

    async void Init()
    {
        try { await InitCore(); }
        catch (Exception ex) { App.LogCrash("PhotosView.Init", ex); _count.Text = "Fout: " + ex.Message; }
    }

    async Task InitCore()
    {
        var s = Db.Settings;
        if (_fixedRoot != null) { Directory.CreateDirectory(_fixedRoot); _root = _fixedRoot; }
        else _root = !string.IsNullOrWhiteSpace(s.PhotoRoot) && Directory.Exists(s.PhotoRoot) ? s.PhotoRoot : PhotoIndex.Detect();
        if (_root == null)
        {
            _emptyText.Text = "Er is geen iCloud Photos-map gevonden. Apple biedt geen openbare API voor iCloud Photos. Installeer iCloud voor Windows, zet 'Foto's' aan en kies hier de map 'iCloud Photos' in je map Afbeeldingen (of een andere fotomap).";
            _empty.Visibility = Visibility.Visible; _grid.Visibility = Visibility.Collapsed;
            return;
        }
        _empty.Visibility = Visibility.Collapsed; _grid.Visibility = Visibility.Visible;
        var cached = await Task.Run(() => PhotoIndex.LoadCache(_root));
        if (cached != null) { _all = cached; BuildSide(); ApplyFilter(); }
        else _count.Text = "Foto's zoeken…";
        await Rescan();
        if (Experimental.On("photos.liveWatch")) StartWatch();
    }

    async Task Rescan()
    {
        if (_busy || _root == null) return;
        _busy = true;
        try
        {
            var root = _root;
            var fresh = await Task.Run(() => PhotoIndex.Scan(root));
            if (PhotoIndex.Signature(fresh) == PhotoIndex.Signature(_all) && _all.Count > 0) return;
            var old = _all.ToDictionary(x => x.Path, x => x);
            for (int i = 0; i < fresh.Count; i++)
                if (old.TryGetValue(fresh[i].Path, out var o) && o.Taken == fresh[i].Taken && o.Size == fresh[i].Size)
                {
                    o.Cloud = fresh[i].Cloud; fresh[i] = o;
                }
            _all = fresh;
            BuildSide(); ApplyFilter();
            _ = Task.Run(() => PhotoIndex.SaveCache(root, fresh));
            if (_all.Count == 0)
            {
                _emptyText.Text = _emptyHint ?? ("In deze map zijn geen foto's of video's gevonden:\n" + root);
                _empty.Visibility = Visibility.Visible;
            }
            else _empty.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) { _count.Text = ex.Message; }
        finally { _busy = false; }
    }

    void StartWatch()
    {
        try
        {
            _watch?.Dispose();
            _watch = new FileSystemWatcher(_root) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Attributes };
            FileSystemEventHandler h = (_, _) => Dispatcher.BeginInvoke(new Action(() => { _watchT.Stop(); _watchT.Start(); }));
            _watch.Created += h; _watch.Deleted += h; _watch.Changed += h;
            _watch.Renamed += (_, _) => Dispatcher.BeginInvoke(new Action(() => { _watchT.Stop(); _watchT.Start(); }));
            _watch.EnableRaisingEvents = true;
        }
        catch { }
    }

    void PickFolder()
    {
        var d = new Microsoft.Win32.OpenFolderDialog { Title = "Kies je foto-map (bv. Afbeeldingen\\iCloud Photos)" };
        if (d.ShowDialog() != true) return;
        Db.Settings.PhotoRoot = d.FolderName; Db.Save();
        _all = new(); _inited = false; Activate();
    }

    // ------------------------------------------------------------------ sidebar + filtering
    void BuildSide()
    {
        _syncSel = true;
        int vids = _all.Count(x => x.IsVideo), favs = _all.Count(x => x.IsFav);
        var recent = DateTime.Now.AddDays(-30);
        var lib = new List<SideItem>
        {
            new() { Title = "Bibliotheek", Icon = "\uEB9F", Kind = "lib", Count = _all.Count },
            new() { Title = "Favorieten", Icon = "\uE006", Kind = "fav", Count = favs },
            new() { Title = "Recent (30 dagen)", Icon = "\uE121", Kind = "recent", Count = _all.Count(x => x.Taken >= recent) },
            new() { Title = "Video's", Icon = "\uE714", Kind = "vid", Count = vids }
        };
        var albums = _all.Where(x => x.Rel.Contains(System.IO.Path.DirectorySeparatorChar))
            .GroupBy(x => x.Rel.Split(System.IO.Path.DirectorySeparatorChar)[0])
            .OrderBy(g => g.Key)
            .Select(g => new SideItem { Title = g.Key, Icon = "\uE8B7", Kind = "album", Key = g.Key, Count = g.Count() }).ToList();
        _lib.ItemsSource = lib; _albums.ItemsSource = albums;
        var cur = _kind == "album" ? albums.FirstOrDefault(a => a.Key == _key) : lib.FirstOrDefault(l => l.Kind == _kind);
        if (cur == null) { _kind = "lib"; cur = lib[0]; }
        if (_kind == "album") _albums.SelectedItem = cur; else _lib.SelectedItem = cur;
        _syncSel = false;
    }

    void SideChanged(ListBox src, ListBox other)
    {
        if (_syncSel || src.SelectedItem is not SideItem it) return;
        _syncSel = true; other.SelectedItem = null; _syncSel = false;
        _kind = it.Kind; _key = it.Key;
        ApplyFilter();
    }

    void ApplyFilter()
    {
        IEnumerable<PhotoItem> q = _all;
        switch (_kind)
        {
            case "fav": q = q.Where(x => x.IsFav); break;
            case "vid": q = q.Where(x => x.IsVideo); break;
            case "recent": { var lim = DateTime.Now.AddDays(-30); q = q.Where(x => x.Taken >= lim); break; }
            case "album": q = q.Where(x => x.Rel.StartsWith(_key + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)); break;
        }
        var s = _search.Text?.Trim();
        if (!string.IsNullOrEmpty(s))
            q = q.Where(x => x.Name.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                             x.Taken.ToString("d MMMM yyyy", CultureInfo.CurrentCulture).Contains(s, StringComparison.OrdinalIgnoreCase) ||
                             x.Taken.ToString("MMMM", CultureInfo.CurrentCulture).Equals(s, StringComparison.OrdinalIgnoreCase));
        _view = q.OrderByDescending(x => x.Taken).ToList();
        _count.Text = $"{_view.Count:N0} items";
        _heading.Text = _kind switch { "fav" => "Favorieten", "vid" => "Video's", "recent" => "Recent", "album" => _key, _ => "Bibliotheek" };
        Rebuild();
        UpdateSelBar();
    }

    void Rebuild(bool keepScroll = false)
    {
        var sv0 = keepScroll ? FindSv(_grid) : null;
        double ratio = sv0 != null && sv0.ScrollableHeight > 0 ? sv0.VerticalOffset / sv0.ScrollableHeight : 0;
        double w = Math.Max(320, _grid.ActualWidth - 30);
        int cols = Math.Clamp((int)Math.Round(w / _target), 2, 18);
        double cell = Math.Max(48, Math.Floor((w - cols * ThumbRowControl.GapPx - 12) / cols));
        var mode = _mode.SelectedItem as string ?? "Dagen";
        foreach (var p in _view) p.Cell = cell;
        var rows = new List<object>();
        void AddRows(List<PhotoItem> items)
        {
            for (int i = 0; i < items.Count; i += cols)
                rows.Add(new ThumbRow { Items = items.GetRange(i, Math.Min(cols, items.Count - i)), Cell = cell });
        }
        if (mode == "Alles") AddRows(_view);
        else
        {
            var groups = mode == "Dagen" ? _view.GroupBy(x => x.Taken.Date)
                : mode == "Maanden" ? _view.GroupBy(x => new DateTime(x.Taken.Year, x.Taken.Month, 1))
                : _view.GroupBy(x => new DateTime(x.Taken.Year, 1, 1));
            foreach (var g in groups)
            {
                var list = g.ToList();
                var title = mode == "Dagen" ? g.Key.ToString("dddd d MMMM yyyy", CultureInfo.CurrentCulture)
                    : mode == "Maanden" ? g.Key.ToString("MMMM yyyy", CultureInfo.CurrentCulture) : g.Key.Year.ToString();
                title = char.ToUpper(title[0]) + title.Substring(1);
        rows.Add(new HeaderRow { Title = title, Sub = $"{list.Count:N0}", Mode = mode, Year = g.Key.Year, Month = g.Key.Month });
                AddRows(mode == "Jaren" ? list.Take(cols * 2).ToList() : list);
            }
        }
        _grid.ItemsSource = rows;
        if (keepScroll && ratio > 0)
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                var sv = FindSv(_grid);
                if (sv != null) sv.ScrollToVerticalOffset(ratio * sv.ScrollableHeight);
            }));
    }

    static ScrollViewer? FindSv(DependencyObject d)
    {
        if (d is ScrollViewer sv) return sv;
        int n = VisualTreeHelper.GetChildrenCount(d);
        for (int i = 0; i < n; i++) { var r = FindSv(VisualTreeHelper.GetChild(d, i)); if (r != null) return r; }
        return null;
    }

    // ------------------------------------------------------------------ interaction
    static T? FindUp<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T t) return t;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    static PhotoItem? ItemAt(MouseEventArgs e)
    {
        var ctl = FindUp<ThumbRowControl>(e.OriginalSource as DependencyObject);
        return ctl?.HitItem(e.GetPosition(ctl));
    }

    static FrameworkElement FindTag(DependencyObject d, string tag)
    {
        while (d != null)
        {
            if (d is FrameworkElement fe && fe.Tag as string == tag) return fe;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    void Grid_MouseDown(object s, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        var src = e.OriginalSource as DependencyObject;
        if (FindTag(src, "hdr")?.DataContext is HeaderRow hr)
        {
            if (hr.Mode == "Jaren") { DrillYear(hr); e.Handled = true; }
            return;
        }
        var p = ItemAt(e);
        if (p == null) return;
        var rowCtl = FindUp<ThumbRowControl>(e.OriginalSource as DependencyObject);
        if (rowCtl != null && e.ClickCount == 1 && Keyboard.Modifiers == ModifierKeys.None && rowCtl.HitHeart(e.GetPosition(rowCtl)))
        {
            e.Handled = true;
            ToggleFav(new List<PhotoItem> { p });      // quick favourite from the hover heart
            return;
        }
        Focus();
        e.Handled = true;
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (e.ClickCount >= 2)
        {
            // double click selects
            _clickT.Stop(); _pendingOpen = null;
            p.IsSelected = true; _anchor = p;
            UpdateSelBar();
            return;
        }
        if (shift && _anchor != null)
        {
            int a = _view.IndexOf(_anchor), b = _view.IndexOf(p);
            if (a >= 0 && b >= 0) for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++) _view[i].IsSelected = true;
        }
        else if (ctrl || _all.Any(x => x.IsSelected))
        {
            // while something is selected, a click toggles selection
            p.IsSelected = !p.IsSelected; _anchor = p;
        }
        else
        {
            // single click opens the photo (short delay so a double click can select instead)
            _pendingOpen = p; _clickT.Stop(); _clickT.Start();
            return;
        }
        UpdateSelBar();
    }

    void Grid_RightClick(object s, MouseButtonEventArgs e)
    {
        var p = ItemAt(e);
        if (p == null) return;
        if (!p.IsSelected) { foreach (var x in _all.Where(x => x.IsSelected)) x.IsSelected = false; p.IsSelected = true; _anchor = p; UpdateSelBar(); }
        var sel = Selected();
        var m = new ContextMenu();
        void Add(string h, Action a) { var i = new MenuItem { Header = h }; i.Click += (_, _) => a(); m.Items.Add(i); }
        Add("Openen", () => OpenViewer(p));
        Add(sel.All(x => x.IsFav) ? "Uit favorieten halen" : "Favoriet maken", () => ToggleFav(sel));
        m.Items.Add(new Separator());
        Add("Kopiëren", () => { try { var c = new System.Collections.Specialized.StringCollection(); foreach (var x in sel) c.Add(x.Path); Clipboard.SetFileDropList(c); } catch { } });
        Add("Versturen per mail", () => _mail(sel.Select(x => x.Path).ToList()));
        Add("Exporteren…", () => Export(sel));
        Add("Tonen in map", () => System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{p.Path}\""));
        m.Items.Add(new Separator());
        Add("Verwijderen", () => DeleteMany(sel));
        m.IsOpen = true;
        e.Handled = true;
    }

    void OnKeyDown(object s, KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (_viewer.Visibility == Visibility.Visible) return;
        if (e.Key == Key.A && ctrl) { foreach (var x in _view) x.IsSelected = true; UpdateSelBar(); e.Handled = true; }
        else if (e.Key == Key.Escape) { ClearSel(); e.Handled = true; }
        else if (e.Key == Key.Delete) { DeleteMany(Selected()); e.Handled = true; }
        else if (e.Key == Key.Enter) { var p = Selected().FirstOrDefault(); if (p != null) OpenViewer(p); e.Handled = true; }
        else if (e.Key == Key.F && !ctrl) { ToggleFav(Selected()); e.Handled = true; }
        else if (e.Key == Key.Space && Experimental.On("photos.spaceQuickLook"))
        {
            var q = ThumbRowControl.HoverItem ?? Selected().FirstOrDefault();
            if (q != null) { OpenViewer(q); e.Handled = true; }
        }
    }

    void DrillYear(HeaderRow hr)
    {
        _mode.SelectedItem = "Maanden";
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var rows = _grid.ItemsSource as List<object>;
            var target = rows?.OfType<HeaderRow>().FirstOrDefault(h => h.Year == hr.Year);
            if (target != null) _grid.ScrollIntoView(target);
        }), DispatcherPriority.Loaded);
    }

    void OpenViewer(PhotoItem p)
    {
        int i = _view.IndexOf(p);
        if (i < 0) return;
        _viewer.Open(_view, i);
    }

    // ------------------------------------------------------------------ selection + actions
    List<PhotoItem> Selected() => _all.Where(x => x.IsSelected).ToList();

    void ClearSel() { foreach (var x in _all.Where(x => x.IsSelected)) x.IsSelected = false; UpdateSelBar(); }

    void UpdateSelBar()
    {
        int n = _all.Count(x => x.IsSelected);
        _selBar.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
        _selText.Text = Loc.T($"{n} geselecteerd");
        SelectionCountChanged?.Invoke(n);
    }

    void ToggleFav(List<PhotoItem> items)
    {
        if (items.Count == 0) return;
        bool setFav = !items.All(x => x.IsFav);
        foreach (var p in items)
        {
            p.IsFav = setFav;
            if (setFav) Db.Data.PhotoFavs.Add(p.Rel); else Db.Data.PhotoFavs.Remove(p.Rel);
        }
        Db.Save();
        BuildSide();
        if (_kind == "fav") ApplyFilter();
    }

    void Export(List<PhotoItem> items)
    {
        if (items.Count == 0) return;
        var d = new Microsoft.Win32.OpenFolderDialog { Title = "Exporteren naar…" };
        if (d.ShowDialog() != true) return;
        int ok = 0;
        foreach (var p in items)
        {
            try { File.Copy(p.Path, System.IO.Path.Combine(d.FolderName, p.Name), true); ok++; } catch { }
        }
        _count.Text = $"{ok} van {items.Count} geëxporteerd";
    }

    bool DeleteOne(PhotoItem p)
    {
        if (MessageBox.Show($"'{p.Name}' naar de Prullenbak verplaatsen?\n\nLet op: staat dit bestand in je iCloud Photos-map, dan kan iCloud voor Windows het ook uit iCloud verwijderen op je andere apparaten.",
            "Verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return false;
        if (!Trash(p)) return false;
        _all.Remove(p); _view.Remove(p);
        BuildSide(); ApplyFilter();
        _ = Task.Run(() => PhotoIndex.SaveCache(_root, _all));
        return true;
    }

    void DeleteMany(List<PhotoItem> items)
    {
        if (items.Count == 0) return;
        if (MessageBox.Show($"{items.Count} item(s) naar de Prullenbak verplaatsen?\n\nLet op: staan deze in je iCloud Photos-map, dan kan iCloud voor Windows ze ook uit iCloud verwijderen op je andere apparaten.",
            "Verwijderen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        foreach (var p in items) if (Trash(p)) _all.Remove(p);
        BuildSide(); ApplyFilter();
        _ = Task.Run(() => PhotoIndex.SaveCache(_root, _all));
    }

    static bool Trash(PhotoItem p)
    {
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p.Path,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            return true;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message); return false; }
    }
}
