using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SleekMail;

public class WidgetWindow : Window
{
    private readonly MainWindow _main;
    private readonly TextBlock _count = new() { FontSize = 34, FontWeight = FontWeights.Bold, Foreground = (Brush)Application.Current.Resources["Accent"] };
    private readonly TextBlock _label = new() { Opacity = 0.7, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8, 0, 0, 6) };
    private readonly StackPanel _items = new() { Margin = new Thickness(0, 8, 0, 0) };
    private bool _force;

    public bool IsAlive { get; private set; } = true;

    public WidgetWindow(MainWindow main)
    {
        _main = main;
        Title = "SleekMail Widget";
        Width = 280;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Db.Settings.WidgetLeft;
        Top = Db.Settings.WidgetTop;
        Foreground = (Brush)Application.Current.Resources["Fg"];
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = Brushes.Transparent;
        Loaded += (_, _) => { UI.ApplyMica(this, Db.Settings.UseMica); UI.FadeSlide((UIElement)Content, 8, 260); };

        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(_count);
        head.Children.Add(_label);
        var root = new StackPanel { Margin = new Thickness(14) };
        root.Children.Add(head);
        root.Children.Add(_items);
        Content = new Border { Background = (Brush)Application.Current.Resources["Bg"], Child = root, BorderBrush = (Brush)Application.Current.Resources["Line"], BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16) };

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2) { _main.RestoreWindow(); return; }
            try { DragMove(); } catch { }
            Db.Settings.WidgetLeft = Left;
            Db.Settings.WidgetTop = Top;
            Db.Save();
        };
        Closing += OnClosing;
        Closed += (_, _) => IsAlive = false;
        AutomationProperties_SetName();
    }

    private void AutomationProperties_SetName() =>
        System.Windows.Automation.AutomationProperties.SetName(this, "SleekMail widget met ongelezen berichten");

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_force) { e.Cancel = true; Hide(); }
    }

    public void ForceClose()
    {
        _force = true;
        Close();
    }

    public void RefreshData()
    {
        try
        {
            int total = Cache.CountSmart("SMART_INBOX", null);
            _count.Text = total.ToString();
            _label.Text = total == 1 ? "ongelezen bericht" : "ongelezen berichten";
            _items.Children.Clear();
            var latest = Cache.GetSmart("SMART_INBOX", null, 80).Where(m => m.Unread).Take(4).ToList();
            foreach (var m in latest)
            {
                var sp = new StackPanel { Margin = new Thickness(0, 4, 0, 4), Cursor = Cursors.Hand };
                sp.Children.Add(new TextBlock { Text = m.Sender, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                sp.Children.Add(new TextBlock { Text = m.Subject, Opacity = 0.75, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
                sp.MouseLeftButtonUp += (_, _) => _main.RestoreWindow();
                _items.Children.Add(sp);
            }
            if (latest.Count == 0)
                _items.Children.Add(new TextBlock { Text = "Geen ongelezen berichten", Opacity = 0.6, Margin = new Thickness(0, 6, 0, 0) });
        }
        catch (Exception ex) { App.LogCrash("Widget.Refresh", ex); }
    }
}
