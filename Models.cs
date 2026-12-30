using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SleekMail;

public enum AccountProvider { iCloud, iCloudOAuth, Gmail, GmailOAuth, OutlookOAuth, Yahoo, Custom }

public class AccountInfo
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public string LoginName { get; set; } = "";
    public string ImapUser { get; set; } = "";
    public AccountProvider Provider { get; set; } = AccountProvider.Custom;
    public string ImapHost { get; set; } = "";
    public int ImapPort { get; set; } = 993;
    public bool ImapSsl { get; set; } = true;
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public bool SmtpSsl { get; set; }
    public string EncryptedPassword { get; set; } = "";
    public string EncryptedRefreshToken { get; set; } = "";
    public string Signature { get; set; } = "";
    public bool AutoReplyEnabled { get; set; }
    public string AutoReplySubject { get; set; } = "Automatisch antwoord";
    public string AutoReplyBody { get; set; } = "";
    public string OAuthAuthUrl { get; set; } = "";
    public string OAuthTokenUrl { get; set; } = "";
    public string OAuthClientId { get; set; } = "";
    public string OAuthScope { get; set; } = "";

    public string GetPassword() => Db.Unprotect(EncryptedPassword);
    public void SetPassword(string plain) => EncryptedPassword = Db.Protect(plain);
    public string GetRefreshToken() => Db.Unprotect(EncryptedRefreshToken);
    public void SetRefreshToken(string plain) => EncryptedRefreshToken = Db.Protect(plain);
    public override string ToString() => string.IsNullOrWhiteSpace(DisplayName) ? Email : DisplayName + " <" + Email + ">";
}

public class MailRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Nieuwe regel";
    public string AccountId { get; set; } = "";
    public string Field { get; set; } = "Sender";
    public string ContainsText { get; set; } = "";
    public string Action { get; set; } = "Delete";
    public string TargetFolder { get; set; } = "";
    public string AutoReplyText { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public override string ToString() => (Enabled ? "" : "(uit) ") + Name;
}

public class ContactInfo
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public override string ToString() => string.IsNullOrWhiteSpace(Name) ? Email : Name + " <" + Email + ">";
}

public class ScheduledMail
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string AccountId { get; set; } = "";
    public string To { get; set; } = "";
    public string Cc { get; set; } = "";
    public string Bcc { get; set; } = "";
    public string Subject { get; set; } = "";
    public string HtmlBody { get; set; } = "";
    public string PlainBody { get; set; } = "";
    public string InReplyTo { get; set; } = "";
    public string References { get; set; } = "";
    public List<string> AttachmentPaths { get; set; } = new();
    public DateTime SendAtUtc { get; set; }
    // A snapshot is independent of the original attachment files.
    public bool HasSnapshot { get; set; }
    public string Status { get; set; } = "Pending";
    public string LastError { get; set; } = "";
}

public class AppSettings
{
    public string AccentColor { get; set; } = "#0A84FF";
    public string Theme { get; set; } = "Systeem";
    public string GlassStyle { get; set; } = "Uit";
    public Dictionary<string, bool> Exp { get; set; } = new();
    public string LastTab { get; set; } = "";
    public string Language { get; set; } = "nl";
    public bool GroupByDate { get; set; } = true;
    public bool ShowAvatars { get; set; } = true;
    public string ColorProfile { get; set; } = "Standaard";
    public string BgSource { get; set; } = "bing";
    public string BgQuality { get; set; } = "4k";
    public string BgFolder { get; set; } = "";
    public string BgUrls { get; set; } = "";
    public string BgNasaKey { get; set; } = "";
    public string BgMotionStyle { get; set; } = "kenburns";
    public double BgMotion { get; set; } = 1.0;
    public double BgInterval { get; set; } = 90;
    public double BgFade { get; set; } = 3;
    public bool BgShuffle { get; set; } = true;
    public double BgBlur { get; set; } = 6;
    public double BgDim { get; set; } = 0.35;
    public double BgOpacity { get; set; } = 1.0;
    public string BgTint { get; set; } = "auto";
    public double ToastSeconds { get; set; } = 2.2;
    public double AnimSpeed { get; set; } = 1.0;
    public int TooltipDelay { get; set; } = 500;
    public double ScrollSpeed { get; set; } = 1.0;
    public double ScrollSmooth { get; set; } = 15;
    public bool AlwaysOnTop { get; set; }
    public string ListDensity { get; set; } = "Normaal";
    public double UiFontSize { get; set; } = 14;
    public double ListFontSize { get; set; } = 13;
    public double ReaderZoom { get; set; } = 1.0;
    public string HtmlMode { get; set; } = "Auto";
    public bool UseMica { get; set; } = true;
    public bool HighContrast { get; set; }
    public bool ReduceMotion { get; set; }
    public bool ShowWidget { get; set; }
    public double WidgetLeft { get; set; } = 60;
    public double WidgetTop { get; set; } = 60;
    public bool EnablePush { get; set; } = true;
    public bool EnableNotifications { get; set; } = true;
    public bool NotificationPreview { get; set; } = true;
    public bool NotificationSound { get; set; } = true;
    public bool RunInBackground { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public int PollIntervalSeconds { get; set; } = 30;
    public int UndoSendSeconds { get; set; } = 5;
    public string RemoteImages { get; set; } = "Vragen";
    public int SyncCount { get; set; } = 500;
    public int ShowCount { get; set; } = 300;
    public int PrefetchCount { get; set; } = 10;
    public bool ConfirmDelete { get; set; } = true;
    public string AzureClientId { get; set; } = "";
    public string AzureTenant { get; set; } = "common";
    public string GoogleClientId { get; set; } = "";
    public string GoogleClientSecret { get; set; } = "";
    public double WindowWidth { get; set; } = 1000;
    public double WindowHeight { get; set; } = 640;
    public double SidebarWidth { get; set; } = 240;
    public double ListWidth { get; set; } = 330;
}

public class AppData
{
    public AppSettings Settings { get; set; } = new();
    public List<AccountInfo> Accounts { get; set; } = new();
    public List<MailRule> Rules { get; set; } = new();
    public List<ContactInfo> Contacts { get; set; } = new();
    public List<ScheduledMail> Scheduled { get; set; } = new();
}

public static class Db
{
    private static readonly object SaveLock = new();
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private static string FilePath => Path.Combine(App.DataDir, "data.json");

    public static AppData Data { get; private set; } = new();
    public static AppSettings Settings => Data.Settings;
    public static List<AccountInfo> Accounts => Data.Accounts;
    public static List<MailRule> Rules => Data.Rules;
    public static List<ContactInfo> Contacts => Data.Contacts;
    public static List<ScheduledMail> Scheduled => Data.Scheduled;

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var text = File.ReadAllText(FilePath);
            try
            {
                Data = JsonSerializer.Deserialize<AppData>(text, JsonOpts) ?? new AppData();
            }
            catch (Exception ex)
            {
                // data.json of an older SleekMail version: keep a copy and import accounts + settings.
                App.LogCrash("Db.Load (oud formaat, wordt gemigreerd)", ex);
                try { File.Copy(FilePath, FilePath + ".legacy-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
                Data = LegacyMigration.TryMigrate(text) ?? new AppData();
                Save();
            }
        }
        catch (Exception ex)
        {
            App.LogCrash("Db.Load", ex);
            Data = new AppData();
        }
    }

    public static void AddContactTo(AppData data, string? name, string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return;
        var norm = email.Trim().ToLowerInvariant();
        if (data.Contacts.Any(c => c.Email.Equals(norm, StringComparison.OrdinalIgnoreCase))) return;
        data.Contacts.Add(new ContactInfo { Name = name?.Trim() ?? "", Email = norm });
    }

    public static void Save()
    {
        try { SaveOrThrow(); }
        catch (Exception ex) { App.LogCrash("Db.Save", ex); }
    }

    // Operations which must survive a restart need a visible persistence failure.
    public static void SaveOrThrow()
    {
        lock (SaveLock)
        {
            Directory.CreateDirectory(App.DataDir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Data, JsonOpts));
            File.Move(tmp, FilePath, true);
        }
    }

    public static void AddContact(string? name, string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return;
        var norm = email.Trim().ToLowerInvariant();
        lock (Contacts)
        {
            var existing = Contacts.FirstOrDefault(c => c.Email.Equals(norm, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                if (string.IsNullOrWhiteSpace(existing.Name) && !string.IsNullOrWhiteSpace(name)) existing.Name = name.Trim();
                return;
            }
            Contacts.Add(new ContactInfo { Name = name?.Trim() ?? "", Email = norm });
            if (Contacts.Count > 3000) Contacts.RemoveAt(0);
        }
    }

    public static string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        var enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(enc);
    }

    public static string Unprotect(string cipher)
    {
        if (string.IsNullOrEmpty(cipher)) return "";
        try
        {
            var dec = ProtectedData.Unprotect(Convert.FromBase64String(cipher), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(dec);
        }
        catch { return ""; }
    }
}

