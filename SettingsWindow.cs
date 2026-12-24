using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace SleekMail;

public class SettingsWindow : Window
{
    private readonly MailService _mail;
    private readonly MainWindow _main;
    private sealed class SPage
    {
        public string Title = "", Glyph = "", Group = "";
        public ScrollViewer Host = null!;
        public Func<UIElement>? Build;
        public bool Built;
        public Button Nav = null!;
    }

    private readonly List<SPage> _pages = new();
    private readonly ScrollViewer _pageAccounts = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
    private readonly ScrollViewer _pageRules = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
    private readonly List<Button> _navButtons = new();
    private readonly TextBlock _cacheLabel = new() { Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center };

    // accounts page
    private readonly ListBox _accList = new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0), MinHeight = 90, MaxHeight = 150 };
    private readonly TextBox _aName = new(), _aLogin = new(), _aImapHost = new(), _aImapPort = new(), _aSmtpHost = new(), _aSmtpPort = new();
    private readonly TextBox _aSignature = new() { AcceptsReturn = true, MinHeight = 60, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _aReplySubject = new();
    private readonly TextBox _aReplyBody = new() { AcceptsReturn = true, MinHeight = 60, TextWrapping = TextWrapping.Wrap };
    private readonly PasswordBox _aPassword = new();
    private readonly CheckBox _aImapSsl = new() { Content = "IMAP: SSL/TLS (anders STARTTLS)" };
    private readonly CheckBox _aSmtpSsl = new() { Content = "SMTP: SSL/TLS (anders STARTTLS)" };
    private readonly CheckBox _aReplyOn = new() { Content = "Automatisch antwoord inschakelen" };
    private readonly TextBlock _aInfo = new() { Opacity = 0.7, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
    private readonly StackPanel _aEditor = new() { Visibility = Visibility.Collapsed };

    // rules page
    private readonly ListBox _ruleList = new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0), MinHeight = 90, MaxHeight = 150 };
    private readonly TextBox _rName = new(), _rContains = new(), _rTarget = new(), _rReply = new() { AcceptsReturn = true, MinHeight = 50, TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox _rAccount = new(), _rField = new(), _rAction = new();
    private readonly CheckBox _rEnabled = new() { Content = "Regel actief" };
    private readonly StackPanel _rEditor = new() { Visibility = Visibility.Collapsed };

    public SettingsWindow(MailService mail, MainWindow main)
    {
        _mail = mail;
        _main = main;
        Title = "Instellingen - SleekMail";
        Width = 760;
        Height = 620;
        MinWidth = 640;
        MinHeight = 480;
        Foreground = (Brush)Application.Current.Resources["Fg"];
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Loaded += (_, _) => { UI.ApplyMica(this, Db.Settings.UseMica); UI.FadeIn((UIElement)Content, 200); };
        Closing += (_, _) =>
        {
            try { CommitAccountEditor(false); CommitRuleEditor(false); } catch { }
            Db.Save();
            UI.SetStartWithWindows(Db.Settings.StartWithWindows);
        };

        _pageAccounts.Content = BuildAccountsPage();
        _pageRules.Content = BuildRulesPage();

        AddPage("Uiterlijk", "\uE790", "Algemeen", BuildAppearancePage);
        AddPage("Taal en regio", "\uE774", "Algemeen", BuildLanguagePage);
        AddPage("Meldingen en achtergrond", "\uEA8F", "Algemeen", BuildNotificationsPage);
        AddPage("Lezen en lijst", "\uE8A5", "E-mail", BuildReadingPage);
        AddPage("Accounts", "\uE77B", "E-mail", null, _pageAccounts);
        AddPage("Regels", "\uE71C", "E-mail", null, _pageRules);
        AddPage("Synchronisatie en cache", "\uE895", "E-mail", BuildSyncPage);
        AddPage("Foto's en Drive", "\uEB9F", "Media", BuildPhotosPage);
        AddPage("Experimenteel", "\uE9D9", "Geavanceerd", BuildExperimentalPage);
        AddPage("Verbindingen (OAuth)", "\uE8D7", "Geavanceerd", BuildOAuthPage);
        AddPage("Onderhoud en info", "\uE946", "Geavanceerd", BuildMaintenancePage);

        var grid = new Grid { Background = (Brush)Application.Current.Resources["Bg"] };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var navScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = (Brush)Application.Current.Resources["Side"] };
        var nav = new StackPanel();
        nav.Children.Add(new TextBlock { Text = "Instellingen", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(16, 16, 10, 8) });
        string lastGroup = "";
        for (int i = 0; i < _pages.Count; i++)
        {
            var p = _pages[i];
            if (p.Group != lastGroup)
            {
                lastGroup = p.Group;
                nav.Children.Add(new TextBlock { Text = p.Group.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Opacity = 0.5, Margin = new Thickness(16, 12, 10, 3) });
            }
            nav.Children.Add(NavBtn(p, i));
        }
        navScroll.Content = nav;
        Grid.SetColumn(navScroll, 0);
        grid.Children.Add(navScroll);

        var host = new Grid { Margin = new Thickness(14, 10, 6, 10) };
        foreach (var p in _pages) host.Children.Add(p.Host);
        Grid.SetColumn(host, 1);
        grid.Children.Add(host);

        Width = 900;
        Height = 680;
        Content = grid;
        ShowPage(0);
    }

    private void AddPage(string title, string glyph, string group, Func<UIElement>? build, ScrollViewer? host = null)
    {
        _pages.Add(new SPage
        {
            Title = title, Glyph = glyph, Group = group, Build = build, Built = build == null,
            Host = host ?? new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed }
        });
    }

    private Button NavBtn(SPage p, int idx)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock
        {
            Text = p.Glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 15,
            Width = 26, VerticalAlignment = VerticalAlignment.Center, Tag = "noloc"
        });
        row.Children.Add(new TextBlock { Text = p.Title, VerticalAlignment = VerticalAlignment.Center });
        var b = new Button
        {
            Content = row,
            Style = (Style)Application.Current.Resources["ToolBtn"],
            Margin = new Thickness(8, 1, 8, 1),
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
        AutomationProperties.SetName(b, "Instellingenpagina " + p.Title);
        b.Click += (_, _) => ShowPage(idx);
        p.Nav = b;
        return b;
    }

    private void ShowPage(int idx)
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            var p = _pages[i];
            p.Host.Visibility = i == idx ? Visibility.Visible : Visibility.Collapsed;
            p.Nav.Background = i == idx ? (Brush)Application.Current.Resources["Field"] : Brushes.Transparent;
        }
        var shown = _pages[idx];
        if (!shown.Built && shown.Build != null)
        {
            shown.Built = true;
            try { shown.Host.Content = shown.Build(); }
            catch (Exception ex) { App.LogCrash("Settings page " + shown.Title, ex); shown.Host.Content = new TextBlock { Text = ex.Message, Margin = new Thickness(12), TextWrapping = TextWrapping.Wrap }; }
        }
        UI.FadeSlide(shown.Host, 8, 220);
    }

    // ---------- small builders ----------

    private static readonly System.Windows.Threading.DispatcherTimer SaveTimer = MakeSaveTimer();

    private static System.Windows.Threading.DispatcherTimer MakeSaveTimer()
    {
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        t.Tick += (_, _) => { t.Stop(); Db.Save(); };
        return t;
    }

    private static FrameworkElement SliderRow(string label, double min, double max, double value, Func<double, string> fmt, Action<double> set)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var head = new DockPanel();
        var val = new TextBlock { Text = fmt(value), Opacity = 0.75, FontSize = 11.5, Tag = "noloc" };
        DockPanel.SetDock(val, Dock.Right);
        head.Children.Add(val);
        head.Children.Add(new TextBlock { Text = label, Opacity = 0.75, FontSize = 11.5 });
        var sl = new Slider { Minimum = min, Maximum = max, Value = value, Margin = new Thickness(0, 4, 0, 0), SmallChange = (max - min) / 50, LargeChange = (max - min) / 10 };
        AutomationProperties.SetName(sl, label);
        sl.ValueChanged += (_, e) =>
        {
            val.Text = fmt(e.NewValue);
            set(e.NewValue);
            SaveTimer.Stop(); SaveTimer.Start();   // debounce: save shortly after the last change
        };
        sp.Children.Add(head);
        sp.Children.Add(sl);
        return sp;
    }

    private static Border BuildHoverCard()
    {
        var s = Db.Settings;
        return Card("Foto-hover (Foto's)",
            new TextBlock
            {
                Text = "Instellingen voor de hover-animatie op foto's. Het voorbeeld toont de wijzigingen meteen.",
                TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12, Margin = new Thickness(0, 0, 0, 8)
            },
            new HoverPreview(),
            SliderRow("Snelheid", 0.3, 3, s.HoverSpeed, v => v.ToString("0.0") + "×", v => s.HoverSpeed = Math.Round(v, 2)),
            SliderRow("Sterkte", 0, 2.5, s.HoverStrength, v => Math.Round(v * 100) + "%", v => s.HoverStrength = Math.Round(v, 2)),
            SliderRow("Dekking", 0, 1, s.HoverOpacity, v => Math.Round(v * 100) + "%", v => s.HoverOpacity = Math.Round(v, 2)),
            Chips("Kleur", new[]
            {
                ("Wit", "#FFFFFF"), ("IJsblauw", "#ECF3FF"), ("Blauw", "#0A84FF"), ("Indigo", "#5E5CE6"), ("Paars", "#BF5AF2"),
                ("Roze", "#FF375F"), ("Oranje", "#FF9F0A"), ("Groen", "#30D158"), ("Zwart", "#000000")
            }, s.HoverColor, v => { s.HoverColor = v; Db.Save(); }),
            ActionBtn("Hover-instellingen herstellen", false, () =>
            {
                s.HoverSpeed = 1; s.HoverStrength = 1; s.HoverOpacity = 1; s.HoverColor = "#ECF3FF";
                Db.Save();
                MessageBox.Show("Hover-instellingen hersteld. Heropen deze pagina om de schuifjes bij te werken.", "SleekMail");
            }));
    }

    private static readonly Dictionary<string, string> GroupGlyphs = new()
    {
        ["Foto's"] = "\uEB9F", ["E-mail"] = "\uE715", ["Algemeen"] = "\uE713", ["Drive"] = "\uE753"
    };

    private static Border BuildExperimentalCard()
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = "Proefonderdelen en kleine extra's. Alles is los aan of uit te zetten; wijzigingen werken meteen (behalve waar 'herstart' staat).",
            TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12, Margin = new Thickness(0, 0, 0, 8)
        });
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        bar.Children.Add(ActionBtn("Alles aan", false, () => { Experimental.SetAll(true); MessageBox.Show("Alles staat aan. Heropen deze pagina om de schakelaars bij te werken.", "Experimenteel"); }));
        bar.Children.Add(ActionBtn("Alles uit", false, () => { Experimental.SetAll(false); MessageBox.Show("Alles staat uit. Heropen deze pagina om de schakelaars bij te werken.", "Experimenteel"); }));
        bar.Children.Add(ActionBtn("Standaard herstellen", false, () => { Experimental.ResetAll(); MessageBox.Show("Standaardwaarden hersteld. Heropen deze pagina om de schakelaars bij te werken.", "Experimenteel"); }));
        sp.Children.Add(bar);

        var search = new TextBox { MinHeight = 28, Margin = new Thickness(0, 0, 0, 4) };
        AutomationProperties.SetName(search, "Zoeken in experimenten");
        search.ToolTip = "Zoeken in experimenten";
        sp.Children.Add(search);

        var rows = new List<(UIElement Toggle, UIElement Desc, string Text, UIElement Header)>();
        var headers = new Dictionary<UIElement, List<UIElement>>();
        foreach (var group in Experimental.All.GroupBy(f => f.Group))
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 2) };
            head.Children.Add(new TextBlock
            {
                Text = GroupGlyphs.TryGetValue(group.Key, out var g) ? g : "\uE713",
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 13, Opacity = 0.7, Margin = new Thickness(0, 0, 8, 0), Tag = "noloc"
            });
            head.Children.Add(new TextBlock { Text = group.Key.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold, Opacity = 0.6 });
            sp.Children.Add(head);
            headers[head] = new List<UIElement>();
            foreach (var f in group)
            {
                var id = f.Id;
                var tg = Toggle(f.Title, Experimental.On(id), v => Experimental.Set(id, v));
                var ds = new TextBlock { Text = f.Description, FontSize = 11.5, Opacity = 0.6, Margin = new Thickness(24, -2, 0, 4), TextWrapping = TextWrapping.Wrap };
                sp.Children.Add(tg);
                sp.Children.Add(ds);
                rows.Add((tg, ds, (f.Title + " " + f.Description + " " + Loc.T(f.Title) + " " + Loc.T(f.Description)).ToLowerInvariant(), head));
                headers[head].Add(tg);
            }
        }
        search.TextChanged += (_, _) =>
        {
            var q = search.Text.Trim().ToLowerInvariant();
            foreach (var r in rows)
            {
                var vis = q.Length == 0 || r.Text.Contains(q) ? Visibility.Visible : Visibility.Collapsed;
                r.Toggle.Visibility = vis;
                r.Desc.Visibility = vis;
            }
            foreach (var kv in headers)
                kv.Key.Visibility = kv.Value.Any(t => t.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
        };
        return new Border
        {
            Background = (Brush)Application.Current.Resources["Panel"],
            CornerRadius = new CornerRadius(14), Padding = new Thickness(14), Margin = new Thickness(0, 0, 8, 12),
            Child = new StackPanel { Children = { CardHeader("Experimenteel"), sp } }
        };
    }

    private static readonly Dictionary<string, string> CardGlyphs = new()
    {
        ["Thema en kleur"] = "\uE790", ["Lettertype en grootte"] = "\uE8D2", ["Venster en animaties"] = "\uE8A7",
        ["Scrollen en tooltips"] = "\uE7C9", ["Taal / Language / Langue"] = "\uE774", ["Voorbeeld van datum en tijd"] = "\uE121",
        ["Berichten lezen"] = "\uE8A5", ["Berichtenlijst"] = "\uE8FD", ["Acties en bevestigingen"] = "\uE73E",
        ["Meldingen"] = "\uEA8F", ["Achtergrond en opstarten"] = "\uE7E8", ["Synchronisatie"] = "\uE895", ["Cache"] = "\uE74C",
        ["Foto's – weergave"] = "\uEB9F", ["Foto-hover (Foto's)"] = "\uE91B", ["Experimenteel"] = "\uE9D9",
        ["OAuth-instellingen"] = "\uE8D7", ["Over SleekMail"] = "\uE946", ["Mappen en sneltoetsen"] = "\uE8B7",
        ["Back-up van instellingen"] = "\uE74E", ["Herstellen en herstarten"] = "\uE777"
    };

    private static FrameworkElement CardHeader(string title)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        if (CardGlyphs.TryGetValue(title, out var glyph))
        {
            var icon = new TextBlock
            {
                Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16,
                Margin = new Thickness(0, 1, 9, 0), VerticalAlignment = VerticalAlignment.Center, Tag = "noloc"
            };
            icon.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            row.Children.Add(icon);
        }
        row.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private static Border Card(string title, params UIElement[] children)
    {
        var sp = new StackPanel();
        sp.Children.Add(CardHeader(title));
        foreach (var c in children) sp.Children.Add(c);
        return new Border
        {
            Background = (Brush)Application.Current.Resources["Panel"],
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 8, 12),
            Child = sp
        };
    }

    private static UniformGrid Cols(params UIElement[] kids)
    {
        var g = new UniformGrid { Columns = 2 };
        foreach (var k in kids) g.Children.Add(k);
        return g;
    }

    private static FrameworkElement LabeledField(string label, Control input)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 10, 8) };
        sp.Children.Add(new TextBlock { Text = label, Opacity = 0.75, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 2), TextWrapping = TextWrapping.Wrap });
        input.MinHeight = Math.Max(input.MinHeight, 26);
        AutomationProperties.SetName(input, label);
        sp.Children.Add(input);
        return sp;
    }

    private static FrameworkElement TextField(string label, string value, Action<string> set)
    {
        var tb = new TextBox { Text = value };
        tb.LostFocus += (_, _) => set(tb.Text.Trim());
        return LabeledField(label, tb);
    }

    private static FrameworkElement IntField(string label, int value, int min, int max, Action<int> set)
    {
        var tb = new TextBox { Text = value.ToString() };
        tb.LostFocus += (_, _) =>
        {
            if (int.TryParse(tb.Text.Trim(), out int v)) { v = Math.Clamp(v, min, max); set(v); tb.Text = v.ToString(); }
            else tb.Text = value.ToString();
        };
        return LabeledField(label, tb);
    }

    private static FrameworkElement DoubleField(string label, double value, double min, double max, Action<double> set)
    {
        var tb = new TextBox { Text = value.ToString("0.0#", CultureInfo.InvariantCulture) };
        tb.LostFocus += (_, _) =>
        {
            var txt = tb.Text.Trim().Replace(',', '.');
            if (double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
            {
                v = Math.Clamp(v, min, max);
                set(v);
                tb.Text = v.ToString("0.0#", CultureInfo.InvariantCulture);
            }
        };
        return LabeledField(label, tb);
    }

    private static FrameworkElement Toggle(string label, bool value, Action<bool> set)
    {
        var cb = new CheckBox { Content = label, IsChecked = value, Margin = new Thickness(0, 4, 10, 4) };
        AutomationProperties.SetName(cb, label);
        cb.Checked += (_, _) => set(true);
        cb.Unchecked += (_, _) => set(false);
        return cb;
    }

    private static FrameworkElement Chips(string label, (string Text, string Value)[] options, string current, Action<string> set)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        sp.Children.Add(new TextBlock { Text = label, Opacity = 0.75, FontSize = 11.5, Margin = new Thickness(0, 0, 0, 4) });
        var lb = new ListBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel))),
            ItemContainerStyle = (Style)Application.Current.Resources["ChipItem"]
        };
        AutomationProperties.SetName(lb, label);
        ListBoxItem? selected = null;
        foreach (var (text, value) in options)
        {
            object content = text;
            if (value.StartsWith("#") && value.Length == 7)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new System.Windows.Shapes.Ellipse { Width = 11, Height = 11, Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)), Margin = new Thickness(0, 0, 7, 0), Stroke = Brushes.White, StrokeThickness = 1 });
                row.Children.Add(new TextBlock { Text = text });
                content = row;
            }
            var item = new ListBoxItem { Content = content, Tag = value };
            lb.Items.Add(item);
            if (value.Equals(current, StringComparison.OrdinalIgnoreCase)) selected = item;
        }
        lb.SelectedItem = selected;
        lb.SelectionChanged += (_, _) => { if (lb.SelectedItem is ListBoxItem it && it.Tag is string v) set(v); };
        sp.Children.Add(lb);
        return sp;
    }

    private static Button ActionBtn(string text, bool accent, Action click)
    {
        var b = new Button
        {
            Content = text,
            Style = (Style)Application.Current.Resources[accent ? "AccentBtn" : "ToolBtn"],
            Margin = new Thickness(0, 0, 8, 6),
            Background = accent ? null : (Brush)Application.Current.Resources["Field"]
        };
        b.Click += (_, _) =>
        {
            try { click(); }
            catch (Exception ex) { App.LogCrash("Settings action", ex); MessageBox.Show(ex.Message, "SleekMail"); }
        };
        return b;
    }

    // ---------- General ----------

    // ---------- Pages ----------

    private static readonly (string Text, string Value)[] AccentOptions =
    {
        ("Blauw", "#0A84FF"), ("Indigo", "#5E5CE6"), ("Paars", "#BF5AF2"), ("Roze", "#FF375F"), ("Rood", "#FF453A"),
        ("Oranje", "#FF9F0A"), ("Groen", "#30D158"), ("Cyaan", "#64D2FF"), ("Grafiet", "#98989D")
    };

    private void RestartApp()
    {
        Db.Save();
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe)) return;
        Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & start \"\" \"" + exe + "\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false
        });
        _main.ExitApp();
    }

    private static void OpenPath(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "SleekMail"); }
    }

    private static FrameworkElement InfoLine(string label, string value)
    {
        var dp = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var l = new TextBlock { Text = label, Opacity = 0.65, Width = 130 };
        DockPanel.SetDock(l, Dock.Left);
        dp.Children.Add(l);
        dp.Children.Add(new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, Tag = "noloc" });
        return dp;
    }

    private static FrameworkElement ButtonRow(params UIElement[] buttons)
    {
        var wp = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        foreach (var b in buttons) wp.Children.Add(b);
        return wp;
    }

    private static FrameworkElement Hint(string text) =>
        new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.65, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) };

    // --- Uiterlijk
    private UIElement BuildAppearancePage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        page.Children.Add(Card("Thema en kleur",
            Chips("Thema", new[] { ("Systeem", "Systeem"), ("Licht", "Licht"), ("Donker", "Donker") }, s.Theme, v => App.SetTheme(v)),
            Chips("Glas (Liquid Glass)", new[] { ("Uit", "Uit"), ("Getint", "Getint"), ("Helder", "Helder") }, s.GlassStyle,
                v => { s.GlassStyle = v; Db.Save(); App.ApplyThemeResources(s); App.RefreshWindows(); }),
            Chips("Accentkleur", AccentOptions, s.AccentColor, v => { s.AccentColor = v; App.ApplyThemeResources(s); App.RefreshWindows(); }),
            TextField("Eigen accentkleur (#RRGGBB)", s.AccentColor, v =>
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(v, "^#[0-9A-Fa-f]{6}$")) return;
                s.AccentColor = v.ToUpperInvariant();
                Db.Save();
                App.ApplyThemeResources(s);
                App.RefreshWindows();
            })));

        page.Children.Add(Card("Lettertype en grootte",
            Cols(
                DoubleField("Lettergrootte interface", s.UiFontSize, 10, 20, v => s.UiFontSize = v),
                DoubleField("Lettergrootte lijst", s.ListFontSize, 10, 20, v => s.ListFontSize = v),
                DoubleField("Leeszoom (1.0 = 100%)", s.ReaderZoom, 0.5, 3, v => s.ReaderZoom = v),
                new Border())));

        page.Children.Add(Card("Venster en animaties",
            Cols(
                Toggle("Windows 11 Mica (herstart nodig)", s.UseMica, v => s.UseMica = v),
                Toggle("Hoog contrast (herstart nodig)", s.HighContrast, v => s.HighContrast = v),
                Toggle("Animaties verminderen (herstart nodig)", s.ReduceMotion, v => s.ReduceMotion = v),
                Toggle("Altijd bovenop andere vensters", s.AlwaysOnTop, v => { s.AlwaysOnTop = v; _main.Topmost = v; }),
                Toggle("Bureaubladwidget tonen", s.ShowWidget, v => { s.ShowWidget = v; _main.ToggleWidget(v); }),
                new Border()),
            SliderRow("Animatiesnelheid (herstart nodig)", 0.5, 2.0, s.AnimSpeed, v => v.ToString("0.0") + "×", v => s.AnimSpeed = Math.Round(v, 2))));

        page.Children.Add(Card("Scrollen en tooltips",
            SliderRow("Scrollsnelheid", 0.3, 3, s.ScrollSpeed, v => v.ToString("0.0") + "×", v => s.ScrollSpeed = Math.Round(v, 2)),
            SliderRow("Zachtheid van scrollen (laag = zachter)", 4, 40, s.ScrollSmooth, v => Math.Round(v).ToString(), v => s.ScrollSmooth = Math.Round(v)),
            SliderRow("Vertraging van tooltips in ms (herstart nodig)", 0, 1500, s.TooltipDelay, v => Math.Round(v) + " ms", v => s.TooltipDelay = (int)Math.Round(v))));
        return page;
    }

    // --- Taal en regio
    private UIElement BuildLanguagePage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        var status = new TextBlock { Opacity = 0.7, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), Tag = "noloc" };
        status.Text = Loc.Diagnose().Replace("\n", "   ·   ");
        page.Children.Add(Card("Taal / Language / Langue",
            Hint("De taal wisselt meteen in alle vensters. Herstart voor een volledige toepassing (bijvoorbeeld datums in lijsten)."),
            Chips("Taal", Loc.Languages, s.Language, v =>
            {
                if (s.Language == v) return;
                Loc.SetLanguage(v);
                status.Text = Loc.Diagnose().Replace("\n", "   ·   ");
                var ask = System.Windows.MessageBox.Show(
                    Loc.For(v, "Taal gewijzigd. Herstart SleekMail om overal toe te passen.") + "\n\n" +
                    (v == "en" ? "Restart now?" : v == "fr" ? "Redémarrer maintenant ?" : "Nu herstarten?"),
                    "SleekMail", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ask == MessageBoxResult.Yes) RestartApp();
            }),
            ButtonRow(
                ActionBtn("Taaldiagnose", false, () => { Loc.Refresh(); MessageBox.Show(Loc.Diagnose(), "SleekMail"); }),
                ActionBtn("Nu herstarten", true, RestartApp)),
            status));
        page.Children.Add(Card("Voorbeeld van datum en tijd",
            InfoLine("Nu", DateTime.Now.ToString("dddd d MMMM yyyy, HH:mm")),
            InfoLine("Korte datum", DateTime.Now.ToString("d MMM yyyy"))));
        return page;
    }

    // --- Meldingen en achtergrond
    private UIElement BuildNotificationsPage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        page.Children.Add(Card("Meldingen",
            Cols(
                Toggle("Meldingen inschakelen", s.EnableNotifications, v => s.EnableNotifications = v),
                Toggle("Afzender/onderwerp tonen in melding", s.NotificationPreview, v => s.NotificationPreview = v),
                Toggle("Meldingsgeluid", s.NotificationSound, v => s.NotificationSound = v),
                new Border()),
            SliderRow("Duur van kleine meldingen (seconden)", 1, 8, s.ToastSeconds, v => v.ToString("0.0") + " s", v => s.ToastSeconds = Math.Round(v, 1)),
            ActionBtn("Testmelding", false, () => Notifier.ShowTest(_main.TrayIcon))));
        page.Children.Add(Card("Achtergrond en opstarten",
            Cols(
                Toggle("Op achtergrond blijven draaien (systeemvak)", s.RunInBackground, v => s.RunInBackground = v),
                Toggle("Starten met Windows", s.StartWithWindows, v => s.StartWithWindows = v),
                Toggle("Bureaubladwidget tonen", s.ShowWidget, v => { s.ShowWidget = v; _main.ToggleWidget(v); }),
                new Border())));
        return page;
    }

    // --- Lezen en lijst
    private UIElement BuildReadingPage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        page.Children.Add(Card("Berichten lezen",
            Chips("HTML-weergave", new[] { ("Auto", "Auto"), ("Wit", "Wit"), ("Donker", "Donker") }, s.HtmlMode, v => s.HtmlMode = v),
            Chips("Externe afbeeldingen", new[] { ("Nooit", "Nooit"), ("Vragen", "Vragen"), ("Altijd", "Altijd") }, s.RemoteImages, v => s.RemoteImages = v),
            SliderRow("Leeszoom", 0.5, 2.5, s.ReaderZoom, v => Math.Round(v * 100) + "%", v => s.ReaderZoom = Math.Round(v, 2))));
        page.Children.Add(Card("Berichtenlijst",
            Chips("Lijstdichtheid", new[] { ("Compact", "Compact"), ("Normaal", "Normaal"), ("Ruim", "Ruim") }, s.ListDensity, v => s.ListDensity = v),
            SliderRow("Lettergrootte lijst", 10, 20, s.ListFontSize, v => v.ToString("0.0"), v => s.ListFontSize = Math.Round(v, 1))));
        page.Children.Add(Card("Acties en bevestigingen",
            Cols(
                Toggle("Verwijderen bevestigen", s.ConfirmDelete, v => s.ConfirmDelete = v),
                new Border()),
            SliderRow("Ongedaan maken verzenden (seconden)", 0, 30, s.UndoSendSeconds, v => Math.Round(v) + " s", v => s.UndoSendSeconds = (int)Math.Round(v))));
        return page;
    }

    // --- Synchronisatie en cache
    private UIElement BuildSyncPage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        page.Children.Add(Card("Synchronisatie",
            Cols(
                Toggle("Push (IMAP IDLE)", s.EnablePush, v => s.EnablePush = v),
                new Border(),
                IntField("Poll-interval (seconden)", s.PollIntervalSeconds, 10, 3600, v => s.PollIntervalSeconds = v),
                IntField("Berichten synchroniseren (nieuwste)", s.SyncCount, 50, 5000, v => s.SyncCount = v),
                IntField("Berichten tonen in lijst", s.ShowCount, 50, 5000, v => s.ShowCount = v),
                IntField("Vooraf laden (berichttekst)", s.PrefetchCount, 0, 100, v => s.PrefetchCount = v))));

        _cacheLabel.Text = CacheText();
        var clear = ActionBtn("Cache wissen", false, () =>
        {
            Cache.ClearAll();
            _cacheLabel.Text = CacheText();
            MessageBox.Show("Cache gewist. Mappen worden opnieuw gesynchroniseerd.", "SleekMail");
        });
        var thumbLabel = new TextBlock { Opacity = 0.75, VerticalAlignment = VerticalAlignment.Center, Tag = "noloc", Text = ThumbCacheText() };
        var clearThumbs = ActionBtn("Miniatuurcache wissen", false, () =>
        {
            ClearThumbCache();
            thumbLabel.Text = ThumbCacheText();
        });
        var row1 = new StackPanel { Orientation = Orientation.Horizontal };
        row1.Children.Add(clear); row1.Children.Add(_cacheLabel);
        var row2 = new StackPanel { Orientation = Orientation.Horizontal };
        row2.Children.Add(clearThumbs); row2.Children.Add(thumbLabel);
        page.Children.Add(Card("Cache", row1, row2));
        return page;
    }

    private static string[] ThumbDirs()
    {
        try
        {
            return Directory.GetDirectories(App.DataDir).Where(d =>
            {
                var n = Path.GetFileName(d).ToLowerInvariant();
                return n.StartsWith("thumbs") || n.StartsWith("photoindex") || n == "drivethumbs";
            }).ToArray();
        }
        catch { return Array.Empty<string>(); }
    }

    private static string ThumbCacheText()
    {
        long total = 0;
        foreach (var d in ThumbDirs())
            try { total += new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length); } catch { }
        return "Miniaturen: " + (total / 1048576.0).ToString("0.0") + " MB";
    }

    private static void ClearThumbCache()
    {
        foreach (var d in ThumbDirs())
            try { Directory.Delete(d, true); } catch { }
    }

    // --- Foto's en Drive
    private UIElement BuildPhotosPage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        page.Children.Add(Card("Foto's – weergave",
            Hint("Wijzigingen aan afstand en hoeken zijn zichtbaar zodra je het Foto's-venster opnieuw opent of van grootte verandert."),
            Chips("Standaardweergave", new[] { ("Jaren", "Jaren"), ("Maanden", "Maanden"), ("Dagen", "Dagen"), ("Alles", "Alles") }, s.PhotoMode, v => s.PhotoMode = v),
            SliderRow("Ruimte tussen foto's (px)", 4, 40, s.PhotoGap, v => Math.Round(v) + " px", v => s.PhotoGap = Math.Round(v)),
            SliderRow("Hoekafronding (px)", 0, 28, s.PhotoRadius, v => Math.Round(v) + " px", v => s.PhotoRadius = Math.Round(v)),
            SliderRow("Interval diavoorstelling (seconden)", 1, 15, s.SlideshowSeconds, v => v.ToString("0.0") + " s", v => s.SlideshowSeconds = Math.Round(v, 1))));
        page.Children.Add(BuildHoverCard());
        return page;
    }

    // --- Experimenteel
    private UIElement BuildExperimentalPage()
    {
        var page = new StackPanel();
        page.Children.Add(BuildExperimentalCard());
        return page;
    }

    // --- OAuth
    private UIElement BuildOAuthPage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        page.Children.Add(Card("OAuth-instellingen",
            Hint("Alleen nodig voor Microsoft 365 en Google-aanmelding. Laat leeg als je een app-wachtwoord gebruikt."),
            Cols(
                TextField("Azure Client ID (Microsoft 365 / UAntwerpen)", s.AzureClientId, v => s.AzureClientId = v),
                TextField("Azure tenant (common / organizations / tenant-ID)", s.AzureTenant, v => s.AzureTenant = v),
                TextField("Google OAuth Client ID", s.GoogleClientId, v => s.GoogleClientId = v),
                TextField("Google OAuth Client Secret", s.GoogleClientSecret, v => s.GoogleClientSecret = v))));
        return page;
    }

    // --- Onderhoud en info
    private UIElement BuildMaintenancePage()
    {
        var page = new StackPanel();
        var ver = typeof(SettingsWindow).Assembly.GetName().Version?.ToString(3) ?? "?";
        page.Children.Add(Card("Over SleekMail",
            InfoLine("Versie", ver),
            InfoLine("Gegevensmap", App.DataDir),
            InfoLine("Runtime", System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription),
            InfoLine("Taal", Loc.Lang)));

        page.Children.Add(Card("Mappen en sneltoetsen",
            ButtonRow(
                ActionBtn("Gegevensmap openen", false, () => OpenPath(App.DataDir)),
                ActionBtn("Crashlog openen", false, () => { if (File.Exists(App.CrashLogPath)) OpenPath(App.CrashLogPath); else MessageBox.Show("Er is geen crashlog. Dat is goed nieuws.", "SleekMail"); }),
                ActionBtn("Sneltoetsen tonen", false, () =>
                {
                    try { var win = new ShortcutsWindow(); UI.SetSafeOwner(win, this); win.Show(); }
                    catch (Exception ex) { App.LogCrash("Shortcuts", ex); }
                }))));

        page.Children.Add(Card("Back-up van instellingen",
            Hint("Bewaart alle instellingen (niet je accounts of mails) in één bestand, bijvoorbeeld om ze op een andere computer te gebruiken."),
            ButtonRow(
                ActionBtn("Instellingen exporteren…", false, () =>
                {
                    var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "SleekMail-instellingen (*.json)|*.json", FileName = "SleekMail-instellingen.json" };
                    if (dlg.ShowDialog(this) != true) return;
                    File.WriteAllText(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(Db.Settings, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                    MessageBox.Show("Instellingen geëxporteerd.", "SleekMail");
                }),
                ActionBtn("Instellingen importeren…", false, () =>
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "SleekMail-instellingen (*.json)|*.json" };
                    if (dlg.ShowDialog(this) != true) return;
                    var imported = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(dlg.FileName));
                    if (imported == null) { MessageBox.Show("Dit bestand bevat geen geldige instellingen.", "SleekMail"); return; }
                    Db.Data.Settings = imported;
                    Db.Save();
                    if (MessageBox.Show("Instellingen geïmporteerd. SleekMail moet herstarten om ze toe te passen. Nu herstarten?", "SleekMail", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes) RestartApp();
                }))));

        page.Children.Add(Card("Herstellen en herstarten",
            Hint("Standaardinstellingen herstellen laat je accounts, regels en mails ongemoeid."),
            ButtonRow(
                ActionBtn("Standaardinstellingen herstellen", false, () =>
                {
                    if (MessageBox.Show("Alle instellingen terugzetten naar de standaardwaarden? SleekMail herstart daarna.", "SleekMail", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                    var fresh = new AppSettings
                    {
                        AzureClientId = Db.Settings.AzureClientId, AzureTenant = Db.Settings.AzureTenant,
                        GoogleClientId = Db.Settings.GoogleClientId, GoogleClientSecret = Db.Settings.GoogleClientSecret,
                        GoogleDriveToken2 = Db.Settings.GoogleDriveToken2, Language = Db.Settings.Language
                    };
                    Db.Data.Settings = fresh;
                    RestartApp();
                }),
                ActionBtn("Nu herstarten", true, RestartApp))));
        return page;
    }

    private static string CacheText()
    {
        double mb = Cache.GetCacheSizeBytes() / 1048576.0;
        return "Cachegrootte: " + mb.ToString("0.0") + " MB";
    }

    // ---------- Accounts ----------

    private UIElement BuildAccountsPage()
    {
        var page = new StackPanel();
        RefreshAccountList();
        _accList.SelectionChanged += (_, _) => LoadAccountEditor();
        AutomationProperties.SetName(_accList, "Accounts");

        var buttons = new WrapPanel();
        buttons.Children.Add(ActionBtn("Account toevoegen...", true, () =>
        {
            var win = new AddAccountWindow(_mail);
            UI.SetSafeOwner(win, this);
            if (win.ShowDialog() == true) RefreshAccountList();
        }));
        buttons.Children.Add(ActionBtn("Account verwijderen", false, RemoveSelectedAccount));

        page.Children.Add(Card("Accounts", _accList, buttons));

        _aEditor.Children.Add(_aInfo);
        _aEditor.Children.Add(Cols(
            LabeledField("Weergavenaam", _aName),
            LabeledField("Aanmeldnaam / UPN (Microsoft 365)", _aLogin),
            LabeledField("IMAP-server", _aImapHost),
            LabeledField("IMAP-poort", _aImapPort),
            LabeledField("SMTP-server", _aSmtpHost),
            LabeledField("SMTP-poort", _aSmtpPort)));
        _aEditor.Children.Add(_aImapSsl);
        _aEditor.Children.Add(_aSmtpSsl);
        _aEditor.Children.Add(LabeledField("Nieuw wachtwoord (leeg laten = ongewijzigd)", _aPassword));
        _aEditor.Children.Add(LabeledField("Handtekening", _aSignature));
        _aEditor.Children.Add(_aReplyOn);
        _aEditor.Children.Add(LabeledField("Onderwerp automatisch antwoord", _aReplySubject));
        _aEditor.Children.Add(LabeledField("Tekst automatisch antwoord", _aReplyBody));
        var saveBtn = ActionBtn("Wijzigingen opslaan", true, () => CommitAccountEditor(true));
        var testBtn = ActionBtn("Verbinding testen", false, async () =>
        {
            if (_accList.SelectedItem is not AccountInfo acc) return;
            CommitAccountEditor(false);
            try
            {
                await _mail.TestAccountAsync(acc);
                MessageBox.Show("Verbinding geslaagd.", "SleekMail");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Verbinding mislukt", MessageBoxButton.OK, MessageBoxImage.Error); }
        });
        var row = new WrapPanel();
        row.Children.Add(saveBtn);
        row.Children.Add(testBtn);
        _aEditor.Children.Add(row);
        page.Children.Add(Card("Account bewerken", _aEditor));
        return page;
    }

    private void RefreshAccountList()
    {
        var selected = _accList.SelectedItem;
        _accList.ItemsSource = null;
        _accList.ItemsSource = Db.Accounts.ToList();
        if (selected != null && Db.Accounts.Contains(selected)) _accList.SelectedItem = selected;
    }

    private AccountInfo? _editing;

    private void LoadAccountEditor()
    {
        CommitAccountEditor(false);
        if (_accList.SelectedItem is not AccountInfo a)
        {
            _editing = null;
            _aEditor.Visibility = Visibility.Collapsed;
            return;
        }
        _editing = a;
        _aEditor.Visibility = Visibility.Visible;
        _aInfo.Text = a.Email + " - " + a.Provider;
        _aName.Text = a.DisplayName;
        _aLogin.Text = a.LoginName;
        _aImapHost.Text = a.ImapHost;
        _aImapPort.Text = a.ImapPort.ToString();
        _aSmtpHost.Text = a.SmtpHost;
        _aSmtpPort.Text = a.SmtpPort.ToString();
        _aImapSsl.IsChecked = a.ImapSsl;
        _aSmtpSsl.IsChecked = a.SmtpSsl;
        _aPassword.Password = "";
        _aSignature.Text = a.Signature;
        _aReplyOn.IsChecked = a.AutoReplyEnabled;
        _aReplySubject.Text = a.AutoReplySubject;
        _aReplyBody.Text = a.AutoReplyBody;
    }

    private void CommitAccountEditor(bool notify)
    {
        var a = _editing;
        if (a == null) return;
        a.DisplayName = _aName.Text.Trim();
        a.LoginName = _aLogin.Text.Trim();
        a.ImapHost = _aImapHost.Text.Trim();
        if (int.TryParse(_aImapPort.Text, out int ip)) a.ImapPort = ip;
        a.SmtpHost = _aSmtpHost.Text.Trim();
        if (int.TryParse(_aSmtpPort.Text, out int sp)) a.SmtpPort = sp;
        a.ImapSsl = _aImapSsl.IsChecked == true;
        a.SmtpSsl = _aSmtpSsl.IsChecked == true;
        if (!string.IsNullOrEmpty(_aPassword.Password)) { a.SetPassword(_aPassword.Password); _aPassword.Password = ""; }
        a.Signature = _aSignature.Text;
        a.AutoReplyEnabled = _aReplyOn.IsChecked == true;
        a.AutoReplySubject = _aReplySubject.Text;
        a.AutoReplyBody = _aReplyBody.Text;
        Db.Save();
        if (notify) { RefreshAccountList(); MessageBox.Show("Account opgeslagen.", "SleekMail"); }
    }

    private void RemoveSelectedAccount()
    {
        if (_accList.SelectedItem is not AccountInfo a) return;
        if (MessageBox.Show("Account " + a.Email + " verwijderen? De lokale cache voor dit account wordt gewist.", "SleekMail", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        _editing = null;
        _mail.ForgetAccount(a);
        Cache.RemoveAccount(a.Id);
        Db.Accounts.Remove(a);
        Db.Rules.RemoveAll(r => r.AccountId == a.Id);
        Db.Save();
        _aEditor.Visibility = Visibility.Collapsed;
        RefreshAccountList();
    }

    // ---------- Rules ----------

    private MailRule? _editingRule;

    private UIElement BuildRulesPage()
    {
        var page = new StackPanel();
        RefreshRuleList();
        _ruleList.SelectionChanged += (_, _) => LoadRuleEditor();
        AutomationProperties.SetName(_ruleList, "Regels");

        _rField.ItemsSource = new[] { "Afzender", "Onderwerp", "Berichttekst" };
        _rAction.ItemsSource = new[] { "Verplaatsen naar map", "Markeren als gelezen", "Vlag zetten", "Verwijderen", "Automatisch antwoorden" };

        var buttons = new WrapPanel();
        buttons.Children.Add(ActionBtn("Regel toevoegen", true, () =>
        {
            var r = new MailRule();
            Db.Rules.Add(r);
            Db.Save();
            RefreshRuleList();
            _ruleList.SelectedItem = r;
        }));
        buttons.Children.Add(ActionBtn("Regel verwijderen", false, () =>
        {
            if (_ruleList.SelectedItem is not MailRule r) return;
            _editingRule = null;
            Db.Rules.Remove(r);
            Db.Save();
            _rEditor.Visibility = Visibility.Collapsed;
            RefreshRuleList();
        }));
        page.Children.Add(Card("Automatiseringsregels", new TextBlock { Text = "Regels worden toegepast op nieuwe ongelezen berichten in het postvak IN zolang SleekMail draait.", TextWrapping = TextWrapping.Wrap, Opacity = 0.7, Margin = new Thickness(0, 0, 0, 6) }, _ruleList, buttons));

        _rEditor.Children.Add(_rEnabled);
        _rEditor.Children.Add(Cols(
            LabeledField("Naam", _rName),
            LabeledField("Account", _rAccount),
            LabeledField("Veld", _rField),
            LabeledField("Bevat tekst", _rContains),
            LabeledField("Actie", _rAction),
            LabeledField("Doelmap (bij verplaatsen)", _rTarget)));
        _rEditor.Children.Add(LabeledField("Antwoordtekst (bij automatisch antwoorden)", _rReply));
        _rEditor.Children.Add(ActionBtn("Regel opslaan", true, () => CommitRuleEditor(true)));
        page.Children.Add(Card("Regel bewerken", _rEditor));
        return page;
    }

    private void RefreshRuleList()
    {
        var selected = _ruleList.SelectedItem;
        _ruleList.ItemsSource = null;
        _ruleList.ItemsSource = Db.Rules.ToList();
        if (selected != null && Db.Rules.Contains(selected)) _ruleList.SelectedItem = selected;
    }

    private static readonly string[] FieldKeys = { "Sender", "Subject", "Body" };
    private static readonly string[] ActionKeys = { "Move", "MarkRead", "Flag", "Delete", "AutoReply" };

    private void LoadRuleEditor()
    {
        CommitRuleEditor(false);
        if (_ruleList.SelectedItem is not MailRule r)
        {
            _editingRule = null;
            _rEditor.Visibility = Visibility.Collapsed;
            return;
        }
        _editingRule = r;
        _rEditor.Visibility = Visibility.Visible;
        var accounts = new List<object> { "Alle accounts" };
        accounts.AddRange(Db.Accounts);
        _rAccount.ItemsSource = accounts;
        _rAccount.SelectedItem = Db.Accounts.FirstOrDefault(a => a.Id == r.AccountId) is AccountInfo acc ? acc : accounts[0];
        _rName.Text = r.Name;
        _rEnabled.IsChecked = r.Enabled;
        _rField.SelectedIndex = Math.Max(0, Array.IndexOf(FieldKeys, r.Field));
        _rAction.SelectedIndex = Math.Max(0, Array.IndexOf(ActionKeys, r.Action));
        _rContains.Text = r.ContainsText;
        _rTarget.Text = r.TargetFolder;
        _rReply.Text = r.AutoReplyText;
    }

    private void CommitRuleEditor(bool notify)
    {
        var r = _editingRule;
        if (r == null) return;
        r.Name = string.IsNullOrWhiteSpace(_rName.Text) ? "Regel" : _rName.Text.Trim();
        r.Enabled = _rEnabled.IsChecked == true;
        r.AccountId = _rAccount.SelectedItem is AccountInfo a ? a.Id : "";
        r.Field = FieldKeys[Math.Clamp(_rField.SelectedIndex, 0, FieldKeys.Length - 1)];
        r.Action = ActionKeys[Math.Clamp(_rAction.SelectedIndex, 0, ActionKeys.Length - 1)];
        r.ContainsText = _rContains.Text.Trim();
        r.TargetFolder = _rTarget.Text.Trim();
        r.AutoReplyText = _rReply.Text;
        Db.Save();
        if (notify) { RefreshRuleList(); MessageBox.Show("Regel opgeslagen.", "SleekMail"); }
    }
}
