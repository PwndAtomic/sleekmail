using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SleekMail;

// Theme switching, extra shortcuts and small productivity features.
public partial class MainWindow
{
    private double _sideSaved = 250;
    private bool _sideHidden;
    private readonly Stack<CachedMessage> _closedTabs = new();

    public static readonly (string Name, string Hex)[] AccentPresets =
    {
        ("Blauw", "#0A84FF"), ("Indigo", "#5E5CE6"), ("Paars", "#BF5AF2"), ("Roze", "#FF375F"),
        ("Rood", "#FF453A"), ("Oranje", "#FF9F0A"), ("Groen", "#30D158"), ("Cyaan", "#64D2FF"), ("Grafiet", "#98989D")
    };

    public void OnThemeChanged()
    {
        try
        {
            _htmlCache.Clear();
            _htmlOrder.Clear();
            BuildTree();
            ApplyAppearance();
            if (Experimental.On("app.themeCrossfade")) UI.FadeIn(Root, 240);
            if (Experimental.On("app.toastOnTheme")) ShowToast("Thema: " + (App.IsDark ? "donker" : "licht") + (App.Glass ? " · glas" : ""), "\uE790");
            bool allow = Db.Settings.RemoteImages == "Altijd";
            if (_msgTab != null && _tvMime != null) _ = ShowTabMimeAsync(_tvMime, ++_btSeq, allow);
            else if (_selectedMime != null && _selectedMsg != null && !_showingEmpty) _ = RenderMimeAsync(_selectedMime, ++_renderSeq, allow);
            else if (_showingEmpty) ShowEmpty(true);
        }
        catch (Exception ex) { App.LogCrash("ThemeChanged", ex); }
    }

    private void SetAccent(string hex)
    {
        Db.Settings.AccentColor = hex;
        Db.Save();
        App.ApplyThemeResources(Db.Settings);
        App.RefreshWindows();
    }

    private void CycleGlass()
    {
        var next = Db.Settings.GlassStyle switch { "Uit" => "Getint", "Getint" => "Helder", _ => "Uit" };
        SetGlass(next);
    }

    private void SetGlass(string style)
    {
        Db.Settings.GlassStyle = style;
        Db.Save();
        App.ApplyThemeResources(Db.Settings);
        App.RefreshWindows();
    }

    // ---- standalone sections: photos, Google Drive
    private PhotosWindow? _photosWin;

    private void AttachToNewMail(List<string> paths)
    {
        try
        {
            if (Db.Accounts.Count == 0) { OpenAddAccount(); return; }
            var win = new ComposeWindow(_mail, "new", null, null, null);
            win.AttachFiles(paths);
            UI.SetSafeOwner(win, this);
            win.Show();
        }
        catch (Exception ex) { App.LogCrash("AttachToNewMail", ex); MessageBox.Show(ex.Message); }
    }

    public void OpenPhotos()
    {
        try
        {
            if (_photosWin != null) { _photosWin.Activate(); return; }
            _photosWin = new PhotosWindow(AttachToNewMail);
            _photosWin.Closed += (_, _) => _photosWin = null;
            _photosWin.Show();
        }
        catch (Exception ex) { App.LogCrash("OpenPhotos", ex); MessageBox.Show(ex.Message, "Foto's"); }
    }

    private void BtnPhotos_Click(object sender, RoutedEventArgs e) => OpenPhotos();

    private async void BtnDrive_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await GoogleAccess.GetTokenAsync();          // signs in on first use
            new CloudBrowserWindow(new DriveProvider(), AttachToNewMail).Show();
        }
        catch (Exception ex) { App.LogCrash("Drive", ex); MessageBox.Show(ex.Message, "Google Drive"); }
    }

    private static T? FindByTag<T>(DependencyObject root, string tag) where T : FrameworkElement
    {
        int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < n; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T fe && Equals(fe.Tag, tag)) return fe;
            var deeper = FindByTag<T>(child, tag);
            if (deeper != null) return deeper;
        }
        return null;
    }

    private void StopMarquee(ListBoxItem item)
    {
        var clip = FindByTag<Border>(item, "senderclip");
        var tb = FindByTag<TextBlock>(item, "sender");
        if (clip == null || tb == null) return;
        if (tb.RenderTransform is TranslateTransform tt0 && !tt0.IsFrozen) { tt0.BeginAnimation(TranslateTransform.XProperty, null); tt0.X = 0; }
        if (clip.Child is Canvas cv) { cv.Children.Remove(tb); clip.Child = tb; }
        tb.ClearValue(FrameworkElement.WidthProperty);
        tb.TextTrimming = TextTrimming.CharacterEllipsis;
        clip.ClearValue(FrameworkElement.WidthProperty);
    }

    /// <summary>When the hover buttons would cover the sender name, the name stops where the buttons begin and the FULL name scrolls past like a ticker.</summary>
    private void StartMarquee(ListBoxItem item)
    {
        if (!item.IsMouseOver) return;
        var clip = FindByTag<Border>(item, "senderclip");
        var tb = FindByTag<TextBlock>(item, "sender");
        var actions = FindByTag<Border>(item, "actions");
        if (clip == null || tb == null || actions == null || actions.Visibility != Visibility.Visible) return;
        StopMarquee(item);
        item.UpdateLayout();
        double available = actions.TranslatePoint(new Point(0, 0), clip).X - 8;
        if (available < 24) available = 24;
        tb.TextTrimming = TextTrimming.None;
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double full = tb.DesiredSize.Width, height = tb.DesiredSize.Height;
        if (full <= available + 0.5) { tb.TextTrimming = TextTrimming.CharacterEllipsis; return; }
        if (Db.Settings.ReduceMotion)
        {
            tb.TextTrimming = TextTrimming.CharacterEllipsis;
            clip.Width = available;
            return;
        }
        // A Canvas never layout-clips its children, so the whole name is available to slide through the window.
        var tt = new TranslateTransform();
        clip.Child = null;
        tb.RenderTransform = tt;
        tb.Width = full;
        var canvas = new Canvas { Width = available, Height = height, ClipToBounds = true };
        canvas.Children.Add(tb);
        Canvas.SetLeft(tb, 0);
        clip.Child = canvas;
        clip.Width = available;
        double dist = full - available;
        double travel = Math.Max(1.2, dist / 38.0);
        var anim = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever };
        anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.Zero)));
        anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.5))));
        anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(-dist - 4, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.5 + travel))));
        anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(-dist - 4, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(0.9 + travel))));
        anim.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0, System.Windows.Media.Animation.KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.5 + travel))));
        tt.BeginAnimation(TranslateTransform.XProperty, anim);
    }

    private void UpdateTaskbarBadge(int total)
    {
        try
        {
            if (TaskbarItemInfo == null) return;
            if (total <= 0) { TaskbarItemInfo.Overlay = null; return; }
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A)), null, new Point(16, 16), 16, 16);
                var label = total > 99 ? "99+" : total.ToString();
                var ft = new FormattedText(label, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI Semibold"), total > 99 ? 13 : 18, Brushes.White, 1.0);
                dc.DrawText(ft, new Point(16 - ft.Width / 2, 16 - ft.Height / 2));
            }
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            TaskbarItemInfo.Overlay = rtb;
        }
        catch { }
    }

    private void RowHover(ListBoxItem? item, bool enter)
    {
        if (item == null || ItemsControl.ItemsControlFromItemContainer(item) != MsgList) return;
        if (Experimental.On("mail.senderMarquee"))
        {
            if (enter) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => StartMarquee(item)));
            else StopMarquee(item);
        }
        if (Db.Settings.ReduceMotion) return;
        if (Experimental.On("mail.rowTooltip") && enter && item.DataContext is CachedMessage m)
        {
            var preview = (m.Preview ?? "").Trim();
            if (preview.Length > 280) preview = preview.Substring(0, 280) + "…";
            item.ToolTip = m.Sender + "  ·  " + m.DateLocal.ToString("d MMM HH:mm") + "\n" + m.Subject + (preview.Length > 0 ? "\n\n" + preview : "");
            ToolTipService.SetInitialShowDelay(item, 600);
        }
        if (!Experimental.On("mail.rowNudge")) return;
        if (item.RenderTransform is not TranslateTransform tt || tt.IsFrozen) { tt = new TranslateTransform(); item.RenderTransform = tt; }
        tt.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(enter ? 4 : 0, TimeSpan.FromMilliseconds(130))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
        });
    }

    private void Confetti()
    {
        if (Db.Settings.ReduceMotion || Root.ActualWidth < 100) return;
        var canvas = new Canvas { IsHitTestVisible = false };
        Grid.SetRowSpan(canvas, Math.Max(1, Root.RowDefinitions.Count));
        Panel.SetZIndex(canvas, 90);
        Root.Children.Add(canvas);
        var rnd = new Random();
        double w = Root.ActualWidth, h = Root.ActualHeight;
        string[] colors = { "#FF453A", "#FF9F0A", "#30D158", "#0A84FF", "#BF5AF2", "#FF375F", "#FFD60A" };
        for (int i = 0; i < 80; i++)
        {
            var piece = new Border
            {
                Width = rnd.Next(6, 11), Height = rnd.Next(9, 15), CornerRadius = new CornerRadius(2),
                Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colors[rnd.Next(colors.Length)])),
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            var rot = new System.Windows.Media.RotateTransform(rnd.Next(360));
            var move = new TranslateTransform();
            piece.RenderTransform = new System.Windows.Media.TransformGroup { Children = { rot, move } };
            Canvas.SetLeft(piece, rnd.NextDouble() * w);
            Canvas.SetTop(piece, -24);
            canvas.Children.Add(piece);
            double dur = 1.5 + rnd.NextDouble() * 1.3;
            var begin = TimeSpan.FromMilliseconds(rnd.Next(450));
            move.BeginAnimation(TranslateTransform.YProperty, new System.Windows.Media.Animation.DoubleAnimation(0, h + 50, TimeSpan.FromSeconds(dur))
            { BeginTime = begin, EasingFunction = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn } });
            move.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(0, rnd.Next(-90, 90), TimeSpan.FromSeconds(dur)) { BeginTime = begin });
            rot.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(rot.Angle, rot.Angle + rnd.Next(-600, 600), TimeSpan.FromSeconds(dur)) { BeginTime = begin });
        }
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        t.Tick += (_, _) => { t.Stop(); Root.Children.Remove(canvas); };
        t.Start();
    }

    private string EmptyTitle()
    {
        if (!Experimental.On("mail.greeting")) return Loc.T("Geen bericht geselecteerd");
        int h = DateTime.Now.Hour;
        var part = h < 6 ? "Goedenacht" : h < 12 ? "Goedemorgen" : h < 18 ? "Goedemiddag" : "Goedenavond";
        var name = Db.Accounts.Select(a => a.DisplayName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))?.Split(' ')[0] ?? "";
        part = Loc.T(part);
        return string.IsNullOrEmpty(name) ? part : part + ", " + System.Net.WebUtility.HtmlEncode(name);
    }

    // ---- small feedback toast (bottom left; the reader is a native WebView2 window and always draws above WPF content)
    private Border? _toast;
    private TextBlock? _toastText, _toastGlyph;
    private int _toastSeq;

    public async void ShowToast(string text, string glyph = "\uE73E")
    {
        try
        {
            if (_toast == null)
            {
                _toastGlyph = UI.Glyph(glyph, 15);
                _toastGlyph.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
                _toastGlyph.Margin = new Thickness(0, 0, 9, 0);
                _toastText = new TextBlock { FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(_toastGlyph); row.Children.Add(_toastText);
                _toast = new Border
                {
                    CornerRadius = new CornerRadius(15), Padding = new Thickness(16, 10, 18, 10), Child = row,
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(18, 0, 0, 26), IsHitTestVisible = false, BorderThickness = new Thickness(1),
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = 0.28, Direction = 270 }
                };
                _toast.SetResourceReference(Border.BackgroundProperty, "Menu");
                _toast.SetResourceReference(Border.BorderBrushProperty, "Line");
                Grid.SetRowSpan(_toast, Math.Max(1, Root.RowDefinitions.Count));
                Panel.SetZIndex(_toast, 100);
                Root.Children.Add(_toast);
            }
            text = Loc.TM(text);
            _toastText!.Text = text;
            _toastGlyph!.Text = glyph;
            _toast.BeginAnimation(OpacityProperty, null);
            _toast.Opacity = 1;
            _toast.Visibility = Visibility.Visible;
            UI.FadeSlide(_toast, 14, 260);
            int seq = ++_toastSeq;
            await Task.Delay((int)(Math.Clamp(Db.Settings.ToastSeconds, 1, 10) * 1000));
            if (seq != _toastSeq || _toast == null) return;
            var fade = new System.Windows.Media.Animation.DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(320));
            fade.Completed += (_, _) => { if (seq == _toastSeq && _toast != null) _toast.Visibility = Visibility.Collapsed; };
            _toast.BeginAnimation(OpacityProperty, fade);
        }
        catch (Exception ex) { App.LogCrash("Toast", ex); }
    }

    private void InitSectionButtons()
    {
        Loc.LanguageChanged += () =>
        {
            try
            {
                OnThemeChanged();
                if (_trayIcon?.ContextMenuStrip != null)
                    foreach (System.Windows.Forms.ToolStripItem it in _trayIcon.ContextMenuStrip.Items) it.Text = Loc.T(it.Text);
            }
            catch { }
        };

        // hover / appear effects on message rows (switchable under Experimenteel)
        EventManager.RegisterClassHandler(typeof(ListBoxItem), UIElement.MouseEnterEvent, new MouseEventHandler((s, _) => RowHover(s as ListBoxItem, true)));
        EventManager.RegisterClassHandler(typeof(ListBoxItem), UIElement.MouseLeaveEvent, new MouseEventHandler((s, _) => RowHover(s as ListBoxItem, false)));
        EventManager.RegisterClassHandler(typeof(ListBoxItem), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is ListBoxItem it && Experimental.On("mail.rowFadeIn") && ItemsControl.ItemsControlFromItemContainer(it) == MsgList && !Db.Settings.ReduceMotion)
                it.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)));
        }));
        MsgList.SelectionChanged += (_, _) =>
        {
            if (Experimental.On("mail.headerSlide") && HeaderCard.Visibility == Visibility.Visible) UI.FadeSlide(HeaderCard, 8, 220);
        };
        void Toast(Button b, string text, string glyph) => b.Click += (_, _) => { if (Experimental.On("mail.actionToasts")) ShowToast(text, glyph); };
        Toast(BtnArchive, "Gearchiveerd", "\uE7B8");
        Toast(BtnDelete, "Verwijderd", "\uE74D");
        Toast(BtnFlag, "Vlag gewijzigd", "\uE7C1");
        Toast(BtnRead, "Gelezen/ongelezen gewijzigd", "\uE715");

        // type anywhere in the main window to start searching
        PreviewTextInput += (_, ev) =>
        {
            if (!Experimental.On("mail.typeToSearch") || string.IsNullOrEmpty(ev.Text) || !char.IsLetterOrDigit(ev.Text[0])) return;
            if (Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase or PasswordBox or ComboBox) return;
            if (OwnedWindows.Count > 0) return;
            SearchBox.Focus();
            SearchBox.Text = ev.Text;
            SearchBox.CaretIndex = SearchBox.Text.Length;
            ev.Handled = true;
        };

        // drop files anywhere on the window -> new message with those attachments
        AllowDrop = true;
        PreviewDragOver += (_, e) =>
        {
            if (!Experimental.On("app.dropFilesCompose") || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        };
        PreviewDrop += (_, e) =>
        {
            if (!Experimental.On("app.dropFilesCompose") || e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
            var paths = files.Where(File.Exists).ToList();
            if (paths.Count == 0) return;
            e.Handled = true;
            AttachToNewMail(paths);
            ShowToast(paths.Count == 1 ? "Bijlage toegevoegd aan nieuw bericht" : paths.Count + " bijlagen toegevoegd aan nieuw bericht", "\uE723");
        };
        SmoothScroll.Attach(MsgList);
        SmoothScroll.Attach(FolderTree);
        BtnPhotos.Content = UI.IconLabel("\uEB9F", "Foto's");
        BtnDrive.Content = UI.IconLabel("\uE753", "Drive");
        BtnPhotos.ToolTip = "Foto's (iCloud en Google) - Ctrl+Shift+P";
        BtnDrive.ToolTip = "Google Drive verbinden en bladeren";
    }

    private void ToggleTheme() => App.SetTheme(App.IsDark ? "Licht" : "Donker");

    private void ToggleSidebar()
    {
        double from = ColSide.ActualWidth;
        double to;
        if (!_sideHidden) { _sideSaved = from > 0 ? from : _sideSaved; to = 0; _sideHidden = true; }
        else { to = Math.Max(180, _sideSaved); _sideHidden = false; }
        ColSide.MinWidth = 0;
        if (Db.Settings.ReduceMotion || !Experimental.On("app.sidebarAnim"))
        {
            ColSide.Width = new GridLength(to);
            if (to > 0) ColSide.MinWidth = 180;
            return;
        }
        var anim = new GridLengthAnimation
        {
            From = new GridLength(from), To = new GridLength(to),
            Duration = TimeSpan.FromMilliseconds(240),
            Easing = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut },
            FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop
        };
        anim.Completed += (_, _) =>
        {
            ColSide.Width = new GridLength(to);
            if (to > 0) ColSide.MinWidth = 180;
        };
        ColSide.BeginAnimation(ColumnDefinition.WidthProperty, anim);
    }

    private void AdjustZoom(double delta, bool reset = false)
    {
        var z = reset ? 1.0 : Math.Clamp(Math.Round(Db.Settings.ReaderZoom + delta, 2), 0.6, 2.5);
        Db.Settings.ReaderZoom = z;
        Db.Save();
        if (_webViewReady) ReaderView.ZoomFactor = z;
        if (_tabReaderReady && _tabReader != null) _tabReader.ZoomFactor = z;
    }

    private async void MarkAllReadCurrent()
    {
        var f = _currentFolder;
        if (f == null || f.IsSmart || f.IsAccount) return;
        var acc = Db.Accounts.FirstOrDefault(a => a.Id == f.AccountId);
        if (acc == null) return;
        try
        {
            Cache.MarkAllRead(acc.Id, f.FolderName);
            LoadFolderFromCache();
            UpdateBadges();
            ShowToast("Alles als gelezen gemarkeerd");
            await _mail.MarkAllReadAsync(acc, f.FolderName);
        }
        catch (Exception ex) { await HandleSyncExceptionAsync(ex); }
    }

    private void ReopenClosedTab()
    {
        while (_closedTabs.Count > 0)
        {
            var m = _closedTabs.Pop();
            OpenMessageTab(m);
            return;
        }
    }

    private void ShowShortcuts()
    {
        try
        {
            var win = new ShortcutsWindow();
            UI.SetSafeOwner(win, this);
            win.Show();
        }
        catch (Exception ex) { App.LogCrash("Shortcuts", ex); }
    }

    private void SelectTabIndex(int i)
    {
        if (i >= 0 && i < _btabs.Count) _tabStrip.SelectedItem = _btabs[i];
    }

    /// <summary>Extra shortcuts. Returns true when the key was handled (or must not reach the default handler).</summary>
    private bool HandleExtraKeys(KeyEventArgs e)
    {
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        bool alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        bool typing = Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is PasswordBox;
        var k = e.Key;

        bool Done() { e.Handled = true; return true; }

        if (k == Key.F1 || (ctrl && (k == Key.OemQuestion || k == Key.Oem2))) { ShowShortcuts(); return Done(); }
        if (ctrl && shift && k == Key.D) { ToggleTheme(); return Done(); }
        if (ctrl && shift && k == Key.G) { CycleGlass(); return Done(); }
        if (ctrl && shift && k == Key.P) { OpenPhotos(); return Done(); }
        if (ctrl && !shift && k >= Key.D1 && k <= Key.D9) { SelectTabIndex(k - Key.D1); return Done(); }
        if (ctrl && !shift && k == Key.B) { ToggleSidebar(); return Done(); }
        if (ctrl && !shift && (k == Key.OemPlus || k == Key.Add)) { AdjustZoom(0.1); return Done(); }
        if (ctrl && !shift && (k == Key.OemMinus || k == Key.Subtract)) { AdjustZoom(-0.1); return Done(); }
        if (ctrl && !shift && (k == Key.D0 || k == Key.NumPad0)) { AdjustZoom(0, true); return Done(); }
        if (ctrl && shift && k == Key.T) { ReopenClosedTab(); return Done(); }
        if (ctrl && (k == Key.PageDown || k == Key.PageUp)) { CycleTab(k == Key.PageDown ? 1 : -1); return Done(); }
        if (ctrl && shift && k == Key.A) { MarkAllReadCurrent(); return Done(); }
        if (ctrl && !shift && k == Key.S) { SaveEml(); return Done(); }
        if (ctrl && !shift && k == Key.P) { PrintMessage(); return Done(); }
        if (ctrl && !shift && k == Key.L) { SearchBox.Focus(); SearchBox.SelectAll(); return Done(); }

        if (!ctrl && !alt && !shift && !typing)
        {
            switch (k)
            {
                case Key.R: OpenCompose("reply"); return Done();
                case Key.A: OpenCompose("replyall"); return Done();
                case Key.F: OpenCompose("forward"); return Done();
                case Key.E: BtnArchive_Click(this, new RoutedEventArgs()); return Done();
                case Key.U: BtnRead_Click(this, new RoutedEventArgs()); return Done();
                case Key.S: BtnFlag_Click(this, new RoutedEventArgs()); return Done();
                case Key.Oem2: SearchBox.Focus(); SearchBox.SelectAll(); return Done();
                case Key.Return: if (_msgTab == null && MsgList.SelectedItem is CachedMessage m) { OpenMessageTab(m); return Done(); } break;
                case Key.D1: SelectQuickFilter("Alle"); return Done();
                case Key.D2: SelectQuickFilter("Ongelezen"); return Done();
                case Key.D3: SelectQuickFilter("Vlag"); return Done();
                case Key.D4: SelectQuickFilter("Bijlage"); return Done();
            }
        }
        return false;
    }
}

/// <summary>Animates a GridLength (pixel) value, e.g. to slide the sidebar open and closed.</summary>
public class GridLengthAnimation : System.Windows.Media.Animation.AnimationTimeline
{
    public override Type TargetPropertyType => typeof(GridLength);
    public GridLength From { get; set; }
    public GridLength To { get; set; }
    public System.Windows.Media.Animation.IEasingFunction? Easing { get; set; }

    protected override Freezable CreateInstanceCore() => new GridLengthAnimation();

    public override object GetCurrentValue(object defaultOriginValue, object defaultDestinationValue, System.Windows.Media.Animation.AnimationClock animationClock)
    {
        double t = animationClock.CurrentProgress ?? 0;
        if (Easing != null) t = Easing.Ease(t);
        return new GridLength(Math.Max(0, From.Value + (To.Value - From.Value) * t), GridUnitType.Pixel);
    }
}
