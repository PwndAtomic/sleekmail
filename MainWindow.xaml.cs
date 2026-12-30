using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using MailKit;
using Microsoft.Web.WebView2.Core;
using MimeKit;

namespace SleekMail;

public class FolderNodeTag
{
    public string AccountId { get; set; } = "";
    public string FolderName { get; set; } = "";
    public bool IsSmart { get; set; }
    public bool IsAccount { get; set; }
    public bool IsNoSelect { get; set; }
}

public partial class MainWindow : Window
{
    private readonly MailService _mail = new();
    private readonly DispatcherTimer _pollTimer = new();
    private readonly DispatcherTimer _scheduleTimer = new();
    private readonly bool _startHidden;

    private readonly Dictionary<string, List<FolderInfo>> _folderCache = new();
    private readonly List<(Border Badge, TextBlock Text, Func<int> Count)> _badges = new();
    private readonly Dictionary<string, int> _statusUnread = new();
    private readonly HashSet<string> _primedMessages = new();
    private readonly HashSet<string> _primedAccounts = new();
    private readonly HashSet<string> _idleStarted = new();
    private readonly Queue<string> _viewFiles = new();
    private readonly string _viewDir = Path.Combine(App.DataDir, "view");

    private ObservableCollection<CachedMessage> _messages = new();
    private List<CachedMessage> _allFolderMessages = new();
    private FolderNodeTag? _currentFolder;
    private CachedMessage? _selectedMsg;
    private MimeMessage? _selectedMime;
    private CancellationTokenSource? _folderSyncCts;
    private int _renderSeq;
    private int _treeSeq;
    private string? _accountTabFilter;
    private bool _webViewReady;
    private bool _forceExit;
    private bool _suppressSelect;
    private bool _refreshing;
    private bool _processingScheduled;
    private readonly DispatcherTimer _searchTimer = new() { Interval = TimeSpan.FromMilliseconds(180) };
    private bool _promptedAddAccount;
    private DateTime _lastStatusRun = DateTime.MinValue;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private WidgetWindow? _widget;
    private Dictionary<(string, string), int> _unreadMap = new();
    private readonly Dictionary<string, string> _folderErrors = new();
    private string _quickFilter = "Alle";
    private string _currentKey = "";
    private bool _showingEmpty;
    private static string FolderCachePath => Path.Combine(App.DataDir, "folders.json");

    public MainWindow(bool startHidden)
    {
        InitializeComponent();
        _startHidden = startHidden;
        Cache.Init();
        LoadFolderCacheFromDisk();
        try
        {
            if (Directory.Exists(_viewDir)) Directory.Delete(_viewDir, true);
        }
        catch { }
        Directory.CreateDirectory(_viewDir);

        if (startHidden)
        {
            WindowState = WindowState.Minimized;
            ShowInTaskbar = false;
        }
        else
        {
            var wa = SystemParameters.WorkArea;
            Width = Math.Min(Db.Settings.WindowWidth, wa.Width * 0.82);
            Height = Math.Min(Db.Settings.WindowHeight, wa.Height * 0.82);
        }
        ColSide.Width = new GridLength(Db.Settings.SidebarWidth);
        ColList.Width = new GridLength(Db.Settings.ListWidth);

        Topmost = Db.Settings.AlwaysOnTop;
        InitToolbarLabels();
        InitTray();
        MsgList.ItemsSource = _messages;
        ApplyGrouping();
        InitBrowserTabs();
        InitSectionButtons();
        UpdateReaderActions();
        _sideSaved = Math.Clamp(Db.Settings.SidebarWidth, 180, 420);
        _listSaved = Math.Clamp(Db.Settings.ListWidth, 220, 560);
        SizeChanged += (_, _) => FitColumns();
        Loaded += (_, _) => FitColumns();
        TaskbarItemInfo = new TaskbarItemInfo();
        Notifier.Init(() => Dispatcher.BeginInvoke(new Action(RestoreWindow)));
        Application.Current.SessionEnding += (_, _) => _forceExit = true;

        Loaded += async (_, _) =>
        {
            try
            {
                UI.ApplyMica(this, Db.Settings.UseMica);
                ApplyAppearance();
                UI.FadeIn(Root, 260);
                var webTask = InitWebViewAsync();
                _unreadMap = Cache.GetUnreadMap();
                BuildTree();
                StartIdleAll();
                _ = WarmUpAsync();
                if (_startHidden)
                {
                    Hide();
                    ShowInTaskbar = true;
                    WindowState = WindowState.Normal;
                }
                await webTask;
                var work = Db.Accounts.ToList().Select(a => RefreshInboxAsync(a.Id)).ToList();
                work.Add(RefreshFoldersAsync(true));
                await Task.WhenAll(work);
                _ = PrefetchInboxesAsync();
                if (Db.Accounts.Count == 0 && !_promptedAddAccount && !_startHidden)
                {
                    _promptedAddAccount = true;
                    OpenAddAccount();
                }
                if (Db.Settings.ShowWidget) ToggleWidget(true);
            }
            catch (Exception ex) { App.LogCrash("MainWindow.Loaded", ex); }
        };

        Closing += OnWindowClosing;
        PreviewKeyDown += OnPreviewKeyDown;

        _mail.InboxChanged += id => Dispatcher.BeginInvoke(new Action(async () => await RefreshInboxAsync(id)));

        _pollTimer.Interval = TimeSpan.FromSeconds(Math.Max(10, Db.Settings.PollIntervalSeconds));
        _pollTimer.Tick += async (_, _) => await BackgroundRefreshAsync();
        _pollTimer.Start();

        _searchTimer.Tick += (_, _) => { _searchTimer.Stop(); ApplySearchAndDiff(); };
        _scheduleTimer.Interval = TimeSpan.FromSeconds(20);
        _scheduleTimer.Tick += async (_, _) => await ProcessScheduledMailsAsync();
        _scheduleTimer.Start();
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            Db.Settings.WindowWidth = Width;
            Db.Settings.WindowHeight = Height;
        }
        Db.Settings.SidebarWidth = _sideSaved;
        Db.Settings.ListWidth = _listSaved;
        Db.Save();

        if (!_forceExit && Db.Settings.RunInBackground)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        _pollTimer.Stop();
        _scheduleTimer.Stop();
        _searchTimer.Stop();
        if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }
        _widget?.ForceClose();
        _mail.Dispose();
        Application.Current.Shutdown();
    }

    public void ExitApp()
    {
        _forceExit = true;
        Close();
    }

    private static void Tip(Button b, string glyph, string tip)
    {
        b.Content = UI.Glyph(glyph, 16);
        b.ToolTip = tip;
    }

    private void InitToolbarLabels()
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(UI.Glyph("\uE710", 14));
        content.Children.Add(new TextBlock { Text = "Nieuw", Margin = new Thickness(7, 0, 0, 0), FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        BtnNew.Content = content;
        BtnNew.ToolTip = "Nieuw bericht (Ctrl+N)";
        Tip(BtnReply, "\uE97A", "Beantwoorden (Ctrl+R)");
        Tip(BtnReplyAll, "\uEE95", "Allen beantwoorden (Ctrl+Shift+R)");
        Tip(BtnForward, "\uE72A", "Doorsturen (Ctrl+Shift+F)");
        Tip(BtnArchive, "\uE7B8", "Archiveren (Ctrl+E)");
        Tip(BtnDelete, "\uE74D", "Verwijderen (Del)");
        Tip(BtnMove, "\uE8DE", "Verplaatsen naar...");
        Tip(BtnRead, "\uE715", "Gelezen / ongelezen (Ctrl+Shift+U)");
        Tip(BtnFlag, "\uE7C1", "Vlag (Ctrl+Shift+L)");
        Tip(BtnAttach, "\uE723", "Bijlagen opslaan");
        Tip(BtnRefresh, "\uE72C", "Vernieuwen (F5)");
        Tip(BtnMore, "\uE712", "Meer (Ctrl+K: commandopalet)");
        Tip(BtnSettings, "\uE713", "Instellingen (Ctrl+,)");
    }

    private void InitTray()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon { Text = "SleekMail", Visible = true };
        try
        {
            var info = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico"));
            _trayIcon.Icon = new System.Drawing.Icon(info.Stream);
        }
        catch { _trayIcon.Icon = System.Drawing.SystemIcons.Application; }

        _trayIcon.DoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(RestoreWindow));
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(Loc.T("Openen"), null, (_, _) => Dispatcher.BeginInvoke(new Action(RestoreWindow)));
        menu.Items.Add(Loc.T("Widget tonen/verbergen"), null, (_, _) => Dispatcher.BeginInvoke(new Action(() => ToggleWidget(_widget == null || !_widget.IsVisible))));
        menu.Items.Add(Loc.T("Afsluiten"), null, (_, _) => Dispatcher.BeginInvoke(new Action(ExitApp)));
        _trayIcon.ContextMenuStrip = menu;
    }

    public System.Windows.Forms.NotifyIcon? TrayIcon => _trayIcon;

    public void RestoreWindow()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    public void ToggleWidget(bool show)
    {
        try
        {
            Db.Settings.ShowWidget = show;
            if (show)
            {
                if (_widget == null || !_widget.IsAlive) _widget = new WidgetWindow(this);
                _widget.Show();
                _widget.RefreshData();
            }
            else _widget?.Hide();
        }
        catch (Exception ex) { App.LogCrash("ToggleWidget", ex); }
    }

    public void ApplyAppearance()
    {
        var s = Db.Settings;
        FontSize = s.UiFontSize;
        MsgList.FontSize = s.ListFontSize;
        var pad = s.ListDensity switch
        {
            "Compact" => new Thickness(12, 6, 12, 6),
            "Ruim" => new Thickness(12, 16, 12, 16),
            _ => new Thickness(12, 10, 12, 10)
        };
        Application.Current.Resources["RowPad"] = pad;
        Application.Current.Resources["AvatarVisibility"] = s.ShowAvatars ? Visibility.Visible : Visibility.Collapsed;
        if (_webViewReady) ReaderView.ZoomFactor = s.ReaderZoom;
        if (_tabReaderReady && _tabReader != null) _tabReader.ZoomFactor = s.ReaderZoom;
        _pollTimer.Interval = TimeSpan.FromSeconds(Math.Max(10, s.PollIntervalSeconds));
    }

    // ---------------- WebView ----------------

    private async Task InitWebViewAsync()
    {
        try
        {
            ReaderView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
            await ReaderView.EnsureCoreWebView2Async();
            var core = ReaderView.CoreWebView2;
            core.Settings.IsScriptEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.Settings.AreDevToolsEnabled = false;
            core.SetVirtualHostNameToFolderMapping("mail.local", _viewDir, CoreWebView2HostResourceAccessKind.Allow);
            ReaderView.ZoomFactor = Db.Settings.ReaderZoom;

            core.NavigationStarting += (_, args) =>
            {
                var uri = args.Uri ?? "";
                if (uri.StartsWith("https://mail.local/", StringComparison.OrdinalIgnoreCase)) return;
                if (uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return;
                args.Cancel = true;
                if (args.IsUserInitiated) OpenExternal(uri);
            };
            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (args.IsUserInitiated) OpenExternal(args.Uri);
            };
            _webViewReady = true;
            ShowEmpty(true);
        }
        catch (Exception ex)
        {
            App.LogCrash("InitWebView", ex);
            TxtSubject.Text = "WebView2 Runtime ontbreekt of kon niet starten.";
        }
    }

    private void OpenExternal(string uri)
    {
        try
        {
            if (uri.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            {
                var addr = Uri.UnescapeDataString(uri.Substring(7).Split('?')[0]);
                OpenCompose("new", addr);
                return;
            }
            if (uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch (Exception ex) { App.LogCrash("OpenExternal", ex); }
    }

    // ---------------- Tree ----------------

    private static string FolderDisplayName(string fullName, string name) =>
        fullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase) ? "Postvak IN" : name;

    private static string FolderGlyph(string fullName)
    {
        var n = fullName.ToLowerInvariant();
        if (n == "inbox") return "\uE715";
        if (n.Contains("sent") || n.Contains("verzonden")) return "\uE724";
        if (n.Contains("draft") || n.Contains("concept")) return "\uE70F";
        if (n.Contains("trash") || n.Contains("deleted") || n.Contains("prullen")) return "\uE74D";
        if (n.Contains("archive") || n.Contains("archief") || n.Contains("all mail")) return "\uE7B8";
        if (n.Contains("junk") || n.Contains("spam")) return "\uE7BA";
        return "\uE8B7";
    }

    private StackPanel MakeHeader(string glyph, string name, Func<int> count)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
        sp.Children.Add(new TextBlock
        {
            Text = glyph,
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        sp.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150 });
        var txt = new TextBlock { Foreground = Brushes.White, FontSize = 10.5, FontWeight = FontWeights.Bold };
        var badge = new Border
        {
            Background = (Brush)FindResource("Danger"),
            CornerRadius = new CornerRadius(5),
            Width = 9,
            Height = 9,
            Margin = new Thickness(8, 1, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        txt.HorizontalAlignment = HorizontalAlignment.Center;
        sp.Children.Add(badge);
        _badges.Add((badge, txt, count));
        return sp;
    }

    private static string TagKey(FolderNodeTag tag) => tag.IsSmart ? "smart|" + tag.FolderName : tag.AccountId + "|" + tag.FolderName;

    private int Unread(string accountId, string folder) => _unreadMap.TryGetValue((accountId, folder), out var n) ? n : 0;

    private int SmartCount(string type, string? accountFilter)
    {
        int sum = 0;
        foreach (var kv in _unreadMap)
        {
            if (!string.IsNullOrEmpty(accountFilter) && kv.Key.Item1 != accountFilter) continue;
            if (type == "SMART_INBOX" && !kv.Key.Item2.Equals("INBOX", StringComparison.OrdinalIgnoreCase)) continue;
            if (type == "SMART_FLAGGED") return 0;
            sum += kv.Value;
        }
        return sum;
    }

    private void LoadFolderCacheFromDisk()
    {
        try
        {
            if (!File.Exists(FolderCachePath)) return;
            var data = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, List<FolderInfo>>>(File.ReadAllText(FolderCachePath));
            if (data != null) foreach (var kv in data) _folderCache[kv.Key] = kv.Value;
        }
        catch (Exception ex) { App.LogCrash("FolderCache.Load", ex); }
    }

    private void SaveFolderCacheToDisk()
    {
        try { File.WriteAllText(FolderCachePath, System.Text.Json.JsonSerializer.Serialize(_folderCache)); }
        catch (Exception ex) { App.LogCrash("FolderCache.Save", ex); }
    }

    private void StartIdleAll()
    {
        foreach (var acc in Db.Accounts.ToList())
            if (_idleStarted.Add(acc.Id)) _mail.StartIdle(acc);
    }

    private async Task<(AccountInfo Acc, List<FolderInfo>? Folders, string? Error)> FetchFoldersAsync(AccountInfo acc)
    {
        try { return (acc, await _mail.GetFoldersAsync(acc), null); }
        catch (Exception ex)
        {
            App.LogCrash("Folders " + acc.Email, ex);
            return (acc, null, ex.Message);
        }
    }

    private async Task RefreshFoldersAsync(bool force)
    {
        var accounts = Db.Accounts.ToList().Where(a => force || !_folderCache.ContainsKey(a.Id)).ToList();
        if (accounts.Count == 0) return;
        var results = await Task.WhenAll(accounts.Select(FetchFoldersAsync));
        bool changed = false;
        foreach (var (acc, folders, error) in results)
        {
            if (folders == null)
            {
                _folderErrors[acc.Id] = error ?? "Onbekende fout";
                if (!_folderCache.ContainsKey(acc.Id)) changed = true;
                continue;
            }
            _folderErrors.Remove(acc.Id);
            var oldJson = _folderCache.TryGetValue(acc.Id, out var old) ? System.Text.Json.JsonSerializer.Serialize(old) : "";
            if (oldJson != System.Text.Json.JsonSerializer.Serialize(folders))
            {
                _folderCache[acc.Id] = folders;
                changed = true;
            }
        }
        if (changed)
        {
            SaveFolderCacheToDisk();
            BuildTree();
        }
    }

    public async Task LoadAccountsAndTreeAsync(bool refetch)
    {
        _unreadMap = Cache.GetUnreadMap();
        BuildTree();
        StartIdleAll();
        await RefreshFoldersAsync(refetch);
    }

    private void BuildTree()
    {
        var selKey = _currentKey;
        BuildMailboxTabs();
        FolderTree.Items.Clear();
        _badges.Clear();
        TreeViewItem? toSelect = null;
        TreeViewItem? firstSmart = null;

        TreeViewItem Smart(string glyph, string title, string type, Func<int> count)
        {
            var tag = new FolderNodeTag { IsSmart = true, FolderName = type };
            var it = new TreeViewItem { Header = MakeHeader(glyph, title, count), Tag = tag };
            firstSmart ??= it;
            if (TagKey(tag) == selKey) toSelect = it;
            return it;
        }

        var fav = new TreeViewItem { Header = MakeHeader("\uE734", "Favorieten", () => 0), IsExpanded = true };
        fav.Items.Add(Smart("\uE715", "Alle postvakken", "SMART_INBOX", () => SmartCount("SMART_INBOX", _accountTabFilter)));
        fav.Items.Add(Smart("\uE8C3", "Ongelezen", "SMART_UNREAD", () => SmartCount("SMART_UNREAD", _accountTabFilter)));
        fav.Items.Add(Smart("\uE7C1", "Met vlag", "SMART_FLAGGED", () => 0));
        FolderTree.Items.Add(fav);

        foreach (var acc in Db.Accounts.ToList())
        {
            if (!string.IsNullOrEmpty(_accountTabFilter) && acc.Id != _accountTabFilter) continue;
            var accItem = new TreeViewItem
            {
                Header = MakeHeader("\uE77B", string.IsNullOrWhiteSpace(acc.DisplayName) ? acc.Email : acc.DisplayName, () => Unread(acc.Id, "INBOX")),
                IsExpanded = true,
                Tag = new FolderNodeTag { AccountId = acc.Id, IsAccount = true },
                ContextMenu = BuildFolderMenu(acc, null)
            };
            FolderTree.Items.Add(accItem);

            if (_folderCache.TryGetValue(acc.Id, out var list))
            {
                AddFolderNodes(accItem, acc, list);
            }
            else
            {
                var msg = _folderErrors.TryGetValue(acc.Id, out var err) ? "Kan niet verbinden: " + err : "Verbinden...";
                accItem.Items.Add(new TreeViewItem
                {
                    Header = new TextBlock { Text = msg, TextWrapping = TextWrapping.Wrap, MaxWidth = 190, Opacity = 0.65, FontSize = 12 },
                    IsEnabled = false
                });
            }
        }

        if (toSelect == null) toSelect = FindNode(FolderTree.Items, selKey) ?? firstSmart;
        if (toSelect != null) toSelect.IsSelected = true;
        UpdateBadges();
    }

    private static TreeViewItem? FindNode(ItemCollection items, string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        foreach (var o in items)
        {
            if (o is not TreeViewItem tvi) continue;
            if (tvi.Tag is FolderNodeTag tag && !tag.IsAccount && TagKey(tag) == key) return tvi;
            var inner = FindNode(tvi.Items, key);
            if (inner != null) return inner;
        }
        return null;
    }

    private void AddFolderNodes(TreeViewItem parent, AccountInfo acc, List<FolderInfo> folders)
    {
        foreach (var f in folders)
        {
            var full = f.FullName;
            var item = new TreeViewItem
            {
                Header = MakeHeader(FolderGlyph(full), FolderDisplayName(full, f.Name), () =>
                    Math.Max(Unread(acc.Id, full), _statusUnread.TryGetValue(acc.Id + "|" + full, out var n) ? n : 0)),
                Tag = new FolderNodeTag { AccountId = acc.Id, FolderName = full, IsNoSelect = f.NoSelect },
                IsExpanded = f.Children.Count > 0 && full.Equals("[Gmail]", StringComparison.OrdinalIgnoreCase),
                ContextMenu = BuildFolderMenu(acc, full)
            };
            parent.Items.Add(item);
            AddFolderNodes(item, acc, f.Children);
        }
    }

    private MenuItem Mi(string header, Func<Task> action)
    {
        var mi = new MenuItem { Header = header };
        mi.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "SleekMail", MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        return mi;
    }

    private ContextMenu BuildFolderMenu(AccountInfo acc, string? fullName)
    {
        var cm = new ContextMenu();
        if (fullName != null)
        {
            cm.Items.Add(Mi("Alles als gelezen markeren", async () =>
            {
                await _mail.MarkAllReadAsync(acc, fullName);
                LoadFolderFromCache();
                UpdateBadges();
            }));
        }
        cm.Items.Add(Mi("Nieuwe map...", async () =>
        {
            var name = UI.Prompt(this, "Nieuwe map", "Naam van de nieuwe map:");
            if (string.IsNullOrWhiteSpace(name)) return;
            await _mail.CreateFolderAsync(acc, fullName, name.Trim());
            await LoadAccountsAndTreeAsync(true);
        }));
        if (fullName != null)
        {
            cm.Items.Add(Mi("Map hernoemen...", async () =>
            {
                var cur = fullName.Split('/', '.').Last();
                var name = UI.Prompt(this, "Map hernoemen", "Nieuwe naam:", cur);
                if (string.IsNullOrWhiteSpace(name)) return;
                await _mail.RenameFolderAsync(acc, fullName, name.Trim());
                await LoadAccountsAndTreeAsync(true);
            }));
            cm.Items.Add(Mi("Map verwijderen", async () =>
            {
                if (MessageBox.Show("Map '" + fullName + "' en alle berichten erin verwijderen?", "SleekMail", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                await _mail.DeleteFolderAsync(acc, fullName);
                await LoadAccountsAndTreeAsync(true);
            }));
        }
        return cm;
    }

    private void BuildMailboxTabs()
    {
        // The old sidebar chips were replaced by the browser-style tab strip.
        MailboxTabs.Visibility = Visibility.Collapsed;
        SyncPinnedTabs();
    }

    private Button MakeTabChip(string label, string? accId, int unread)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        if (accId != null)
        {
            sp.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Width = 8,
                Height = 8,
                Fill = UI.AvatarBrushFor(accId),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        sp.Children.Add(new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 110, TextTrimming = TextTrimming.CharacterEllipsis });
        if (unread > 0)
        {
            sp.Children.Add(new Border
            {
                Background = (Brush)FindResource("Danger"),
                CornerRadius = new CornerRadius(8),
                MinWidth = 16,
                Padding = new Thickness(4, 0, 4, 0),
                Margin = new Thickness(6, 0, 0, 0),
                Child = new TextBlock { Text = unread > 99 ? "99+" : unread.ToString(), Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center }
            });
        }
        bool active = _accountTabFilter == accId;
        var btn = new Button
        {
            Content = sp,
            Style = (Style)FindResource(active ? "AccentBtn" : "ToolBtn"),
            Margin = new Thickness(0, 0, 4, 4),
            Padding = new Thickness(10, 4, 10, 4)
        };
        if (!active) btn.Background = (Brush)FindResource("Field");
        AutomationProperties.SetName(btn, "Postvak " + label);
        btn.Click += async (_, _) =>
        {
            _accountTabFilter = accId;
            BuildTree();
            if (_currentFolder != null && _currentFolder.IsSmart) LoadFolderFromCache();
            await Task.CompletedTask;
        };
        return btn;
    }

    private void UpdateBadges()
    {
        _unreadMap = Cache.GetUnreadMap();
        foreach (var (badge, text, count) in _badges)
        {
            int n;
            try { n = count(); } catch { n = 0; }
            badge.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed;
            text.Text = n > 99 ? "99+" : n.ToString();
        }
        BuildMailboxTabs();
        int total = SmartCount("SMART_INBOX", null);
        TaskbarItemInfo.Overlay = UI.CreateBadgeOverlay(total);
        if (_trayIcon != null) _trayIcon.Text = total > 0 ? "SleekMail (" + total + " ongelezen)" : "SleekMail";
        _widget?.RefreshData();
        AfterBadges();
    }

    // ---------------- Folder / list ----------------

    private async void FolderTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is not TreeViewItem item || item.Tag is not FolderNodeTag tag || tag.IsAccount || tag.IsNoSelect) return;

        var newKey = TagKey(tag);
        if (_msgTab != null) return;
        if (_currentFolder != null && newKey == _currentKey) return;
        _currentKey = newKey;
        _currentFolder = tag;
        OnFolderChangedForTabs(tag);
        ShowEmpty();
        _folderSyncCts?.Cancel();
        var cts = new CancellationTokenSource();
        _folderSyncCts = cts;

        _suppressSelect = true;
        _messages = new ObservableCollection<CachedMessage>();
        MsgList.ItemsSource = _messages;
        ApplyGrouping();
        _suppressSelect = false;
        _selectedMsg = null;
        LoadFolderFromCache();

        if (tag.IsSmart) return;
        var acc = Db.Accounts.FirstOrDefault(a => a.Id == tag.AccountId);
        if (acc == null) return;
        _statusUnread.Remove(acc.Id + "|" + tag.FolderName);

        try
        {
            bool changed = await _mail.SyncFolderAsync(acc, tag.FolderName, cts.Token);
            if (cts.IsCancellationRequested) return;
            if (changed) LoadFolderFromCache();
            UpdateBadges();
            PrefetchFolder(acc, tag.FolderName, cts.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private void PrefetchFolder(AccountInfo acc, string folder, CancellationToken ct)
    {
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        var targets = _messages.Where(m => m.AccountId == acc.Id && m.Folder == folder).Take(Math.Clamp(Db.Settings.PrefetchCount, 0, 100)).Select(m => m.Uid).ToList();
        if (targets.Count == 0) return;
        _ = Task.Run(async () =>
        {
            foreach (var uid in targets)
            {
                if (ct.IsCancellationRequested) return;
                try { await _mail.GetMessageAsync(acc, folder, uid, ct); } catch { }
            }
        });
    }

    private void LoadFolderFromCache()
    {
        if (_currentFolder == null) return;
        _allFolderMessages = _currentFolder.IsSmart
            ? Cache.GetSmart(_currentFolder.FolderName, _accountTabFilter, Db.Settings.ShowCount)
            : Cache.GetMessages(_currentFolder.AccountId, _currentFolder.FolderName, Db.Settings.ShowCount);
        ApplySearchAndDiff();
        if (_msgTab == null && MsgList.SelectedItem == null && !_showingEmpty) ShowEmpty();
    }

    private static bool SameRow(CachedMessage a, CachedMessage b) =>
        a.Unread == b.Unread && a.Flagged == b.Flagged && a.HasAttachment == b.HasAttachment && a.Preview == b.Preview && a.Subject == b.Subject;

    private void ApplySearchAndDiff()
    {
        var q = SearchBox.Text.Trim();
        IEnumerable<CachedMessage> source = _allFolderMessages;
        if (_quickFilter == "Overal" && q.Length >= 2)
            source = Cache.Search(q, 300, _accountTabFilter);
        else if (!string.IsNullOrEmpty(q))
            source = source.Where(m =>
                m.Sender.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.SenderEmail.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Subject.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                m.Preview.Contains(q, StringComparison.OrdinalIgnoreCase));
        source = _quickFilter switch
        {
            "Ongelezen" => source.Where(m => m.Unread),
            "Vlag" => source.Where(m => m.Flagged),
            "Bijlage" => source.Where(m => m.HasAttachment),
            _ => source
        };
        var target = source.ToList();

        var selKey = (MsgList.SelectedItem as CachedMessage)?.MsgId() ?? _selectedMsg?.MsgId();
        _suppressSelect = true;
        try
        {
            var targetKeys = new HashSet<string>(target.Select(m => m.MsgId()));
            for (int i = _messages.Count - 1; i >= 0; i--)
                if (!targetKeys.Contains(_messages[i].MsgId())) _messages.RemoveAt(i);

            for (int i = 0; i < target.Count; i++)
            {
                var item = target[i];
                var key = item.MsgId();
                if (i < _messages.Count && _messages[i].MsgId() == key)
                {
                    if (!SameRow(_messages[i], item)) _messages[i] = item;
                    continue;
                }
                int found = -1;
                for (int j = i + 1; j < _messages.Count; j++)
                    if (_messages[j].MsgId() == key) { found = j; break; }
                if (found >= 0)
                {
                    _messages.Move(found, i);
                    if (!SameRow(_messages[i], item)) _messages[i] = item;
                }
                else _messages.Insert(i, item);
            }

            if (selKey != null)
            {
                var again = _messages.FirstOrDefault(m => m.MsgId() == selKey);
                if (again != null)
                {
                    if (!ReferenceEquals(MsgList.SelectedItem, again)) MsgList.SelectedItem = again;
                    if (_msgTab == null) _selectedMsg = again;
                }
            }
        }
        finally { _suppressSelect = false; }
        UpdateListInfo(target);
        if (_msgTab == null && MsgList.SelectedItem == null && !_showingEmpty) ShowEmpty();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchTimer.Stop();
        _searchTimer.Start();
    }

    // ---------------- Reading ----------------

    private async void MsgList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelect || HeaderCard == null) return;
        if (_msgTab != null) return;
        if (MsgList.SelectedItem is not CachedMessage msg) { ShowEmpty(); return; }
        _selectedMsg = msg;
        _selectedMime = null;
        UpdateReaderActions();
        int seq = ++_renderSeq;
        ShowReaderStatus(ReaderView, "Bericht laden…");

        _showingEmpty = false;
        TxtAvatar.Text = msg.Initial;
        AvatarBorder.Background = msg.AvatarBrush;
        TxtSubject.Text = msg.Subject;
        TxtFromDate.Text = string.IsNullOrWhiteSpace(msg.SenderEmail) ? msg.Sender : msg.Sender + "  ·  " + msg.SenderEmail;
        TxtDate.Text = msg.DateLocal.ToString("dddd d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.CurrentCulture);
        TxtTo.Text = "";
        AttachmentChips.Children.Clear();
        BtnLoadRemote.Visibility = Visibility.Collapsed;
        if (HeaderCard.Visibility != Visibility.Visible) HeaderCard.Visibility = Visibility.Visible;
        UI.FadeSlide(HeaderCard, 6, 200);

        var acc = Db.Accounts.FirstOrDefault(a => a.Id == msg.AccountId);
        if (acc == null) return;

        try
        {
            var mime = await GetMimeFastAsync(acc, msg);
            if (seq != _renderSeq || _msgTab != null) return;
            if (mime == null) { ShowReaderStatus(ReaderView, "Bericht kon niet worden geladen. Selecteer het opnieuw of vernieuw de map."); return; }
            _selectedMime = mime;
            UpdateReaderActions();
            ShowRecipients(mime, msg);

            if (msg.Unread)
            {
                Cache.UpdateFlags(acc.Id, msg.Folder, msg.Uid, false, msg.Flagged);
                _ = _mail.SetFlagAsync(acc, msg.Folder, msg.Uid, MessageFlags.Seen, true).ContinueWith(t => { if (t.IsFaulted) App.LogCrash("SetSeen", t.Exception!); });
                LoadFolderFromCache();
                UpdateBadges();
            }

            foreach (var att in mime.Attachments.OfType<MimePart>())
            {
                var captured = att;
                var chip = new Button
                {
                    Content = UI.IconLabel("\uE723", (att.FileName ?? "bijlage") + SizeText(att)),
                    Style = (Style)FindResource("ToolBtn"),
                    Margin = new Thickness(0, 0, 6, 4),
                    Background = (Brush)FindResource("Field")
                };
                chip.Click += (_, _) => OpenAttachment(captured);
                AttachmentChips.Children.Add(chip);
            }

            AddUnsubscribeChip(mime);
            await RenderMimeAsync(mime, seq, Db.Settings.RemoteImages == "Altijd");
            PrefetchNeighbors(acc, msg);
        }
        catch (Exception ex)
        {
            if (seq == _renderSeq && _msgTab == null) ShowReaderStatus(ReaderView, "Bericht kon niet worden geladen.");
            await HandleSyncExceptionAsync(ex);
        }
    }

    private static string SizeText(MimePart p)
    {
        try
        {
            long len = p.Content?.Stream?.Length ?? 0;
            if (len <= 0) return "";
            return len > 1024 * 1024 ? " (" + (len / 1048576.0).ToString("0.0") + " MB)" : " (" + Math.Max(1, len / 1024) + " KB)";
        }
        catch { return ""; }
    }

    private async Task RenderMimeAsync(MimeMessage mime, int seq, bool allowRemote)
    {
        if (!_webViewReady) return;
        var result = await GetHtmlFastAsync(mime, _selectedMsg?.MsgId() ?? "", allowRemote);
        if (seq != _renderSeq || _msgTab != null) return;

        BtnLoadRemote.Visibility = result.HasRemote && !allowRemote && Db.Settings.RemoteImages == "Vragen" ? Visibility.Visible : Visibility.Collapsed;

        if (result.Html.Length < 1_500_000)
        {
            ReaderView.CoreWebView2.NavigateToString(result.Html);
            ReaderView.ZoomFactor = Db.Settings.ReaderZoom;
            return;
        }
        var name = "msg_" + seq + "_" + Environment.TickCount64 + ".html";
        await File.WriteAllTextAsync(Path.Combine(_viewDir, name), result.Html, new UTF8Encoding(false));
        if (seq != _renderSeq || _msgTab != null) { File.Delete(Path.Combine(_viewDir, name)); return; }
        ReaderView.CoreWebView2.Navigate("https://mail.local/" + name);
        ReaderView.ZoomFactor = Db.Settings.ReaderZoom;

        _viewFiles.Enqueue(name);
        while (_viewFiles.Count > 6)
        {
            try { File.Delete(Path.Combine(_viewDir, _viewFiles.Dequeue())); } catch { }
        }
    }

    private static (string Html, bool HasRemote) BuildReaderHtml(MimeMessage mime, bool allowRemote)
    {
        var accent = App.AccentHex;
        bool dark = App.IsDark;
        string fg = dark ? "#F2F2F7" : "#1D1D1F";

        string imgSrc = allowRemote ? "img-src data: blob: http: https:;" : "img-src data: blob:;";
        string csp = "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; " + imgSrc + " style-src 'unsafe-inline';\">";

        string body;
        bool rich = false;
        string? html = mime.HtmlBody;
        if (!string.IsNullOrWhiteSpace(html))
        {
            foreach (var part in mime.BodyParts.OfType<MimePart>().Where(p => !string.IsNullOrEmpty(p.ContentId)))
            {
                try
                {
                    using var ms = new MemoryStream();
                    part.Content.DecodeTo(ms);
                    var uri = "data:" + part.ContentType.MimeType + ";base64," + Convert.ToBase64String(ms.ToArray());
                    html = html.Replace("cid:" + part.ContentId.Trim('<', '>'), uri, StringComparison.OrdinalIgnoreCase);
                }
                catch { }
            }
            body = html;
            rich = Regex.IsMatch(html, @"<(table|img|style|font)\b|bgcolor\s*=|background\s*=|[^-]color\s*:|background(-color)?\s*:", RegexOptions.IgnoreCase);
        }
        else
        {
            var enc = WebUtility.HtmlEncode(mime.TextBody ?? "").Replace("\r", "");
            enc = Regex.Replace(enc, @"(https?://[^\s<]+)", "<a href=\"$1\">$1</a>");
            var sb = new StringBuilder();
            bool inQuote = false;
            foreach (var line in enc.Split('\n'))
            {
                bool isQuote = line.TrimStart().StartsWith("&gt;");
                if (isQuote && !inQuote) { sb.Append("<blockquote>"); inQuote = true; }
                if (!isQuote && inQuote) { sb.Append("</blockquote>"); inQuote = false; }
                if (string.IsNullOrWhiteSpace(line)) sb.Append("<div class='sp'></div>");
                else sb.Append("<div>").Append(isQuote ? line.TrimStart().Substring(4).TrimStart() : line).Append("</div>");
            }
            if (inQuote) sb.Append("</blockquote>");
            body = sb.ToString();
        }

        bool hasRemote = Regex.IsMatch(body, @"(src|background)\s*=\s*[""']?https?://", RegexOptions.IgnoreCase) ||
                         Regex.IsMatch(body, @"url\(\s*[""']?https?://", RegexOptions.IgnoreCase);

        string mode = Db.Settings.HtmlMode;
        bool lightCard = mode == "Wit" || (mode == "Auto" && rich);

        const string common = "::-webkit-scrollbar{width:10px;height:10px}::-webkit-scrollbar-track{background:transparent}::-webkit-scrollbar-thumb{background:transparent;border-radius:8px;border:3px solid transparent;background-clip:content-box}html:hover::-webkit-scrollbar-thumb{background-color:rgba(128,128,128,.55)}::-webkit-scrollbar-thumb:hover{background-color:rgba(128,128,128,.85)}html,body{margin:0;background:transparent!important;font-family:'Segoe UI Variable Text','Segoe UI',sans-serif;-webkit-font-smoothing:antialiased}img{max-width:100%;height:auto}";
        string css = lightCard
            ? common + "body{padding:6px 8px 20px}.paper{background:#fff;color:#1d1d1f;border-radius:8px;padding:clamp(12px,3vw,24px);overflow:auto;max-width:920px;margin:0 auto;border:1px solid rgba(0,0,0,.08)}.paper a{color:#0a66d6}"
            : common + "body{color:" + fg + ";font-size:15px;line-height:1.65;padding:clamp(12px,4vw,32px)}.wrap{max-width:860px;margin:0 auto;overflow-wrap:anywhere}a{color:" + accent + ";text-decoration:none}a:hover{text-decoration:underline}blockquote{margin:8px 0;padding:3px 0 3px 14px;border-left:3px solid " + accent + ";opacity:.78;border-radius:2px}.sp{height:.8em}";

        var full = "<!doctype html><html><head><meta charset='utf-8'><meta name='color-scheme' content='" + (dark ? "dark" : "light") + "'>" + csp + "<style>" + css + "</style></head><body>" +
                   (lightCard ? "<div class='paper'>" + body + "</div>" : "<div class='wrap'>" + body + "</div>") + "</body></html>";
        return (full, hasRemote);
    }

    private void PrefetchNeighbors(AccountInfo acc, CachedMessage current)
    {
        int idx = _messages.IndexOf(current);
        if (idx < 0) return;
        foreach (var off in new[] { 1, 2, -1, 3, -2 }.Take(Math.Clamp(Db.Settings.PrefetchCount, 0, 5)))
        {
            int n = idx + off;
            if (n < 0 || n >= _messages.Count) continue;
            var t = _messages[n];
            if (t.AccountId != acc.Id) continue;
            _ = Task.Run(async () => { try { await WarmMessageAsync(acc, t); } catch { } });
        }
    }

    private void OpenAttachment(MimePart att)
    {
        try
        {
            var dir = Path.Combine(Path.GetTempPath(), "SleekMail", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, MakeSafeName(att.FileName ?? "bijlage.bin"));
            if (MailInput.IsRiskyAttachment(path) && MessageBox.Show("Dit bestand kan programma's of scripts uitvoeren. Alleen openen als je de afzender en het bestand vertrouwt. Toch openen?", "Bijlage openen", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            using (var fs = File.Create(path)) att.Content.DecodeTo(fs);
            MarkDownloadedFile(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Bijlage openen"); }
    }

    private static string MakeSafeName(string n)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '_');
        n = n.Trim().TrimEnd('.');
        if (string.IsNullOrEmpty(n) || n == "." || n == "..") return "bijlage.bin";
        var stem = Path.GetFileNameWithoutExtension(n).ToUpperInvariant();
        if (System.Text.RegularExpressions.Regex.IsMatch(stem, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$")) n = "_" + n;
        return n;
    }

    private static void MarkDownloadedFile(string path)
    {
        try { File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n"); }
        catch (Exception ex) { App.LogCrash("AttachmentZone", ex); }
    }

    // ---------------- Sync / push ----------------

    private async Task BackgroundRefreshAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            if (_mail.IsAnyDisconnected())
            {
                var revived = await _mail.ReconnectDeadAsync();
                if (revived.Count > 0 && _currentFolder != null) LoadFolderFromCache();
            }

            foreach (var acc in Db.Accounts.ToList()) await RefreshInboxAsync(acc.Id);

            var cur = _currentFolder;
            if (cur != null && !cur.IsSmart && !cur.FolderName.Equals("INBOX", StringComparison.OrdinalIgnoreCase))
            {
                var acc = Db.Accounts.FirstOrDefault(a => a.Id == cur.AccountId);
                if (acc != null && await _mail.SyncFolderAsync(acc, cur.FolderName, CancellationToken.None)) LoadFolderFromCache();
            }

            if ((DateTime.UtcNow - _lastStatusRun).TotalSeconds >= 90)
            {
                _lastStatusRun = DateTime.UtcNow;
                await RefreshFolderStatusAsync();
            }
            UpdateBadges();
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
        finally { _refreshing = false; }
    }

    private async Task RefreshFolderStatusAsync()
    {
        int budget = 30;
        foreach (var acc in Db.Accounts.ToList())
        {
            if (!_folderCache.TryGetValue(acc.Id, out var tree)) continue;
            foreach (var f in Flatten(tree).Where(f => !f.NoSelect && !f.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase)))
            {
                if (budget-- <= 0) return;
                if (_currentFolder != null && _currentFolder.AccountId == acc.Id && _currentFolder.FolderName == f.FullName) continue;
                try { _statusUnread[acc.Id + "|" + f.FullName] = await _mail.GetUnseenCountAsync(acc, f.FullName); }
                catch (Exception ex) when (MailService.IsIgnorable(ex)) { }
                catch (Exception ex) { App.LogCrash("Status", ex); return; }
            }
        }
    }

    private static IEnumerable<FolderInfo> Flatten(IEnumerable<FolderInfo> list)
    {
        foreach (var f in list)
        {
            yield return f;
            foreach (var c in Flatten(f.Children)) yield return c;
        }
    }

    private async Task RefreshInboxAsync(string accountId)
    {
        var acc = Db.Accounts.FirstOrDefault(a => a.Id == accountId);
        if (acc == null) return;
        try
        {
            bool changed = await _mail.SyncFolderAsync(acc, "INBOX", CancellationToken.None);

            bool first = _primedAccounts.Add(acc.Id);
            var unread = Cache.GetMessages(acc.Id, "INBOX", 40).Where(m => m.Unread).ToList();
            var fresh = new List<CachedMessage>();
            foreach (var m in unread)
                if (_primedMessages.Add(m.MsgId()) && !first) fresh.Add(m);

            if (fresh.Count > 0)
            {
                if (fresh.Count <= 3)
                    foreach (var m in fresh) Notifier.Show(m.Sender, m.Subject, _trayIcon);
                else
                    Notifier.Show("SleekMail", fresh.Count + " nieuwe berichten in " + acc.Email, _trayIcon);

                foreach (var m in fresh)
                {
                    try { await ApplyRulesAsync(acc, m); }
                    catch (Exception ex) { App.LogCrash("Rules", ex); }
                }
                if (IsVisible && WindowState != WindowState.Minimized)
                    foreach (var fm in fresh.Take(Math.Clamp(Db.Settings.PrefetchCount, 0, 100))) { var fcopy = fm; _ = Task.Run(async () => { try { await WarmMessageAsync(acc, fcopy); } catch { } }); }
                changed = true;
            }

            if (changed)
            {
                var cur = _currentFolder;
                if (cur != null && (cur.IsSmart || (cur.AccountId == acc.Id && cur.FolderName.Equals("INBOX", StringComparison.OrdinalIgnoreCase))))
                    LoadFolderFromCache();
                UpdateBadges();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private async Task HandleSyncExceptionAsync(Exception ex)
    {
        if (MailService.IsIgnorable(ex)) return;
        App.LogCrash("Sync", ex);
        if (MailService.IsConnectionLost(ex) && _mail.IsAnyDisconnected())
        {
            try
            {
                var revived = await _mail.ReconnectDeadAsync();
                if (revived.Count > 0) LoadFolderFromCache();
            }
            catch (Exception ex2) { App.LogCrash("Reconnect", ex2); }
        }
    }

    // ---------------- Rules / auto-reply ----------------

    private async Task ApplyRulesAsync(AccountInfo acc, CachedMessage m)
    {
        bool gone = false;
        MimeMessage? mime = null;

        foreach (var rule in Db.Rules.Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.ContainsText) && (string.IsNullOrEmpty(r.AccountId) || r.AccountId == acc.Id)).ToList())
        {
            if (gone) break;
            string haystack;
            if (rule.Field == "Body")
            {
                mime ??= await _mail.GetMessageAsync(acc, m.Folder, m.Uid);
                haystack = mime?.TextBody ?? m.Preview;
            }
            else if (rule.Field == "Subject") haystack = m.Subject;
            else haystack = m.Sender + " " + m.SenderEmail;
            if (!haystack.Contains(rule.ContainsText, StringComparison.OrdinalIgnoreCase)) continue;

            switch (rule.Action)
            {
                case "Delete":
                    await _mail.MoveOrDeleteAsync(acc, m.Folder, m.Uid, null, false, true);
                    gone = true;
                    break;
                case "Move" when !string.IsNullOrWhiteSpace(rule.TargetFolder):
                    await _mail.MoveOrDeleteAsync(acc, m.Folder, m.Uid, rule.TargetFolder);
                    gone = true;
                    break;
                case "MarkRead":
                    await _mail.SetFlagAsync(acc, m.Folder, m.Uid, MessageFlags.Seen, true);
                    Cache.UpdateFlags(acc.Id, m.Folder, m.Uid, false, m.Flagged);
                    break;
                case "Flag":
                    await _mail.SetFlagAsync(acc, m.Folder, m.Uid, MessageFlags.Flagged, true);
                    Cache.UpdateFlags(acc.Id, m.Folder, m.Uid, m.Unread, true);
                    break;
                case "AutoReply":
                    mime ??= await _mail.GetMessageAsync(acc, m.Folder, m.Uid);
                    if (mime != null) await SendAutoReplyAsync(acc, mime, "Re: " + m.Subject, rule.AutoReplyText);
                    break;
            }
        }

        if (!gone && acc.AutoReplyEnabled && !string.IsNullOrWhiteSpace(acc.AutoReplyBody))
        {
            mime ??= await _mail.GetMessageAsync(acc, m.Folder, m.Uid);
            if (mime != null) await SendAutoReplyAsync(acc, mime, acc.AutoReplySubject, acc.AutoReplyBody);
        }
    }

    private static bool ShouldAutoReply(MimeMessage mime)
    {
        var fromAddr = mime.From.Mailboxes.FirstOrDefault()?.Address?.ToLowerInvariant() ?? "";
        if (string.IsNullOrEmpty(fromAddr)) return false;
        if (fromAddr.Contains("noreply") || fromAddr.Contains("no-reply") || fromAddr.Contains("donotreply") || fromAddr.Contains("mailer-daemon") || fromAddr.Contains("postmaster")) return false;
        if (mime.Headers.Contains("List-Id") || mime.Headers.Contains("Auto-Submitted") || mime.Headers.Contains("Precedence")) return false;
        return true;
    }

    private async Task SendAutoReplyAsync(AccountInfo acc, MimeMessage orig, string subject, string text)
    {
        if (string.IsNullOrWhiteSpace(text) || !ShouldAutoReply(orig)) return;
        var to = orig.ReplyTo.Mailboxes.FirstOrDefault() ?? orig.From.Mailboxes.FirstOrDefault();
        if (to == null || to.Address.Equals(acc.Email, StringComparison.OrdinalIgnoreCase)) return;

        var reply = new MimeMessage();
        reply.From.Add(new MailboxAddress(acc.DisplayName, acc.Email));
        reply.To.Add(to);
        reply.Subject = subject;
        if (!string.IsNullOrEmpty(orig.MessageId)) reply.InReplyTo = orig.MessageId;
        reply.Headers.Add("Auto-Submitted", "auto-replied");
        reply.Headers.Add("Precedence", "bulk");
        reply.Body = new TextPart("plain") { Text = text };
        await _mail.SendAsync(acc, reply);
    }

    // ---------------- Scheduled send ----------------

    private async Task ProcessScheduledMailsAsync()
    {
        if (_processingScheduled) return;
        _processingScheduled = true;
        try
        {
            foreach (var item in Db.Scheduled.Where(s => s.Status == "Pending" && s.SendAtUtc <= DateTime.UtcNow).ToList())
            {
                if (!Db.Scheduled.Contains(item) || item.Status != "Pending") continue;
                try
                {
                    var acc = Db.Accounts.FirstOrDefault(a => a.Id == item.AccountId)
                        ?? throw new InvalidOperationException("Het verzendaccount is verwijderd.");
                    var message = item.HasSnapshot ? ScheduledStore.Load(item) : ComposeWindow.BuildScheduledMime(acc, item);
                    // Persist the in-flight marker before SMTP. After a crash it will
                    // require manual confirmation instead of silently resending.
                    item.Status = "Sending";
                    Db.SaveOrThrow();
                    await _mail.SendAsync(acc, message);
                    Db.Scheduled.Remove(item);
                    try { Db.SaveOrThrow(); }
                    catch { Db.Scheduled.Add(item); throw; }
                    ScheduledStore.Delete(item);
                    ShowToast("Gepland bericht verzonden");
                }
                catch (Exception ex)
                {
                    App.LogCrash("ScheduledSend", ex);
                    item.Status = "Failed";
                    item.LastError = ex.Message;
                    Db.Save();
                    ShowToast("Gepland bericht vereist aandacht. Open Geplande berichten.");
                }
            }
        }
        finally { _processingScheduled = false; }
    }

    // ---------------- Toolbar actions ----------------

    private void BtnNew_Click(object sender, RoutedEventArgs e) => OpenCompose("new");
    private void BtnReply_Click(object sender, RoutedEventArgs e) => OpenCompose("reply");
    private void BtnReplyAll_Click(object sender, RoutedEventArgs e) => OpenCompose("replyall");
    private void BtnForward_Click(object sender, RoutedEventArgs e) => OpenCompose("forward");

    public void OpenCompose(string mode, string? presetTo = null)
    {
        try
        {
            if (Db.Accounts.Count == 0) { OpenAddAccount(); return; }
            if (mode != "new" && (_selectedMsg == null || _selectedMime == null)) return;
            var win = new ComposeWindow(_mail, mode, _selectedMsg, _selectedMime, presetTo);
            UI.SetSafeOwner(win, this);
            win.Show();
        }
        catch (Exception ex)
        {
            App.LogCrash("Compose", ex);
            MessageBox.Show(ex.Message, "Opstellen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenAddAccount()
    {
        try
        {
            var win = new AddAccountWindow(_mail);
            UI.SetSafeOwner(win, this);
            if (win.ShowDialog() == true) _ = LoadAccountsAndTreeAsync(true);
        }
        catch (Exception ex) { App.LogCrash("AddAccount", ex); MessageBox.Show(ex.Message); }
    }

    private AccountInfo? SelAccount() => _selectedMsg == null ? null : Db.Accounts.FirstOrDefault(a => a.Id == _selectedMsg.AccountId);

    private async void BtnArchive_Click(object sender, RoutedEventArgs e)
    {
        var acc = SelAccount();
        if (acc == null || _selectedMsg == null) return;
        try
        {
            bool ok = await _mail.MoveOrDeleteAsync(acc, _selectedMsg.Folder, _selectedMsg.Uid, null, true, false);
            if (!ok) MessageBox.Show("Geen archiefmap gevonden voor dit account.", "Archiveren");
            LoadFolderFromCache();
            UpdateBadges();
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private async void BtnDelete_Click(object sender, RoutedEventArgs e)
    {
        var acc = SelAccount();
        if (acc == null || _selectedMsg == null) return;
        if (Db.Settings.ConfirmDelete && MessageBox.Show("Bericht verwijderen?", "SleekMail", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try
        {
            await _mail.MoveOrDeleteAsync(acc, _selectedMsg.Folder, _selectedMsg.Uid, null, false, true);
            LoadFolderFromCache();
            UpdateBadges();
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private void BtnMove_Click(object sender, RoutedEventArgs e)
    {
        var acc = SelAccount();
        var msg = _selectedMsg;
        if (acc == null || msg == null) return;
        var cm = new ContextMenu();
        if (_folderCache.TryGetValue(acc.Id, out var tree))
        {
            foreach (var f in Flatten(tree).Where(f => !f.NoSelect))
            {
                var target = f.FullName;
                var mi = new MenuItem { Header = FolderDisplayName(f.FullName, f.FullName) };
                mi.Click += async (_, _) =>
                {
                    try
                    {
                        await _mail.MoveOrDeleteAsync(acc, msg.Folder, msg.Uid, target);
                        LoadFolderFromCache();
                        UpdateBadges();
                    }
                    catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
                };
                cm.Items.Add(mi);
            }
        }
        if (cm.Items.Count == 0) return;
        cm.PlacementTarget = BtnMove;
        cm.IsOpen = true;
    }

    private async void BtnRead_Click(object sender, RoutedEventArgs e)
    {
        var acc = SelAccount();
        var msg = _selectedMsg;
        if (acc == null || msg == null) return;
        bool nowUnread = !msg.Unread;
        try
        {
            Cache.UpdateFlags(acc.Id, msg.Folder, msg.Uid, nowUnread, msg.Flagged);
            LoadFolderFromCache();
            UpdateBadges();
            await _mail.SetFlagAsync(acc, msg.Folder, msg.Uid, MessageFlags.Seen, !nowUnread);
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private async void BtnFlag_Click(object sender, RoutedEventArgs e)
    {
        var acc = SelAccount();
        var msg = _selectedMsg;
        if (acc == null || msg == null) return;
        bool nowFlag = !msg.Flagged;
        try
        {
            Cache.UpdateFlags(acc.Id, msg.Folder, msg.Uid, msg.Unread, nowFlag);
            LoadFolderFromCache();
            UpdateBadges();
            await _mail.SetFlagAsync(acc, msg.Folder, msg.Uid, MessageFlags.Flagged, nowFlag);
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private void BtnAttach_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedMime == null) return;
        var atts = _selectedMime.Attachments.OfType<MimePart>().ToList();
        if (atts.Count == 0) { MessageBox.Show("Dit bericht heeft geen bijlagen.", "Bijlagen"); return; }
        try
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Map voor bijlagen kiezen" };
            if (dlg.ShowDialog() != true) return;
            foreach (var att in atts)
            {
                var path = Path.Combine(dlg.FolderName, MakeSafeName(att.FileName ?? "bijlage.bin"));
                using var fs = File.Create(path);
                att.Content.DecodeTo(fs);
            }
            MessageBox.Show(atts.Count + " bijlage(n) opgeslagen.", "Bijlagen");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Bijlagen"); }
    }

    private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
    {
        foreach (var acc in Db.Accounts) _mail.InvalidateSyncState(acc, "INBOX");
        if (_currentFolder != null && !_currentFolder.IsSmart)
        {
            var acc = Db.Accounts.FirstOrDefault(a => a.Id == _currentFolder.AccountId);
            if (acc != null) _mail.InvalidateSyncState(acc, _currentFolder.FolderName);
        }
        await BackgroundRefreshAsync();
        if (_currentFolder != null) LoadFolderFromCache();
    }

    private void BtnSettings_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var before = string.Join(",", Db.Accounts.Select(a => a.Id));
            var win = new SettingsWindow(_mail, this);
            UI.SetSafeOwner(win, this);
            win.ShowDialog();
            ApplyAppearance();
            var after = string.Join(",", Db.Accounts.Select(a => a.Id));
            if (before != after)
            {
                foreach (var id in _idleStarted.ToList()) if (!Db.Accounts.Any(a => a.Id == id)) _idleStarted.Remove(id);
                _ = LoadAccountsAndTreeAsync(true);
            }
            else if (Db.Settings.EnablePush)
            {
                foreach (var acc in Db.Accounts) _mail.StartIdle(acc);
            }
        }
        catch (Exception ex)
        {
            App.LogCrash("Settings", ex);
            MessageBox.Show(ex.Message, "Instellingen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BtnLoadRemote_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedMime == null) return;
        BtnLoadRemote.Visibility = Visibility.Collapsed;
        await RenderMimeAsync(_selectedMime, ++_renderSeq, true);
    }

    private void BtnAvatar_Click(object sender, RoutedEventArgs e) => OpenContactCard();
    private void TxtFromDate_Click(object sender, MouseButtonEventArgs e) => OpenContactCard();

    private void OpenContactCard()
    {
        if (_selectedMsg == null) return;
        try
        {
            var win = new ContactWindow(_selectedMsg, _selectedMime,
                addr => OpenCompose("new", addr),
                addr => { SearchBox.Text = addr; },
                () => { _ = MaintainAfterBlock(); });
            UI.SetSafeOwner(win, this);
            win.ShowDialog();
        }
        catch (Exception ex)
        {
            App.LogCrash("ContactCard", ex);
            MessageBox.Show(ex.Message, "Contactkaart");
        }
    }

    private async Task MaintainAfterBlock()
    {
        var acc = SelAccount();
        var msg = _selectedMsg;
        if (acc == null || msg == null) return;
        try
        {
            await _mail.MoveOrDeleteAsync(acc, msg.Folder, msg.Uid, null, false, true);
            LoadFolderFromCache();
            UpdateBadges();
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    // ---------------- Extras: empty state, row actions, palette ----------------

    private void ShowEmpty(bool force = false)
    {
        if (_msgTab != null || (_showingEmpty && !force)) return;
        _showingEmpty = true;
        _selectedMsg = null;
        _selectedMime = null;
        _renderSeq++;
        UpdateReaderActions();
        HeaderCard.Visibility = Visibility.Collapsed;
        BtnLoadRemote.Visibility = Visibility.Collapsed;
        AttachmentChips.Children.Clear();
        if (!_webViewReady) return;
        try
        {
            var accent = App.AccentHex;
            var emptyFg = App.IsDark ? "#F2F2F7" : "#1D1D1F";
            var emptyMuted = App.IsDark ? "#A1A1AA" : "#6E6E73";
            var kbdBg = App.IsDark ? "rgba(255,255,255,.12)" : "rgba(0,0,0,.08)";
            var html = "<!doctype html><html><head><meta charset='utf-8'><style>html,body{height:100%;margin:0;background:transparent;font-family:'Segoe UI Variable Text','Segoe UI',sans-serif;color:" + emptyFg + "}" +
                       "body{display:flex;align-items:center;justify-content:center;flex-direction:column;text-align:center;opacity:0;animation:in .5s .05s ease-out forwards}" +
                       "@keyframes in{from{opacity:0;transform:translateY(10px)}to{opacity:1;transform:none}}" +
                       "svg{width:84px;height:84px;opacity:.55}h2{font-weight:600;font-size:18px;margin:18px 0 6px 0}p{margin:0;color:" + emptyMuted + ";font-size:13px;line-height:1.7}" +
                       "kbd{background:" + kbdBg + ";border-radius:6px;padding:1px 7px;font-family:inherit;font-size:12px}::-webkit-scrollbar{width:0}</style></head><body>" +
                       "<svg viewBox='0 0 64 64' fill='none' stroke='" + accent + "' stroke-width='2.4' stroke-linecap='round' stroke-linejoin='round'><rect x='8' y='14' width='48' height='36' rx='9'/><path d='M10 20l22 16 22-16'/></svg>" +
                       "<h2>" + EmptyTitle() + "</h2><p>" + Loc.T("Kies een bericht in de lijst om het te lezen.") + "<br><kbd>Ctrl</kbd> + <kbd>N</kbd> " + Loc.T("nieuw bericht") + " &nbsp;&middot;&nbsp; <kbd>Ctrl</kbd> + <kbd>K</kbd> " + Loc.T("commandopalet") + "</p></body></html>";
            File.WriteAllText(Path.Combine(_viewDir, "empty.html"), html, new UTF8Encoding(false));
            ReaderView.CoreWebView2.Navigate("https://mail.local/empty.html?" + Environment.TickCount64);
        }
        catch (Exception ex) { App.LogCrash("ShowEmpty", ex); }
    }

    private void QuickFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (QuickFilter.SelectedItem is ListBoxItem it && it.Tag is string tag)
        {
            _quickFilter = tag;
            if (IsLoaded) ApplySearchAndDiff();
        }
    }

    private static CachedMessage? RowMessage(object sender) => (sender as FrameworkElement)?.DataContext as CachedMessage;

    private async void RowArchive_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var m = RowMessage(sender);
        if (m != null) await ArchiveAsync(m);
    }

    private async void RowDelete_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var m = RowMessage(sender);
        if (m != null) await DeleteAsync(m);
    }

    private async void RowFlag_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        var m = RowMessage(sender);
        if (m != null) await ToggleFlagAsync(m);
    }

    private async Task ArchiveAsync(CachedMessage m)
    {
        var acc = Db.Accounts.FirstOrDefault(a => a.Id == m.AccountId);
        if (acc == null) return;
        try
        {
            bool ok = await _mail.MoveOrDeleteAsync(acc, m.Folder, m.Uid, null, true, false);
            if (!ok) MessageBox.Show("Geen archiefmap gevonden voor dit account.", "Archiveren");
            LoadFolderFromCache();
            UpdateBadges();
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private async Task DeleteAsync(CachedMessage m)
    {
        var acc = Db.Accounts.FirstOrDefault(a => a.Id == m.AccountId);
        if (acc == null) return;
        if (Db.Settings.ConfirmDelete && MessageBox.Show("Bericht verwijderen?", "SleekMail", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        try
        {
            await _mail.MoveOrDeleteAsync(acc, m.Folder, m.Uid, null, false, true);
            LoadFolderFromCache();
            UpdateBadges();
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private async Task ToggleFlagAsync(CachedMessage m)
    {
        var acc = Db.Accounts.FirstOrDefault(a => a.Id == m.AccountId);
        if (acc == null) return;
        bool now = !m.Flagged;
        try
        {
            Cache.UpdateFlags(acc.Id, m.Folder, m.Uid, m.Unread, now);
            LoadFolderFromCache();
            await _mail.SetFlagAsync(acc, m.Folder, m.Uid, MessageFlags.Flagged, now);
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private void AddUnsubscribeChip(MimeMessage mime)
    {
        try
        {
            var header = mime.Headers["List-Unsubscribe"];
            if (string.IsNullOrWhiteSpace(header)) return;
            var m = Regex.Match(header, @"<(https?://[^>]+)>");
            string? target = m.Success ? m.Groups[1].Value : null;
            if (target == null)
            {
                var mm = Regex.Match(header, @"<(mailto:[^>]+)>");
                if (mm.Success) target = mm.Groups[1].Value;
            }
            if (target == null) return;
            var chip = new Button
            {
                Content = UI.IconLabel("\uE711", "Uitschrijven"),
                Style = (Style)FindResource("ToolBtn"),
                Background = (Brush)FindResource("Field"),
                Margin = new Thickness(0, 0, 6, 4),
                ToolTip = "Afmelden voor deze nieuwsbrief"
            };
            chip.Click += (_, _) =>
            {
                if (MessageBox.Show("Uitschrijven via de link van de afzender?", "Uitschrijven", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    OpenExternal(target);
            };
            AttachmentChips.Children.Add(chip);
        }
        catch { }
    }

    private void BtnMore_Click(object sender, RoutedEventArgs e)
    {
        var cm = new ContextMenu { PlacementTarget = BtnMore, Placement = PlacementMode.Bottom };
        cm.Items.Add(Mi("Commandopalet   Ctrl+K", () => { OpenPalette(); return Task.CompletedTask; }));
        cm.Items.Add(Mi("Geplande berichten", () => { ShowScheduled(); return Task.CompletedTask; }));
        cm.Items.Add(Mi("Opslaan als .eml", () => { SaveEml(); return Task.CompletedTask; }));
        cm.Items.Add(Mi("Afdrukken", () => { PrintMessage(); return Task.CompletedTask; }));
        cm.Items.Add(Mi("Alles in deze map als gelezen markeren", async () =>
        {
            if (_currentFolder == null || _currentFolder.IsSmart) return;
            var acc = Db.Accounts.FirstOrDefault(a => a.Id == _currentFolder.AccountId);
            if (acc == null) return;
            await _mail.MarkAllReadAsync(acc, _currentFolder.FolderName);
            LoadFolderFromCache();
            UpdateBadges();
        }));
        cm.IsOpen = true;
    }

    private void SaveEml()
    {
        if (_selectedMime == null || _selectedMsg == null) return;
        try
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "E-mailbericht (*.eml)|*.eml", FileName = MakeSafeName(string.IsNullOrWhiteSpace(_selectedMsg.Subject) ? "bericht" : _selectedMsg.Subject) + ".eml" };
            if (dlg.ShowDialog() != true) return;
            using var fs = File.Create(dlg.FileName);
            _selectedMime.WriteTo(fs);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Opslaan"); }
    }

    private void PrintMessage()
    {
        try { if (_webViewReady && _selectedMime != null) ReaderView.CoreWebView2.ShowPrintUI(CoreWebView2PrintDialogKind.Browser); }
        catch (Exception ex) { App.LogCrash("Print", ex); }
    }

    private void OpenPalette()
    {
        try
        {
            var actions = new List<PaletteAction>
            {
                new("Nieuw bericht", "\uE710", () => OpenCompose("new")),
                new("Vernieuwen", "\uE72C", () => BtnRefresh_Click(this, new RoutedEventArgs())),
                new("Instellingen openen", "\uE713", () => BtnSettings_Click(this, new RoutedEventArgs())),
                new("Account toevoegen", "\uE77B", OpenAddAccount),
                new("Widget tonen/verbergen", "\uE8A1", () => ToggleWidget(_widget == null || !_widget.IsVisible)),
                new("Zoeken in berichten", "\uE721", () => { SearchBox.Focus(); SearchBox.SelectAll(); }),
                new("Opslaan als .eml", "\uE74E", SaveEml),
                new("Afdrukken", "\uE749", PrintMessage),
                new("Filter: ongelezen", "\uE8C3", () => SelectQuickFilter("Ongelezen")),
                new("Filter: met vlag", "\uE7C1", () => SelectQuickFilter("Vlag")),
                new("Filter: alle berichten", "\uE715", () => SelectQuickFilter("Alle")),
                new("Glas: uit", "\uE790", () => SetGlass("Uit")),
                new("Glas: getint (Liquid Glass)", "\uE790", () => SetGlass("Getint")),
                new("Glas: helder (Liquid Glass)", "\uE790", () => SetGlass("Helder")),
                new("Thema: donker", "\uE708", () => App.SetTheme("Donker")),
                new("Thema: licht", "\uE706", () => App.SetTheme("Licht")),
                new("Thema: automatisch (systeem)", "\uE770", () => App.SetTheme("Systeem")),
                new("Zijbalk tonen/verbergen", "\uE700", ToggleSidebar),
                new("Sneltoetsen tonen", "\uE765", ShowShortcuts),
                new("Alles als gelezen markeren", "\uE73E", MarkAllReadCurrent),
                new("Inzoomen", "\uE8A3", () => AdjustZoom(0.1)),
                new("Uitzoomen", "\uE71F", () => AdjustZoom(-0.1)),
                new("Nieuw tabblad", "\uE710", NewTab),
                new("Bericht in nieuw tabblad openen", "\uE8A7", OpenSelectedInTab),
                new("Afsluiten", "\uE711", ExitApp)
            };
            foreach (var (an, ah) in AccentPresets)
            {
                var hex = ah;
                actions.Add(new PaletteAction("Accentkleur: " + an, "\uE790", () => SetAccent(hex)));
            }
            foreach (var acc in Db.Accounts.ToList())
            {
                if (!_folderCache.TryGetValue(acc.Id, out var tree)) continue;
                foreach (var f in Flatten(tree).Where(f => !f.NoSelect))
                {
                    var captured = f;
                    var key = acc.Id + "|" + captured.FullName;
                    actions.Add(new PaletteAction("Ga naar " + FolderDisplayName(captured.FullName, captured.Name) + "  (" + acc.Email + ")", FolderGlyph(captured.FullName), () =>
                    {
                        if (_accountTabFilter != null) { _accountTabFilter = null; BuildTree(); }
                        var node = FindNode(FolderTree.Items, key);
                        if (node != null) node.IsSelected = true;
                    }));
                }
            }
            var win = new CommandPalette(actions);
            UI.SetSafeOwner(win, this);
            win.Show();
        }
        catch (Exception ex) { App.LogCrash("Palette", ex); }
    }

    private void SelectQuickFilter(string tag)
    {
        foreach (var o in QuickFilter.Items)
            if (o is ListBoxItem it && (string?)it.Tag == tag) { QuickFilter.SelectedItem = it; break; }
    }

    // ---------------- Splitters / keys ----------------

    private void SideSplitter_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeColumn(true, e.HorizontalChange);

    private void ListSplitter_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeColumn(false, e.HorizontalChange);

    private void Splitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        Db.Settings.SidebarWidth = _sideSaved;
        Db.Settings.ListWidth = _listSaved;
        Db.Save();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (HandleTabKeys(e)) return;
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        bool typing = Keyboard.FocusedElement is TextBox;
        var k = e.Key;

        if (ctrl && k == Key.N) { OpenCompose("new"); e.Handled = true; }
        else if (ctrl && shift && k == Key.R) { OpenCompose("replyall"); e.Handled = true; }
        else if (ctrl && !shift && k == Key.R) { OpenCompose("reply"); e.Handled = true; }
        else if (ctrl && shift && k == Key.F) { OpenCompose("forward"); e.Handled = true; }
        else if (ctrl && !shift && k == Key.F) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
        else if (ctrl && k == Key.E) { BtnArchive_Click(sender, e); e.Handled = true; }
        else if (ctrl && shift && k == Key.U) { BtnRead_Click(sender, e); e.Handled = true; }
        else if (ctrl && shift && k == Key.L) { BtnFlag_Click(sender, e); e.Handled = true; }
        else if (ctrl && k == Key.K) { OpenPalette(); e.Handled = true; }
        else if (ctrl && k == Key.OemComma) { BtnSettings_Click(sender, e); e.Handled = true; }
        else if (k == Key.Delete && !typing) { BtnDelete_Click(sender, e); e.Handled = true; }
        else if (k == Key.F5) { BtnRefresh_Click(sender, e); e.Handled = true; }
        else if (k == Key.Escape && SearchBox.Text.Length > 0) { SearchBox.Text = ""; e.Handled = true; }
    }
}

