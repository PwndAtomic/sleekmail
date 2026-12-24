using System.Text.Json;

namespace SleekMail;

/// <summary>Imports accounts and settings from the data.json written by the earlier SleekMail versions, so nothing has to be re-entered.</summary>
public static class LegacyMigration
{
    private static string S(JsonElement e, string name, string def = "") =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? def : def;

    private static bool B(JsonElement e, string name, bool def = false) =>
        e.TryGetProperty(name, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False) ? v.GetBoolean() : def;

    private static int I(JsonElement e, string name, int def) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : def;

    private static double D(JsonElement e, string name, double def) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var n) ? n : def;

    public static AppData? TryMigrate(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            var data = new AppData();

            if (root.TryGetProperty("Settings", out var st) && st.ValueKind == JsonValueKind.Object) MigrateSettings(st, data.Settings);

            if (root.TryGetProperty("Accounts", out var accs) && accs.ValueKind == JsonValueKind.Array)
                foreach (var a in accs.EnumerateArray())
                {
                    var acc = MigrateAccount(a);
                    if (acc != null) data.Accounts.Add(acc);
                }

            if (root.TryGetProperty("Contacts", out var cs) && cs.ValueKind == JsonValueKind.Array)
                foreach (var c in cs.EnumerateArray())
                {
                    if (c.ValueKind != JsonValueKind.String) continue;
                    var raw = c.GetString() ?? "";
                    int lt = raw.IndexOf('<'), gt = raw.IndexOf('>');
                    if (lt >= 0 && gt > lt) Db.AddContactTo(data, raw.Substring(0, lt).Trim().Trim('"'), raw.Substring(lt + 1, gt - lt - 1));
                    else Db.AddContactTo(data, "", raw);
                }

            if (root.TryGetProperty("PhotoFavs", out var pf) && pf.ValueKind == JsonValueKind.Array)
                foreach (var f in pf.EnumerateArray())
                    if (f.ValueKind == JsonValueKind.String && f.GetString() is { Length: > 0 } s) data.PhotoFavs.Add(s);

            return data;
        }
        catch (Exception ex)
        {
            App.LogCrash("LegacyMigration", ex);
            return null;
        }
    }

    private static AccountInfo? MigrateAccount(JsonElement a)
    {
        if (a.ValueKind != JsonValueKind.Object) return null;
        var email = S(a, "Email");
        if (string.IsNullOrWhiteSpace(email)) return null;
        var prov = S(a, "Provider");
        bool oauth = B(a, "OAuth");

        var provider = prov switch
        {
            "iCloud" => oauth ? AccountProvider.iCloudOAuth : AccountProvider.iCloud,
            "Gmail" => oauth ? AccountProvider.GmailOAuth : AccountProvider.Gmail,
            "Outlook" => AccountProvider.OutlookOAuth,
            "Yahoo" => AccountProvider.Yahoo,
            _ => AccountProvider.Custom
        };

        var acc = new AccountInfo
        {
            DisplayName = S(a, "DisplayName"),
            Email = email,
            Provider = provider,
            ImapHost = S(a, "ImapHost"),
            ImapPort = I(a, "ImapPort", 993),
            ImapSsl = B(a, "ImapSsl", true),
            SmtpHost = S(a, "SmtpHost"),
            SmtpPort = I(a, "SmtpPort", 587),
            SmtpSsl = S(a, "SmtpSecurity") == "Ssl",
            Signature = S(a, "Signature"),
            AutoReplyEnabled = B(a, "AutoReplyOn"),
            AutoReplyBody = S(a, "AutoReplyText")
        };

        var login = S(a, "LoginUser");
        var upn = S(a, "Upn");
        acc.LoginName = !string.IsNullOrWhiteSpace(upn) ? upn : (!string.IsNullOrWhiteSpace(login) ? login : email);
        acc.ImapUser = login;

        switch (provider)
        {
            case AccountProvider.iCloud: case AccountProvider.iCloudOAuth:
                if (acc.ImapHost == "") acc.ImapHost = "imap.mail.me.com";
                if (acc.SmtpHost == "") { acc.SmtpHost = "smtp.mail.me.com"; acc.SmtpPort = 587; acc.SmtpSsl = false; }
                break;
            case AccountProvider.Gmail: case AccountProvider.GmailOAuth:
                if (acc.ImapHost == "") acc.ImapHost = "imap.gmail.com";
                if (acc.SmtpHost == "") { acc.SmtpHost = "smtp.gmail.com"; acc.SmtpPort = 465; acc.SmtpSsl = true; }
                break;
            case AccountProvider.OutlookOAuth:
                if (acc.ImapHost == "") acc.ImapHost = "outlook.office365.com";
                if (acc.SmtpHost == "") { acc.SmtpHost = "smtp.office365.com"; acc.SmtpPort = 587; acc.SmtpSsl = false; }
                break;
            case AccountProvider.Yahoo:
                if (acc.ImapHost == "") acc.ImapHost = "imap.mail.yahoo.com";
                if (acc.SmtpHost == "") { acc.SmtpHost = "smtp.mail.yahoo.com"; acc.SmtpPort = 465; acc.SmtpSsl = true; }
                break;
        }

        // The old versions protected the secret with the same Windows DPAPI scheme.
        var secret = S(a, "Secret");
        if (oauth) acc.EncryptedRefreshToken = secret;
        else acc.EncryptedPassword = secret;
        return acc;
    }

    private static void MigrateSettings(JsonElement st, AppSettings s)
    {
        s.PollIntervalSeconds = Math.Max(10, I(st, "PollSeconds", s.PollIntervalSeconds));
        s.SyncCount = I(st, "LoadCount", s.SyncCount);
        s.ShowCount = I(st, "ShowCount", s.ShowCount);
        s.PrefetchCount = I(st, "PrefetchCount", s.PrefetchCount);
        s.UseMica = B(st, "Mica", s.UseMica);
        s.UiFontSize = D(st, "UiFont", s.UiFontSize);
        s.ListFontSize = D(st, "ListFont", s.ListFontSize);
        s.ReaderZoom = D(st, "ReaderZoom", s.ReaderZoom);
        s.ListDensity = S(st, "Density", s.ListDensity);
        s.HtmlMode = S(st, "HtmlBg", s.HtmlMode);
        s.RunInBackground = B(st, "RunInBackground", s.RunInBackground);
        s.StartWithWindows = B(st, "StartWithWindows", s.StartWithWindows);
        s.EnableNotifications = B(st, "Notify", s.EnableNotifications);
        s.NotificationPreview = B(st, "NotifyPreview", s.NotificationPreview);
        s.NotificationSound = B(st, "Sound", s.NotificationSound);
        s.EnablePush = B(st, "Push", s.EnablePush);
        s.RemoteImages = S(st, "RemoteImages", s.RemoteImages);
        s.AzureClientId = S(st, "OutlookClientId", s.AzureClientId);
        s.AzureTenant = S(st, "OutlookTenant", s.AzureTenant);
        s.UndoSendSeconds = I(st, "UndoSeconds", s.UndoSendSeconds);
        s.HighContrast = B(st, "HighContrast", s.HighContrast);
        s.ReduceMotion = B(st, "ReduceMotion", s.ReduceMotion);
        s.ConfirmDelete = B(st, "ConfirmDelete", s.ConfirmDelete);
        s.ShowWidget = B(st, "ShowWidget", s.ShowWidget);
        s.GoogleClientId = S(st, "GoogleClientId", s.GoogleClientId);
        s.GoogleClientSecret = S(st, "GoogleClientSecret", s.GoogleClientSecret);
        s.WindowWidth = D(st, "WinW", s.WindowWidth);
        s.WindowHeight = D(st, "WinH", s.WindowHeight);
        s.SidebarWidth = D(st, "SidebarWidth", s.SidebarWidth);
        s.ListWidth = D(st, "ListWidth", s.ListWidth);
        s.PhotoRoot = S(st, "PhotoRoot", s.PhotoRoot);
        s.PhotoTarget = I(st, "PhotoTarget", s.PhotoTarget);
        s.PhotoMode = S(st, "PhotoMode", s.PhotoMode);

        var accent = S(st, "Accent", "Blauw");
        foreach (var (name, hex) in MainWindow.AccentPresets)
            if (name.Equals(accent, StringComparison.OrdinalIgnoreCase)) s.AccentColor = hex;
    }
}
