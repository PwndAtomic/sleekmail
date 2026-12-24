using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SleekMail;

public record PaletteAction(string Title, string Glyph, Action Run);

public class CommandPalette : Window
{
    private readonly List<PaletteAction> _all;
    private readonly TextBox _box = new() { Height = 36, FontSize = 15, Padding = new Thickness(36, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly ListBox _list = new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0), MaxHeight = 330, Margin = new Thickness(0, 8, 0, 0) };
    private bool _closing;

    public CommandPalette(List<PaletteAction> actions)
    {
        _all = actions;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Width = 560;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Foreground = (Brush)Application.Current.Resources["Fg"];
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = Brushes.Transparent;
        Loaded += (_, _) =>
        {
            UI.ApplyMica(this, Db.Settings.UseMica);
            Top = Math.Max(40, SystemParameters.WorkArea.Height * 0.18);
            UI.FadeIn((UIElement)Content, 160);
            _box.Focus();
        };
        Deactivated += (_, _) => CloseSafe();

        _list.ItemTemplate = BuildTemplate();
        AutomationProperties_Name();

        var searchGrid = new Grid();
        searchGrid.Children.Add(_box);
        var icon = UI.Glyph("\uE721", 14);
        icon.Margin = new Thickness(12, 0, 0, 0);
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        icon.Foreground = (Brush)Application.Current.Resources["Muted"];
        icon.IsHitTestVisible = false;
        searchGrid.Children.Add(icon);

        var root = new StackPanel { Margin = new Thickness(12) };
        root.Children.Add(searchGrid);
        root.Children.Add(_list);
        Content = new Border { Background = (Brush)Application.Current.Resources["Bg"], Child = root };

        _box.TextChanged += (_, _) => Filter();
        _box.PreviewKeyDown += OnBoxKey;
        _list.MouseDoubleClick += (_, _) => RunSelected();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; CloseSafe(); } };
        Filter();
    }

    private void AutomationProperties_Name() =>
        System.Windows.Automation.AutomationProperties.SetName(_box, "Commandopalet zoeken");

    private static DataTemplate BuildTemplate()
    {
        var tpl = new DataTemplate(typeof(PaletteAction));
        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        var icon = new FrameworkElementFactory(typeof(TextBlock));
        icon.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Glyph"));
        icon.SetValue(TextBlock.FontFamilyProperty, new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"));
        icon.SetValue(TextBlock.WidthProperty, 26.0);
        icon.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        var title = new FrameworkElementFactory(typeof(TextBlock));
        title.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Title"));
        title.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
        row.AppendChild(icon);
        row.AppendChild(title);
        tpl.VisualTree = row;
        return tpl;
    }

    private void Filter()
    {
        var q = _box.Text.Trim();
        var items = string.IsNullOrEmpty(q) ? _all.Take(12).ToList() : _all.Where(a => a.Title.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(12).ToList();
        _list.ItemsSource = items;
        if (items.Count > 0) _list.SelectedIndex = 0;
    }

    private void OnBoxKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down) { Move(1); e.Handled = true; }
        else if (e.Key == Key.Up) { Move(-1); e.Handled = true; }
        else if (e.Key == Key.Enter) { RunSelected(); e.Handled = true; }
    }

    private void Move(int delta)
    {
        int n = _list.Items.Count;
        if (n == 0) return;
        _list.SelectedIndex = (Math.Max(0, _list.SelectedIndex) + delta + n) % n;
        _list.ScrollIntoView(_list.SelectedItem);
    }

    private void RunSelected()
    {
        if (_list.SelectedItem is not PaletteAction a) return;
        CloseSafe();
        try { a.Run(); } catch (Exception ex) { App.LogCrash("Palette run", ex); }
    }

    private void CloseSafe()
    {
        if (_closing) return;
        _closing = true;
        try { Close(); } catch { }
    }
}
