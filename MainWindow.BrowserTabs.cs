using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using MimeKit;

namespace SleekMail;

public class BTab : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private string _title = "", _icon = "\uE8B7";
    private int _unread;
    private void N(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    public string Kind { get; set; } = "mail";          // mail | msg | photos
    public bool Pinned { get; set; }
    public string AccountId { get; set; } = "";          // mail tabs: "" = all mailboxes
    public string FolderKey { get; set; } = "";
    public string Search { get; set; } = "";
    public string Quick { get; set; } = "Alle";
    public CachedMessage? Msg { get; set; }

    public string Title { get => _title; set { _title = value; N(nameof(Title)); } }
    public string Icon { get => _icon; set { _icon = value; N(nameof(Icon)); } }
    public int Unread { get => _unread; set { if (_unread == value) return; _unread = value; N(nameof(Unread)); N(nameof(UnreadText)); N(nameof(UnreadVis)); } }
    public string UnreadText => _unread > 99 ? "99+" : _unread.ToString();
    public Visibility UnreadVis => _unread > 0 ? Visibility.Visible : Visibility.Collapsed;
    public Visibility CloseVis => Pinned ? Visibility.Collapsed : Visibility.Visible;
}

public partial class MainWindow
{
    private const string BNs = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

    private readonly ObservableCollection<BTab> _btabs = new();
    private ListBox _tabStrip = null!;
    private Grid _contentGrid = null!, _msgTabView = null!;
    private TextBlock _tvSubject = null!, _tvFrom = null!, _tvDate = null!, _tvInitial = null!;
    private Border _tvAvatar = null!;
    private WrapPanel _tvChips = null!;
    private Button _tvRemote = null!;
    private WebView2? _tabReader;
    private bool _tabReaderReady, _tabBusy;
    private BTab? _prevTab, _msgTab;
    private MimeMessage? _tvMime;
    private int _btSeq;
    private Point _tabDragStart;
    private BTab? _tabDrag;

    // ====================================================================== setup (code only, no XAML changes)
    private void InitBrowserTabs()
    {
        var res = Application.Current.Resources;
        res["BrowserTab"] = (Style)XamlReader.Parse("""
<Style XMLNS TargetType="ListBoxItem">
  <Setter Property="Foreground" Value="{DynamicResource Fg}"/>
  <Setter Property="Margin" Value="5,0,0,0"/>
  <Setter Property="Cursor" Value="Hand"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="ListBoxItem">
        <Grid>
          <Border x:Name="Bg" CornerRadius="12,12,0,0" Background="{DynamicResource Tint}" Opacity="0"/>
          <Border x:Name="Sel" CornerRadius="12,12,0,0" Background="{DynamicResource Panel}" Opacity="0"/>
          <Rectangle x:Name="Ul" Height="2" VerticalAlignment="Bottom" Fill="{DynamicResource Accent}" Margin="12,0" Opacity="0" RadiusX="1" RadiusY="1"/>
          <ContentPresenter Margin="16,10,8,10" VerticalAlignment="Center"/>
        </Grid>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True">
            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Bg" Storyboard.TargetProperty="Opacity" To="0.07" Duration="0:0:0.1"/></Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName="Bg" Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:0.18"/></Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
          <Trigger Property="IsSelected" Value="True">
            <Trigger.EnterActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName="Sel" Storyboard.TargetProperty="Opacity" To="1" Duration="0:0:0.15"/>
              <DoubleAnimation Storyboard.TargetName="Ul" Storyboard.TargetProperty="Opacity" To="1" Duration="0:0:0.15"/>
            </Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName="Sel" Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:0.15"/>
              <DoubleAnimation Storyboard.TargetName="Ul" Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:0.15"/>
            </Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Style.Triggers>
    <EventTrigger RoutedEvent="FrameworkElement.Loaded">
      <BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetProperty="Opacity" From="0" To="1" Duration="0:0:0.2"/></Storyboard></BeginStoryboard>
    </EventTrigger>
  </Style.Triggers>
</Style>
""".Replace("XMLNS", BNs));

        res["TabCloseBtn"] = (Style)XamlReader.Parse("""
<Style XMLNS TargetType="Button">
  <Setter Property="Focusable" Value="False"/>
  <Setter Property="Margin" Value="8,0,0,0"/>
  <Setter Property="Cursor" Value="Hand"/>
  <Setter Property="Template">
    <Setter.Value>
      <ControlTemplate TargetType="Button">
        <Border x:Name="B" CornerRadius="7" Width="20" Height="20" Background="Transparent">
          <TextBlock Text="&#xE711;" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="9" HorizontalAlignment="Center" VerticalAlignment="Center" Foreground="{DynamicResource Muted}"/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="B" Property="Background" Value="{DynamicResource ChipHover}"/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>
""".Replace("XMLNS", BNs));

        var tabTemplate = (DataTemplate)XamlReader.Parse("""
<DataTemplate XMLNS>
  <StackPanel Orientation="Horizontal" MaxWidth="260">
    <TextBlock Text="{Binding Icon}" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" FontSize="13" Margin="0,0,8,0" VerticalAlignment="Center" Opacity=".8"/>
    <TextBlock Text="{Binding Title}" FontWeight="Medium" MaxWidth="170" TextTrimming="CharacterEllipsis" VerticalAlignment="Center" ToolTip="{Binding Title}"/>
    <Ellipse Width="9" Height="9" Fill="{DynamicResource Danger}" Margin="8,1,0,0" VerticalAlignment="Center" Visibility="{Binding UnreadVis}" ToolTip="Ongelezen berichten"/>
    <Button Tag="tabclose" Style="{DynamicResource TabCloseBtn}" Visibility="{Binding CloseVis}" ToolTip="Tabblad sluiten (Ctrl+W)"/>
  </StackPanel>
</DataTemplate>
""".Replace("XMLNS", BNs));

        // ---- layout: tab strip between the toolbar (row 0) and the 3-pane content (row 1 -> 2)
        foreach (UIElement child in Root.Children)
        {
            int r0 = Grid.GetRow(child);
            if (r0 >= 1) Grid.SetRow(child, r0 + 1);
        }
        Root.RowDefinitions.Insert(1, new RowDefinition { Height = GridLength.Auto });
        _contentGrid = Root.Children.OfType<Grid>().First(g => Grid.GetRow(g) == 2);
        MailboxTabs.Visibility = Visibility.Collapsed;      // replaced by the browser-style tab strip

        _tabStrip = new ListBox
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            ItemsSource = _btabs, ItemContainerStyle = (Style)res["BrowserTab"], ItemTemplate = tabTemplate,
            ItemsPanel = (ItemsPanelTemplate)XamlReader.Parse("<ItemsPanelTemplate " + BNs + "><StackPanel Orientation=\"Horizontal\"/></ItemsPanelTemplate>"),
            AllowDrop = true
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(_tabStrip, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(_tabStrip, ScrollBarVisibility.Disabled);
        System.Windows.Automation.AutomationProperties.SetName(_tabStrip, "Tabbladen");
        _tabStrip.SelectionChanged += TabStrip_SelectionChanged;
        _tabStrip.PreviewMouseDown += Tab_MouseDown;
        _tabStrip.PreviewMouseMove += Tab_MouseMove;
        _tabStrip.Drop += Tab_Drop;

        var plus = new Button
        {
            Style = (Style)res["ToolBtn"], ToolTip = "Nieuw tabblad (Ctrl+T)", Margin = new Thickness(10, 0, 0, 6), Padding = new Thickness(11, 7, 11, 7),
            Content = UI.Glyph("\uE710", 13)
        };
        System.Windows.Automation.AutomationProperties.SetName(plus, "Nieuw tabblad");
        plus.Click += (_, _) => NewTab();
        var strip = new DockPanel();
        DockPanel.SetDock(plus, Dock.Right);
        strip.Children.Add(plus);
        strip.Children.Add(_tabStrip);
        var stripBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x1A, 0, 0, 0)),
            BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(20, 8, 20, 0), Child = strip
        };
        stripBorder.SetResourceReference(Border.BorderBrushProperty, "Line");
        stripBorder.MouseLeftButtonDown += (_, e) =>
        {
            // double-click on the empty part of the tab strip opens a new tab, like a browser
            if (e.ClickCount == 2 && Experimental.On("app.tabDoubleClickNew") && FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject) == null && FindAncestor<Button>(e.OriginalSource as DependencyObject) == null) NewTab();
        };
        Grid.SetRow(stripBorder, 1);
        Root.Children.Add(stripBorder);

        // ---- message tab view (hidden until a message is opened in a tab)
        _tvInitial = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 17, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _tvAvatar = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(21), Background = (Brush)res["Accent"], Child = _tvInitial, Cursor = Cursors.Hand, ToolTip = "Contactkaart" };
        _tvAvatar.MouseLeftButtonUp += (_, _) => OpenContactCard();
        _tvSubject = new TextBlock { Tag = "noloc", FontSize = 22, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        _tvFrom = new TextBlock { Tag = "noloc", FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, TextTrimming = TextTrimming.CharacterEllipsis };
        _tvFrom.MouseLeftButtonUp += (_, _) => OpenContactCard();
        _tvDate = new TextBlock { Tag = "noloc", Opacity = 0.6, FontSize = 12 };
        _tvRemote = new Button { Content = "Externe afbeeldingen laden", Style = (Style)res["AccentBtn"], Padding = new Thickness(12, 5, 12, 5), FontSize = 12, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
        _tvRemote.Click += async (_, _) => { if (_tvMime != null && _msgTab != null) await ShowTabMimeAsync(_tvMime, ++_btSeq, true); };
        _tvChips = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        var who = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        who.Children.Add(_tvFrom); who.Children.Add(_tvDate);
        var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(_tvAvatar, Dock.Left);
        row.Children.Add(_tvAvatar); row.Children.Add(who);
        var head = new StackPanel { Margin = new Thickness(34, 8, 34, 12) };
        head.Children.Add(_tvSubject); head.Children.Add(row); head.Children.Add(_tvRemote); head.Children.Add(_tvChips);
        _tabReader = new WebView2 { Margin = new Thickness(18, 0, 18, 14) };
        Grid.SetRow(_tabReader, 1);
        _msgTabView = new Grid { Visibility = Visibility.Collapsed };
        _msgTabView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _msgTabView.RowDefinitions.Add(new RowDefinition());
        _msgTabView.Children.Add(head); _msgTabView.Children.Add(_tabReader);
        Grid.SetRow(_msgTabView, 2);
        Root.Children.Add(_msgTabView);

        // ---- message list: double click / middle click / context menu
        MsgList.MouseDoubleClick += (_, e) =>
        {
            if (FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject) != null && MsgList.SelectedItem is CachedMessage m) OpenMessageTab(m);
        };
        MsgList.PreviewMouseDown += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Middle) return;
            if (FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext is CachedMessage m) { OpenMessageTab(m); e.Handled = true; }
        };
        MsgList.PreviewMouseRightButtonDown += (_, e) =>
        {
            var item = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
            if (item != null) item.IsSelected = true;
        };
        var cm = new ContextMenu();
        void AddItem(string header, Action a) { var mi = new MenuItem { Header = header }; mi.Click += (_, _) => a(); cm.Items.Add(mi); }
        AddItem("Openen in nieuw tabblad", OpenSelectedInTab); cm.Items.Add(new Separator());
        AddItem("Beantwoorden", () => OpenCompose("reply")); AddItem("Allen beantwoorden", () => OpenCompose("replyall")); AddItem("Doorsturen", () => OpenCompose("forward"));
        cm.Items.Add(new Separator());
        AddItem("Archiveren", () => BtnArchive_Click(this, new RoutedEventArgs())); AddItem("Verwijderen", () => BtnDelete_Click(this, new RoutedEventArgs()));
        AddItem("Gelezen / ongelezen", () => BtnRead_Click(this, new RoutedEventArgs())); AddItem("Vlag", () => BtnFlag_Click(this, new RoutedEventArgs()));
        cm.Items.Add(new Separator());
        AddItem("Opslaan als .eml", SaveEml); AddItem("Afdrukken", PrintMessage);
        MsgList.ContextMenu = cm;

        QuickFilter.Items.Add(new ListBoxItem { Content = "Overal zoeken", Tag = "Overal", ToolTip = "Zoek in alle mappen en accounts" });
        InitDragMove();

        SyncPinnedTabs();
        var start = _btabs.FirstOrDefault();
        if (Experimental.On("app.rememberTab") && !string.IsNullOrEmpty(Db.Settings.LastTab))
            start = _btabs.FirstOrDefault(x => x.Pinned && x.Kind == "mail" && x.AccountId == Db.Settings.LastTab) ?? start;
        _tabBusy = true;
        _tabStrip.SelectedItem = start;
        _prevTab = start;
        if (start != null && start.Kind == "mail" && !string.IsNullOrEmpty(start.AccountId)) _accountTabFilter = start.AccountId;
        _tabBusy = false;
    }

    private static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T t) return t;
            d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    // ====================================================================== pinned tabs (mailboxes + photos)
    private void SyncPinnedTabs()
    {
        if (_tabStrip == null) return;
        var want = new List<(string id, string title)> { ("", "Alle") };
        foreach (var acc in Db.Accounts)
            want.Add((acc.Id, string.IsNullOrWhiteSpace(acc.DisplayName) ? acc.Email.Split('@')[0] : acc.DisplayName));

        var selected = _tabStrip.SelectedItem as BTab;
        _tabBusy = true;
        try
        {
            for (int i = _btabs.Count - 1; i >= 0; i--)
            {
                var t = _btabs[i];
                if (t.Pinned && t.Kind == "mail" && !want.Any(w => w.id == t.AccountId)) _btabs.RemoveAt(i);
            }
            int pos = 0;
            foreach (var (id, title) in want)
            {
                var t = _btabs.FirstOrDefault(x => x.Pinned && x.Kind == "mail" && x.AccountId == id);
                if (t == null)
                {
                    t = new BTab { Kind = "mail", Pinned = true, AccountId = id, Icon = id == "" ? "\uE80F" : "\uE77B" };
                    _btabs.Insert(pos, t);
                }
                t.Title = title;
                t.Unread = id == "" ? SmartCount("SMART_INBOX", null) : Unread(id, "INBOX");
                pos++;
            }
            if (selected != null && _btabs.Contains(selected)) _tabStrip.SelectedItem = selected;
            else { _tabStrip.SelectedItem = _btabs.FirstOrDefault(); _prevTab = _btabs.FirstOrDefault(); }
        }
        finally { _tabBusy = false; }
    }

    private int _lastUnreadTotal = -1;

    private void AfterBadges()
    {
        try
        {
            int total = SmartCount("SMART_INBOX", null);
            if (_lastUnreadTotal > 0 && total == 0)
            {
                if (Experimental.On("mail.inboxZeroToast")) ShowToast("Inbox zero – alles gelezen", "\uE735");
                if (Experimental.On("mail.inboxZeroConfetti")) Confetti();
                if (Experimental.On("mail.inboxZeroSound")) { try { System.Media.SystemSounds.Asterisk.Play(); } catch { } }
            }
            _lastUnreadTotal = total;
            Title = Experimental.On("mail.titleUnread") && total > 0 ? "(" + total + ") SleekMail" : "SleekMail";
            if (Experimental.On("app.taskbarBadge")) UpdateTaskbarBadge(total);
            if (Experimental.On("app.trayUnread") && _trayIcon != null)
            {
                var tip = total > 0 ? "SleekMail – " + total + " " + Loc.T(total == 1 ? "ongelezen bericht" : "ongelezen berichten") : "SleekMail";
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }
        }
        catch { }
        if (_msgTab?.Msg == null) return;
        var m = _msgTab.Msg;
        try { if (!Cache.GetUids(m.AccountId, m.Folder).Contains(m.Uid)) CloseTab(_msgTab); }
        catch { }
    }

    private void OnFolderChangedForTabs(FolderNodeTag tag)
    {
        if (_tabStrip?.SelectedItem is not BTab t || t.Kind != "mail" || t.Pinned) return;
        t.Title = TabTitleFor(tag);
        t.Icon = tag.IsSmart ? "\uE734" : FolderGlyph(tag.FolderName);
    }

    private static string TabTitleFor(FolderNodeTag? tag)
    {
        if (tag == null) return "Nieuw tabblad";
        if (tag.IsSmart) return tag.FolderName switch { "SMART_INBOX" => "Alle postvakken", "SMART_UNREAD" => "Ongelezen", "SMART_FLAGGED" => "Met vlag", _ => "Favorieten" };
        return FolderDisplayName(tag.FolderName, tag.FolderName.Split('/', '.').Last());
    }

    // ====================================================================== tab switching
    private void TabStrip_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_tabBusy) return;
        if (_tabStrip.SelectedItem is not BTab t) return;
        if (_prevTab != null && _prevTab.Kind == "mail" && _btabs.Contains(_prevTab)) SaveMailTabState(_prevTab);
        _prevTab = t;
        if (t.Pinned && t.Kind == "mail" && Db.Settings.LastTab != t.AccountId) { Db.Settings.LastTab = t.AccountId; Db.Save(); }
        switch (t.Kind)
        {
            case "msg": ShowMsgTab(t); break;
            default: ShowMailTab(t); break;
        }
    }

    private void SaveMailTabState(BTab t)
    {
        t.FolderKey = _currentKey;
        t.Search = SearchBox.Text ?? "";
        t.Quick = _quickFilter;
    }

    private void HideSurfaces()
    {
        _msgTab = null;
        ++_btSeq; ++_renderSeq;
        _selectedMsg = null; _selectedMime = null; _tvMime = null;
        UpdateReaderActions();
        _contentGrid.Visibility = Visibility.Collapsed;
        _msgTabView.Visibility = Visibility.Collapsed;
    }

    private void ShowMailTab(BTab t)
    {
        HideSurfaces();
        _contentGrid.Visibility = Visibility.Visible;
        SearchBox.IsEnabled = true;
        BtnSidebar.IsEnabled = true;
        _showingEmpty = false;
        _accountTabFilter = string.IsNullOrEmpty(t.AccountId) ? null : t.AccountId;
        SearchBox.Text = t.Search ?? "";
        SelectQuickFilter(string.IsNullOrEmpty(t.Quick) ? "Alle" : t.Quick);
        var want = t.FolderKey;
        _currentKey = "";
        BuildTree();
        if (!string.IsNullOrEmpty(want))
        {
            var node = FindNode(FolderTree.Items, want);
            if (node != null) node.IsSelected = true;
        }
        UI.FadeIn(_contentGrid, 140);
    }


    // ====================================================================== message tabs
    private void OpenSelectedInTab()
    {
        if (MsgList.SelectedItem is CachedMessage m) OpenMessageTab(m);
        else if (_msgTab?.Msg != null) OpenMessageTab(_msgTab.Msg);
    }

    private void OpenMessageTab(CachedMessage m)
    {
        var key = m.MsgId();
        var tab = _btabs.FirstOrDefault(t => t.Kind == "msg" && t.Msg != null && t.Msg.MsgId() == key);
        if (tab == null)
        {
            tab = new BTab { Kind = "msg", Msg = m, Icon = "\uE715", Title = string.IsNullOrWhiteSpace(m.Subject) ? "(geen onderwerp)" : m.Subject };
            int idx = _tabStrip.SelectedItem is BTab cur ? _btabs.IndexOf(cur) : _btabs.Count - 1;
            _btabs.Insert(Math.Min(_btabs.Count, idx + 1), tab);
        }
        _tabStrip.SelectedItem = tab;
    }

    private async void ShowMsgTab(BTab t)
    {
        HideSurfaces();
        _msgTab = t;
        SearchBox.IsEnabled = false;
        BtnSidebar.IsEnabled = false;
        _msgTabView.Visibility = Visibility.Visible;
        UI.FadeIn(_msgTabView, 160);
        try
        {
            if (_tabReader != null && !_tabReaderReady) await InitTabReaderAsync();
            if (_msgTab == t) await RenderMsgTabAsync(t);
        }
        catch (Exception ex) { App.LogCrash("MsgTab", ex); }
    }

    private async Task InitTabReaderAsync()
    {
        if (_tabReader == null) return;
        _tabReader.DefaultBackgroundColor = System.Drawing.Color.Transparent;
        await _tabReader.EnsureCoreWebView2Async();
        var core = _tabReader.CoreWebView2;
        core.Settings.IsScriptEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsWebMessageEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.SetVirtualHostNameToFolderMapping("mail.local", _viewDir, CoreWebView2HostResourceAccessKind.Allow);
        core.NavigationStarting += (_, a) =>
        {
            var uri = a.Uri ?? "";
            if (uri.StartsWith("https://mail.local/", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return;
            a.Cancel = true;
            if (a.IsUserInitiated) OpenExternal(uri);
        };
        core.NewWindowRequested += (_, a) => { a.Handled = true; if (a.IsUserInitiated) OpenExternal(a.Uri); };
        _tabReader.ZoomFactor = Db.Settings.ReaderZoom;
        _tabReaderReady = true;
    }

    private async Task RenderMsgTabAsync(BTab t)
    {
        var msg = t.Msg;
        if (msg == null) return;
        int seq = ++_btSeq;
        _selectedMsg = msg; _selectedMime = null; _tvMime = null;
        UpdateReaderActions();
        ShowReaderStatus(_tabReader, "Bericht laden…");
        _tvInitial.Text = msg.Initial;
        _tvAvatar.Background = msg.AvatarBrush;
        _tvSubject.Text = msg.Subject;
        _tvFrom.Text = string.IsNullOrWhiteSpace(msg.SenderEmail) ? msg.Sender : msg.Sender + "  ·  " + msg.SenderEmail;
        _tvDate.Text = msg.DateLocal.ToString("dddd d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.CurrentCulture);
        _tvChips.Children.Clear();
        _tvRemote.Visibility = Visibility.Collapsed;

        var acc = Db.Accounts.FirstOrDefault(a => a.Id == msg.AccountId);
        if (acc == null) return;
        try
        {
            var mime = await GetMimeFastAsync(acc, msg);
            if (seq != _btSeq || _msgTab != t) return;
            if (mime == null) { ShowReaderStatus(_tabReader, "Bericht kon niet worden geladen."); return; }
            _selectedMime = mime; _tvMime = mime;
            UpdateReaderActions();

            if (msg.Unread)
            {
                msg.Unread = false;
                Cache.UpdateFlags(acc.Id, msg.Folder, msg.Uid, false, msg.Flagged);
                _ = _mail.SetFlagAsync(acc, msg.Folder, msg.Uid, MailKit.MessageFlags.Seen, true)
                    .ContinueWith(x => { if (x.IsFaulted) App.LogCrash("SetSeen", x.Exception!); });
                LoadFolderFromCache();
                UpdateBadges();
            }

            foreach (var att in mime.Attachments.OfType<MimePart>())
            {
                var captured = att;
                var chip = new Button
                {
                    Content = UI.IconLabel("\uE723", (att.FileName ?? "bijlage") + SizeText(att)),
                    Style = (Style)FindResource("ToolBtn"), Margin = new Thickness(0, 0, 6, 4), Background = (Brush)FindResource("Field")
                };
                chip.Click += (_, _) => OpenAttachment(captured);
                _tvChips.Children.Add(chip);
            }
            AddTabUnsubscribe(mime);
            await ShowTabMimeAsync(mime, seq, Db.Settings.RemoteImages == "Altijd");
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private async Task ShowTabMimeAsync(MimeMessage mime, int seq, bool allowRemote)
    {
        if (_tabReader == null || !_tabReaderReady) return;
        var result = await GetHtmlFastAsync(mime, _msgTab?.Msg?.MsgId() ?? "", allowRemote);
        if (seq != _btSeq || _msgTab == null) return;
        _tvRemote.Visibility = result.HasRemote && !allowRemote && Db.Settings.RemoteImages == "Vragen" ? Visibility.Visible : Visibility.Collapsed;
        if (result.Html.Length < 1_500_000)
        {
            _tabReader.CoreWebView2.NavigateToString(result.Html);
            _tabReader.ZoomFactor = Db.Settings.ReaderZoom;
            return;
        }
        var name = "tab_" + seq + "_" + Environment.TickCount64 + ".html";
        await File.WriteAllTextAsync(Path.Combine(_viewDir, name), result.Html, new UTF8Encoding(false));
        if (seq != _btSeq || _msgTab == null) { File.Delete(Path.Combine(_viewDir, name)); return; }
        _tabReader.CoreWebView2.Navigate("https://mail.local/" + name);
        _tabReader.ZoomFactor = Db.Settings.ReaderZoom;
        _viewFiles.Enqueue(name);
        while (_viewFiles.Count > 8)
        {
            try { File.Delete(Path.Combine(_viewDir, _viewFiles.Dequeue())); } catch { }
        }
    }

    private void AddTabUnsubscribe(MimeMessage mime)
    {
        try
        {
            var header = mime.Headers["List-Unsubscribe"];
            if (string.IsNullOrWhiteSpace(header)) return;
            var m = System.Text.RegularExpressions.Regex.Match(header, @"<(https?://[^>]+)>");
            string? target = m.Success ? m.Groups[1].Value : null;
            if (target == null)
            {
                var mm = System.Text.RegularExpressions.Regex.Match(header, @"<(mailto:[^>]+)>");
                if (mm.Success) target = mm.Groups[1].Value;
            }
            if (target == null) return;
            var chip = new Button
            {
                Content = UI.IconLabel("\uE711", "Uitschrijven"), Style = (Style)FindResource("ToolBtn"),
                Background = (Brush)FindResource("Field"), Margin = new Thickness(0, 0, 6, 4)
            };
            chip.Click += (_, _) =>
            {
                if (MessageBox.Show("Uitschrijven via de link van de afzender?", "Uitschrijven", MessageBoxButton.YesNo) == MessageBoxResult.Yes) OpenExternal(target);
            };
            _tvChips.Children.Add(chip);
        }
        catch { }
    }

    // ====================================================================== tab commands
    private void NewTab()
    {
        var t = new BTab
        {
            Kind = "mail", AccountId = _accountTabFilter ?? "", FolderKey = _currentKey,
            Title = TabTitleFor(_currentFolder), Icon = _currentFolder != null && !_currentFolder.IsSmart ? FolderGlyph(_currentFolder.FolderName) : "\uE734"
        };
        _btabs.Add(t);
        _tabStrip.SelectedItem = t;
    }

    private readonly HashSet<BTab> _closing = new();

    private void CloseTab(BTab t)
    {
        if (t.Pinned || !_closing.Add(t)) return;
        var container = _tabStrip.ItemContainerGenerator.ContainerFromItem(t) as UIElement;
        if (container == null || Db.Settings.ReduceMotion || !Experimental.On("app.tabFadeClose")) { CloseTabNow(t); return; }
        var fade = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(150));
        fade.Completed += (_, _) => CloseTabNow(t);
        container.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private void CloseTabNow(BTab t)
    {
        _closing.Remove(t);
        if (t.Kind == "msg" && t.Msg != null) _closedTabs.Push(t.Msg);
        int i = _btabs.IndexOf(t);
        if (i < 0) return;
        bool wasSel = ReferenceEquals(_tabStrip.SelectedItem, t);
        var next = _btabs.ElementAtOrDefault(Math.Max(0, i - 1));
        if (ReferenceEquals(_prevTab, t)) _prevTab = null;
        _btabs.Remove(t);
        if (wasSel && next != null && !ReferenceEquals(next, t)) _tabStrip.SelectedItem = next;
    }

    private void CycleTab(int dir)
    {
        if (_btabs.Count < 2) return;
        int i = _tabStrip.SelectedItem is BTab cur ? _btabs.IndexOf(cur) : 0;
        _tabStrip.SelectedItem = _btabs[(i + dir + _btabs.Count) % _btabs.Count];
    }

    /// <summary>Handles tab shortcuts. Returns true when the normal mail shortcuts must be skipped.</summary>
    private bool HandleTabKeys(KeyEventArgs e)
    {
        if (HandleExtraKeys(e)) return true;
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var k = e.Key;
        if (ctrl && k == Key.T) { NewTab(); e.Handled = true; return true; }
        if (ctrl && k == Key.W) { if (_tabStrip.SelectedItem is BTab t) CloseTab(t); e.Handled = true; return true; }
        if (ctrl && k == Key.Tab) { CycleTab(shift ? -1 : 1); e.Handled = true; return true; }
        if (ctrl && k == Key.O) { OpenSelectedInTab(); e.Handled = true; return true; }
        bool typing = Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is PasswordBox;
        bool mailVisible = _contentGrid.Visibility == Visibility.Visible;
        if (mailVisible && !typing && !ctrl && (k == Key.J || k == Key.K) && _messages.Count > 0)
        {
            int cur = MsgList.SelectedIndex;
            int next = Math.Clamp(cur + (k == Key.J ? 1 : -1), 0, _messages.Count - 1);
            if (cur < 0) next = 0;
            MsgList.SelectedIndex = next;
            MsgList.ScrollIntoView(MsgList.SelectedItem);
            e.Handled = true; return true;
        }
        return false;
    }

    private void Tab_MouseDown(object sender, MouseButtonEventArgs e)
    {
        var src = e.OriginalSource as DependencyObject;
        if (FindAncestor<ListBoxItem>(src)?.DataContext is not BTab t) return;
        var btn = FindAncestor<Button>(src);
        if (e.ChangedButton == MouseButton.Left && btn?.Tag as string == "tabclose") { CloseTab(t); e.Handled = true; return; }
        if (e.ChangedButton == MouseButton.Middle) { CloseTab(t); e.Handled = true; return; }
        if (e.ChangedButton == MouseButton.Left) { _tabDragStart = e.GetPosition(null); _tabDrag = t; }
    }

    private void Tab_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _tabDrag == null || _tabDrag.Pinned) return;
        var d = e.GetPosition(null) - _tabDragStart;
        if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance) return;
        var t = _tabDrag; _tabDrag = null;
        DragDrop.DoDragDrop(_tabStrip, t, DragDropEffects.Move);
    }

    private void Tab_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(BTab)) is not BTab t) return;
        var target = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext as BTab;
        int from = _btabs.IndexOf(t);
        int to = target == null ? _btabs.Count - 1 : _btabs.IndexOf(target);
        to = Math.Max(to, _btabs.Count(x => x.Pinned));
        if (from < 0 || to < 0 || from == to) return;
        _tabBusy = true;
        var sel = _tabStrip.SelectedItem;
        _btabs.Move(from, to);
        _tabStrip.SelectedItem = sel;
        _tabBusy = false;
    }

    // ====================================================================== drag a message onto a folder
    private Point _dragStart;
    private CachedMessage? _dragMsg;

    private FolderNodeTag? TagUnder(DragEventArgs e) =>
        FindAncestor<TreeViewItem>(e.OriginalSource as DependencyObject)?.Tag as FolderNodeTag;

    private void InitDragMove()
    {
        MsgList.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _dragStart = e.GetPosition(null);
            _dragMsg = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext as CachedMessage;
        };
        MsgList.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragMsg == null) return;
            var d = e.GetPosition(null) - _dragStart;
            if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            var m = _dragMsg; _dragMsg = null;
            DragDrop.DoDragDrop(MsgList, new DataObject("sleek-msg", m), DragDropEffects.Move);
        };
        FolderTree.AllowDrop = true;
        FolderTree.DragOver += (_, e) =>
        {
            var tag = TagUnder(e);
            var m = e.Data.GetData("sleek-msg") as CachedMessage;
            bool ok = m != null && tag != null && !tag.IsSmart && !tag.IsAccount && !tag.IsNoSelect && tag.AccountId == m.AccountId && tag.FolderName != m.Folder;
            e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        FolderTree.Drop += async (_, e) =>
        {
            var tag = TagUnder(e);
            if (e.Data.GetData("sleek-msg") is not CachedMessage m || tag == null || tag.IsSmart || tag.IsAccount || tag.AccountId != m.AccountId) return;
            var acc = Db.Accounts.FirstOrDefault(a => a.Id == m.AccountId);
            if (acc == null) return;
            try
            {
                await _mail.MoveOrDeleteAsync(acc, m.Folder, m.Uid, tag.FolderName);
                LoadFolderFromCache();
                UpdateBadges();
            }
            catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
        };
    }
}

