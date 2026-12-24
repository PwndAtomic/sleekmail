using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace SleekMail;

public class AddAccountWindow : Window
{
    private readonly MailService _mail;
    private readonly ComboBox _providerBox = new();
    private readonly TextBox _nameBox = new() { MinHeight = 26 };
    private readonly TextBox _emailBox = new() { MinHeight = 26 };
    private readonly TextBox _loginBox = new() { MinHeight = 26 };
    private readonly PasswordBox _pwdBox = new() { MinHeight = 26 };
    private readonly TextBox _imapHost = new() { MinHeight = 26 };
    private readonly TextBox _imapPort = new() { Text = "993", MinHeight = 26 };
    private readonly ComboBox _imapSec = new();
    private readonly TextBox _smtpHost = new() { MinHeight = 26 };
    private readonly TextBox _smtpPort = new() { Text = "587", MinHeight = 26 };
    private readonly ComboBox _smtpSec = new();
    private readonly TextBox _oaAuth = new() { MinHeight = 26 };
    private readonly TextBox _oaToken = new() { MinHeight = 26 };
    private readonly TextBox _oaClient = new() { MinHeight = 26 };
    private readonly TextBox _oaScope = new() { MinHeight = 26 };
    private readonly TextBlock _hint = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.85, Margin = new Thickness(0, 8, 0, 4) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Foreground = (Brush)Application.Current.Resources["Warn"] };
    private readonly Button _appleBtn = new() { Content = "Open account.apple.com", Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Button _saveBtn = new() { Content = "Verbinding testen en opslaan", Margin = new Thickness(0, 14, 0, 0) };
    private readonly StackPanel _loginPanel = new();
    private readonly StackPanel _pwdPanel = new();
    private readonly StackPanel _oauthPanel = new();

    public AccountInfo? CreatedAccount { get; private set; }

    public AddAccountWindow(MailService mail)
    {
        _mail = mail;
        Title = "Account toevoegen - SleekMail";
        Width = 500;
        Height = 700;
        Foreground = (Brush)Application.Current.Resources["Fg"];
        Background = Brushes.Transparent;
        Loaded += (_, _) => UI.ApplyMica(this, Db.Settings.UseMica);

        foreach (var s in new[] { "SSL/TLS", "STARTTLS" }) { _imapSec.Items.Add(s); _smtpSec.Items.Add(s); }
        _imapSec.SelectedIndex = 0;
        _smtpSec.SelectedIndex = 1;

        _providerBox.Items.Add("iCloud (app-specifiek wachtwoord)");
        _providerBox.Items.Add("Gmail (app-wachtwoord)");
        _providerBox.Items.Add("Gmail (Google OAuth)");
        _providerBox.Items.Add("Outlook / Microsoft 365 / UAntwerpen (OAuth)");
        _providerBox.Items.Add("Yahoo (app-wachtwoord)");
        _providerBox.Items.Add("Eigen IMAP / SMTP");
        _providerBox.Items.Add("iCloud (Apple-autorisatie, optioneel)");
        AutomationProperties.SetName(_providerBox, "Provider");
        _providerBox.SelectionChanged += (_, _) => ApplyPreset();

        _appleBtn.Style = (Style)Application.Current.Resources["ToolBtn"];
        _appleBtn.Click += (_, _) => Process.Start(new ProcessStartInfo("https://account.apple.com") { UseShellExecute = true });
        _saveBtn.Style = (Style)Application.Current.Resources["AccentBtn"];
        _saveBtn.Click += async (_, _) => await SaveAsync();

        var sp = new StackPanel { Margin = new Thickness(18) };
        sp.Children.Add(Lbl("Provider"));
        sp.Children.Add(_providerBox);
        sp.Children.Add(_hint);
        sp.Children.Add(_appleBtn);
        sp.Children.Add(Lbl("Weergavenaam"));
        sp.Children.Add(_nameBox);
        sp.Children.Add(Lbl("E-mailadres"));
        sp.Children.Add(_emailBox);

        _loginPanel.Children.Add(Lbl("Aanmeldnaam / UPN (bv. s0123456@ad.ua.ac.be voor UAntwerpen)"));
        _loginPanel.Children.Add(_loginBox);
        sp.Children.Add(_loginPanel);

        _pwdPanel.Children.Add(Lbl("Wachtwoord / app-specifiek wachtwoord"));
        _pwdPanel.Children.Add(_pwdBox);
        sp.Children.Add(_pwdPanel);

        sp.Children.Add(Lbl("IMAP-server, poort en beveiliging"));
        sp.Children.Add(Triple(_imapHost, _imapPort, _imapSec));
        sp.Children.Add(Lbl("SMTP-server, poort en beveiliging"));
        sp.Children.Add(Triple(_smtpHost, _smtpPort, _smtpSec));

        _oauthPanel.Children.Add(Lbl("OAuth autorisatie-URL (door u in te vullen)"));
        _oauthPanel.Children.Add(_oaAuth);
        _oauthPanel.Children.Add(Lbl("OAuth token-URL"));
        _oauthPanel.Children.Add(_oaToken);
        _oauthPanel.Children.Add(Lbl("Client ID"));
        _oauthPanel.Children.Add(_oaClient);
        _oauthPanel.Children.Add(Lbl("Scope"));
        _oauthPanel.Children.Add(_oaScope);
        sp.Children.Add(_oauthPanel);

        sp.Children.Add(_saveBtn);
        sp.Children.Add(_status);

        Content = new ScrollViewer { Content = sp, Background = (Brush)Application.Current.Resources["Bg"], VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _providerBox.SelectedIndex = 0;
        ApplyPreset();
    }

    private static TextBlock Lbl(string t) => new() { Text = t, Margin = new Thickness(0, 8, 0, 2), Opacity = 0.8, TextWrapping = TextWrapping.Wrap };

    private static Grid Triple(UIElement a, UIElement b, UIElement c)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
        Grid.SetColumn(a, 0);
        Grid.SetColumn(b, 2);
        Grid.SetColumn(c, 4);
        g.Children.Add(a);
        g.Children.Add(b);
        g.Children.Add(c);
        return g;
    }

    private void SetServers(string ih, int ip, int isec, string sh, int sp, int ssec)
    {
        _imapHost.Text = ih; _imapPort.Text = ip.ToString(); _imapSec.SelectedIndex = isec;
        _smtpHost.Text = sh; _smtpPort.Text = sp.ToString(); _smtpSec.SelectedIndex = ssec;
    }

    private void ApplyPreset()
    {
        int idx = _providerBox.SelectedIndex;
        _appleBtn.Visibility = idx == 0 || idx == 6 ? Visibility.Visible : Visibility.Collapsed;
        _oauthPanel.Visibility = idx == 6 ? Visibility.Visible : Visibility.Collapsed;
        _loginPanel.Visibility = idx == 3 ? Visibility.Visible : Visibility.Collapsed;
        _pwdPanel.Visibility = idx == 2 || idx == 3 || idx == 6 ? Visibility.Collapsed : Visibility.Visible;

        switch (idx)
        {
            case 0:
                SetServers("imap.mail.me.com", 993, 0, "smtp.mail.me.com", 587, 1);
                _hint.Text = "Apple accepteert de 6-cijferige 2FA-code niet in apps van derden. Maak een app-specifiek wachtwoord aan op account.apple.com (Aanmelden en beveiliging > App-specifieke wachtwoorden).";
                break;
            case 1:
                SetServers("imap.gmail.com", 993, 0, "smtp.gmail.com", 465, 0);
                _hint.Text = "Gebruik een Google-app-wachtwoord (vereist 2-stapsverificatie).";
                break;
            case 2:
                SetServers("imap.gmail.com", 993, 0, "smtp.gmail.com", 465, 0);
                _hint.Text = "Uw browser opent voor Google-aanmelding (PKCE). Vul eerst de Google Client ID in via Instellingen > Algemeen.";
                break;
            case 3:
                SetServers("outlook.office365.com", 993, 0, "smtp.office365.com", 587, 1);
                _hint.Text = "Vul eerst de Azure Client ID en tenant in via Instellingen > Algemeen. Voor UAntwerpen: e-mailadres hierboven, en uw UPN (bv. s0123456@ad.ua.ac.be) als aanmeldnaam. MFA gebeurt in de browser.";
                break;
            case 4:
                SetServers("imap.mail.yahoo.com", 993, 0, "smtp.mail.yahoo.com", 465, 0);
                _hint.Text = "Gebruik een Yahoo-app-wachtwoord (Accountbeveiliging > App-wachtwoord genereren).";
                break;
            case 6:
                SetServers("imap.mail.me.com", 993, 0, "smtp.mail.me.com", 587, 1);
                _hint.Text = "Apple biedt dit alleen aan goedgekeurde ontwikkelaars (pilot). Vul de eindpunten en het client ID zelf in; SleekMail verzint geen eindpunten.";
                break;
            default:
                _hint.Text = "Vul uw IMAP- en SMTP-gegevens in.";
                break;
        }
    }

    private async Task SaveAsync()
    {
        int idx = _providerBox.SelectedIndex;
        var provider = idx switch
        {
            0 => AccountProvider.iCloud,
            1 => AccountProvider.Gmail,
            2 => AccountProvider.GmailOAuth,
            3 => AccountProvider.OutlookOAuth,
            4 => AccountProvider.Yahoo,
            6 => AccountProvider.iCloudOAuth,
            _ => AccountProvider.Custom
        };

        var email = _emailBox.Text.Trim();
        if (!email.Contains('@')) { _status.Text = "Vul een geldig e-mailadres in."; return; }
        if (!int.TryParse(_imapPort.Text, out int imapPort) || !int.TryParse(_smtpPort.Text, out int smtpPort))
        {
            _status.Text = "Poortnummers moeten getallen zijn.";
            return;
        }

        var acc = new AccountInfo
        {
            DisplayName = string.IsNullOrWhiteSpace(_nameBox.Text) ? email.Split('@')[0] : _nameBox.Text.Trim(),
            Email = email,
            LoginName = _loginBox.Text.Trim(),
            Provider = provider,
            ImapHost = _imapHost.Text.Trim(),
            ImapPort = imapPort,
            ImapSsl = _imapSec.SelectedIndex == 0,
            SmtpHost = _smtpHost.Text.Trim(),
            SmtpPort = smtpPort,
            SmtpSsl = _smtpSec.SelectedIndex == 0,
            OAuthAuthUrl = _oaAuth.Text.Trim(),
            OAuthTokenUrl = _oaToken.Text.Trim(),
            OAuthClientId = _oaClient.Text.Trim(),
            OAuthScope = _oaScope.Text.Trim()
        };
        if (provider is not (AccountProvider.GmailOAuth or AccountProvider.OutlookOAuth or AccountProvider.iCloudOAuth))
            acc.SetPassword(_pwdBox.Password);

        _saveBtn.IsEnabled = false;
        _status.Foreground = (Brush)Application.Current.Resources["Muted"];
        _status.Text = "Bezig met verbinden...";
        try
        {
            if (provider == AccountProvider.GmailOAuth)
            {
                _status.Text = "Rond de aanmelding in uw browser af...";
                var tok = await GoogleAuth.SignInAsync(email);
                if (string.IsNullOrEmpty(tok.RefreshToken)) throw new InvalidOperationException("Google gaf geen refresh token terug. Trek de toegang van SleekMail in uw Google-account in en probeer opnieuw.");
                acc.SetRefreshToken(tok.RefreshToken);
            }
            else if (provider == AccountProvider.iCloudOAuth)
            {
                _status.Text = "Rond de aanmelding in uw browser af...";
                var tok = await OAuth2.AuthorizePkceAsync(acc.OAuthAuthUrl, acc.OAuthTokenUrl, acc.OAuthClientId, "", acc.OAuthScope, email);
                if (string.IsNullOrEmpty(tok.RefreshToken)) throw new InvalidOperationException("Geen refresh token ontvangen.");
                acc.SetRefreshToken(tok.RefreshToken);
            }

            _status.Text = "IMAP-verbinding testen...";
            await _mail.TestAccountAsync(acc);

            Db.Accounts.Add(acc);
            Db.AddContact(acc.DisplayName, acc.Email);
            Db.Save();
            CreatedAccount = acc;
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            _status.Foreground = (Brush)Application.Current.Resources["Danger"];
            _status.Text = "Verbinding mislukt: " + ex.Message;
            App.LogCrash("AddAccount", ex);
        }
        finally { _saveBtn.IsEnabled = true; }
    }
}
