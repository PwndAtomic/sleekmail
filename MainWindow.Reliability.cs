using System.Net;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;

namespace SleekMail;

public partial class MainWindow
{
    private void UpdateReaderActions()
    {
        bool selected = _selectedMsg != null;
        bool loaded = selected && _selectedMime != null;
        BtnReply.IsEnabled = BtnReplyAll.IsEnabled = BtnForward.IsEnabled = BtnAttach.IsEnabled = loaded;
        BtnArchive.IsEnabled = BtnDelete.IsEnabled = BtnMove.IsEnabled = BtnRead.IsEnabled = BtnFlag.IsEnabled = selected;
    }

    private static void ShowReaderStatus(WebView2? view, string text)
    {
        if (view?.CoreWebView2 == null) return;
        var fg = App.IsDark ? "#E9EBEF" : "#20262E";
        view.CoreWebView2.NavigateToString("<html><body style='font:14px Segoe UI;color:" + fg +
            ";margin:32px'>" + WebUtility.HtmlEncode(Loc.T(text)) + "</body></html>");
    }

    private void ShowScheduled()
    {
        var win = new Window
        {
            Title = Loc.T("Geplande berichten"), Width = 680, Height = 470, MinWidth = 460, MinHeight = 330,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (System.Windows.Media.Brush)FindResource("Bg"),
            Foreground = (System.Windows.Media.Brush)FindResource("Fg")
        };
        UI.SetSafeOwner(win, this);
        var root = new DockPanel { Margin = new Thickness(20) };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(actions, Dock.Top);
        root.Children.Add(actions);
        var list = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        ScheduledMail? Selected() => (list.SelectedItem as ListBoxItem)?.Tag as ScheduledMail;
        void Refresh()
        {
            list.Items.Clear();
            foreach (var m in Db.Scheduled.OrderBy(s => s.SendAtUtc))
            {
                var status = m.Status switch { "Pending" => "Gepland", "Sending" => "Verzending onzeker / bezig", _ => "Aandacht vereist" };
                var account = Db.Accounts.FirstOrDefault(a => a.Id == m.AccountId)?.Email ?? "Account ontbreekt";
                var row = new StackPanel { Margin = new Thickness(6) };
                row.Children.Add(new TextBlock { Text = string.IsNullOrEmpty(m.Subject) ? "(Geen onderwerp)" : m.Subject, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                row.Children.Add(new TextBlock { Text = $"{m.SendAtUtc.ToLocalTime():g} · {account} · {Loc.T(status)}", TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrWhiteSpace(m.LastError)) row.Children.Add(new TextBlock { Text = m.LastError, TextWrapping = TextWrapping.Wrap });
                list.Items.Add(new ListBoxItem { Tag = m, Content = row });
            }
        }
        void Add(string label, Action action)
        {
            var b = new Button { Content = Loc.T(label), Style = (Style)FindResource("ToolBtn"), Margin = new Thickness(0,0,8,0) };
            b.Click += (_, _) => { try { action(); } catch (Exception ex) { MessageBox.Show(win, ex.Message, "SleekMail"); } Refresh(); };
            actions.Children.Add(b);
        }
        Add("Vernieuwen", () => {});
        Add("Annuleren", () =>
        {
            var m = Selected(); if (m == null || _processingScheduled) return;
            if (MessageBox.Show(win, "Dit geplande bericht uit de wachtrij verwijderen?", "SleekMail", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Db.Scheduled.Remove(m);
            try { Db.SaveOrThrow(); } catch { Db.Scheduled.Add(m); throw; }
            ScheduledStore.Delete(m);
        });
        Add("Uitstellen", () =>
        {
            var m = Selected(); if (m == null || _processingScheduled || m.Status != "Pending") return;
            var input = UI.Prompt(win, "Verzenden plannen", "Over hoeveel minuten verzenden?", "60");
            if (!int.TryParse(input, out int minutes) || minutes < 1 || minutes > 525600) return;
            var old = m.SendAtUtc; m.SendAtUtc = DateTime.UtcNow.AddMinutes(minutes);
            try { Db.SaveOrThrow(); } catch { m.SendAtUtc = old; throw; }
        });
        Add("Opnieuw proberen", () =>
        {
            var m = Selected(); if (m == null || _processingScheduled || m.Status == "Pending") return;
            if (MessageBox.Show(win, "Controleer eerst Verzonden. De vorige poging kan al bezorgd zijn. Toch opnieuw proberen?", "SleekMail", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            var old = (m.Status, m.SendAtUtc, m.LastError);
            m.Status = "Pending"; m.SendAtUtc = DateTime.UtcNow; m.LastError = "";
            try { Db.SaveOrThrow(); } catch { (m.Status, m.SendAtUtc, m.LastError) = old; throw; }
        });
        root.Children.Add(list);
        win.Content = root;
        Refresh();
        win.ShowDialog();
    }
}
