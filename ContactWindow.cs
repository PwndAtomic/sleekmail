using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MimeKit;

namespace SleekMail;

public class ContactWindow : Window
{
    public ContactWindow(CachedMessage msg, MimeMessage? mime, Action<string> newMessage, Action<string> searchMails, Action senderBlocked)
    {
        Title = "Contactkaart";
        Width = 440;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Foreground = (Brush)Application.Current.Resources["Fg"];
        Background = Brushes.Transparent;
        Loaded += (_, _) => UI.ApplyMica(this, Db.Settings.UseMica);

        string address = msg.SenderEmail;
        string domain = address.Contains('@') ? address.Substring(address.IndexOf('@') + 1) : "";
        string replyTo = mime?.ReplyTo.Mailboxes.FirstOrDefault()?.Address ?? "";
        string recipients = mime == null ? "" : string.Join(", ", mime.To.Mailboxes.Concat(mime.Cc.Mailboxes).Select(m => string.IsNullOrWhiteSpace(m.Name) ? m.Address : m.Name + " <" + m.Address + ">"));

        var root = new StackPanel { Margin = new Thickness(20) };

        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        head.Children.Add(new Border
        {
            Width = 56, Height = 56, CornerRadius = new CornerRadius(28),
            Background = (Brush)Application.Current.Resources["Accent"],
            Child = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(msg.Sender) ? "?" : msg.Sender.Trim()[0].ToString().ToUpperInvariant(),
                FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        });
        var names = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(new TextBlock { Text = msg.Sender, FontSize = 18, FontWeight = FontWeights.SemiBold });
        names.Children.Add(new TextBlock { Text = address, Opacity = 0.7 });
        head.Children.Add(names);
        root.Children.Add(head);

        root.Children.Add(Info("Naam", msg.Sender));
        root.Children.Add(Info("E-mailadres", address));
        root.Children.Add(Info("Domein", domain));
        root.Children.Add(Info("Antwoorden naar", replyTo));
        root.Children.Add(Info("Ontvangers", recipients));
        root.Children.Add(Info("Datum", msg.DateLocal.ToString("dd/MM/yyyy HH:mm")));

        var buttons = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(Btn("Nieuw bericht", true, () => { Close(); newMessage(address); }));
        buttons.Children.Add(Btn("Zoek e-mails", false, () => { Close(); searchMails(address); }));
        buttons.Children.Add(Btn("Adres kopi\u00EBren", false, () =>
        {
            try { Clipboard.SetText(address); } catch (Exception ex) { App.LogCrash("Clipboard", ex); }
        }));
        buttons.Children.Add(Btn("Contact opslaan", false, () =>
        {
            Db.AddContact(msg.Sender, address);
            Db.Save();
            MessageBox.Show("Contact opgeslagen voor automatisch aanvullen.", "SleekMail");
        }));
        var block = Btn("Afzender blokkeren", false, () =>
        {
            if (string.IsNullOrWhiteSpace(address)) return;
            if (MessageBox.Show("Alle toekomstige berichten van " + address + " automatisch verwijderen?", "Afzender blokkeren", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            Db.Rules.Add(new MailRule
            {
                Name = "Blokkeer " + address,
                AccountId = msg.AccountId,
                Field = "Sender",
                ContainsText = address,
                Action = "Delete"
            });
            Db.Save();
            Close();
            senderBlocked();
        });
        block.Foreground = (Brush)Application.Current.Resources["Danger"];
        buttons.Children.Add(block);
        root.Children.Add(buttons);

        Content = new Border { Background = (Brush)Application.Current.Resources["Bg"], Child = root };
    }

    private static UIElement Info(string label, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new Border();
        var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.Children.Add(new TextBlock { Text = label, Opacity = 0.65 });
        var v = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(v, 1);
        g.Children.Add(v);
        return g;
    }

    private static Button Btn(string text, bool accent, Action click)
    {
        var b = new Button
        {
            Content = text,
            Style = (Style)Application.Current.Resources[accent ? "AccentBtn" : "ToolBtn"],
            Margin = new Thickness(0, 0, 6, 6),
            Background = accent ? null : (Brush)Application.Current.Resources["Field"]
        };
        b.Click += (_, _) => click();
        return b;
    }
}
