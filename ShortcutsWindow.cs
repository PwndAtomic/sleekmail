using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SleekMail;

public class ShortcutsWindow : Window
{
    private static readonly (string Section, (string Keys, string Text)[] Items)[] Groups =
    {
        ("Berichten", new[]
        {
            ("Ctrl N", "Nieuw bericht"), ("R", "Beantwoorden"), ("A", "Allen beantwoorden"), ("F", "Doorsturen"),
            ("E", "Archiveren"), ("Del", "Verwijderen"), ("U", "Gelezen / ongelezen"), ("S", "Vlag"),
            ("J / K", "Volgend / vorig bericht"), ("Enter", "Bericht in nieuw tabblad"), ("Ctrl Shift A", "Alles als gelezen"),
            ("Ctrl S", "Opslaan als .eml"), ("Ctrl P", "Afdrukken")
        }),
        ("Zoeken en filters", new[]
        {
            ("/  of  Ctrl F", "Zoeken"), ("Esc", "Zoekveld wissen"), ("1 2 3 4", "Alle / Ongelezen / Vlag / Bijlage"),
            ("Ctrl K", "Commandopalet"), ("F5", "Vernieuwen")
        }),
        ("Tabbladen", new[]
        {
            ("Ctrl T", "Nieuw tabblad"), ("Ctrl W", "Tabblad sluiten"), ("Ctrl Shift T", "Gesloten tabblad terug"),
            ("Ctrl Tab / PgDn", "Volgend tabblad"), ("Ctrl 1 - 9", "Ga naar tabblad"), ("Ctrl O", "Open in tabblad")
        }),
        ("Weergave", new[]
        {
            ("Ctrl Shift D", "Donker / licht"), ("Ctrl Shift G", "Glas uit / getint / helder"), ("Ctrl Shift P", "Foto's openen"), ("Ctrl B", "Zijbalk tonen / verbergen"), ("Ctrl +  /  Ctrl -", "In- / uitzoomen"),
            ("Ctrl 0", "Zoom herstellen"), ("Ctrl ,", "Instellingen"), ("F1", "Deze lijst")
        }),
        ("Foto's", new[]
        {
            ("Klik", "Foto openen"), ("Dubbelklik", "Selecteren"), ("Ctrl / Shift klik", "Meerdere selecteren"), ("← →", "Vorige / volgende foto"), ("F", "Favoriet"), ("Spatie", "Diavoorstelling / video"),
            ("R", "Draaien"), ("I", "Info"), ("Ctrl A", "Alles selecteren"), ("Esc", "Sluiten")
        })
    };

    public ShortcutsWindow()
    {
        Title = "Sneltoetsen";
        Width = 680;
        Height = 500;
        MinWidth = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = false;
        Foreground = (Brush)Application.Current.Resources["Fg"];
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = Brushes.Transparent;
        Loaded += (_, _) => { UI.ApplyMica(this, Db.Settings.UseMica); if (Content is UIElement ui) UI.FadeIn(ui, 160); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape || e.Key == Key.F1) { e.Handled = true; Close(); } };

        var left = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        var right = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
        int n = 0;
        foreach (var (section, items) in Groups)
        {
            var target = n++ % 2 == 0 ? left : right;
            target.Children.Add(new TextBlock
            {
                Text = section.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)Application.Current.Resources["Muted"], Margin = new Thickness(2, 14, 0, 6)
            });
            foreach (var (keys, text) in items)
            {
                var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
                var keyBox = new Border
                {
                    CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 2, 8, 2),
                    Background = (Brush)Application.Current.Resources["Chip"], Child = new TextBlock { Text = keys, FontSize = 12, FontWeight = FontWeights.Medium }
                };
                Grid.SetColumn(keyBox, 1);
                row.Children.Add(keyBox);
                target.Children.Add(row);
            }
        }
        var cols = new Grid { Margin = new Thickness(26, 10, 26, 20) };
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(right, 1);
        cols.Children.Add(left); cols.Children.Add(right);
        var head = new TextBlock { Text = "Sneltoetsen", FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(26, 22, 26, 0) };
        var root = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);
        root.Children.Add(new ScrollViewer { Content = cols, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = new Border { Background = (Brush)Application.Current.Resources["Bg"], Child = root };
    }
}
