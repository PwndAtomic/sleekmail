using System.IO;
using MimeKit;

namespace SleekMail;

public static class MailInput
{
    // MimeKit understands quoted names and RFC address syntax; accept semicolons
    // as separators only outside quoted names and angle addresses.
    public static InternetAddressList ParseRecipients(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new InternetAddressList();
        if (InternetAddressList.TryParse(text, out var parsed) && parsed.All(IsValidMailbox)) return parsed;
        var normalized = new System.Text.StringBuilder();
        bool quoted = false, escaped = false;
        int angle = 0;
        foreach (char ch in text)
        {
            if (escaped) { normalized.Append(ch); escaped = false; continue; }
            if (ch == '\\' && quoted) { normalized.Append(ch); escaped = true; continue; }
            if (ch == '"') quoted = !quoted;
            if (!quoted && ch == '<') angle++;
            if (!quoted && ch == '>') angle--;
            normalized.Append(ch == ';' && !quoted && angle == 0 ? ',' : ch);
        }
        if (!quoted && angle == 0 && InternetAddressList.TryParse(normalized.ToString(), out parsed) && parsed.All(IsValidMailbox)) return parsed;
        throw new FormatException("Een of meer ontvangers zijn ongeldig. Controleer alle e-mailadressen.");
    }

    private static bool IsValidMailbox(InternetAddress address) =>
        address is MailboxAddress mb && mb.Address.LastIndexOf('@') > 0 && !mb.Address.EndsWith('@');

    public static bool IsRiskyAttachment(string path) => new[] { ".exe", ".msi", ".bat", ".cmd", ".ps1", ".js", ".vbs", ".scr", ".com", ".lnk", ".hta", ".reg", ".dll", ".jar", ".wsf", ".iso", ".img", ".cpl" }
        .Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static IEnumerable<string> RequireAttachments(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Bijlage ontbreekt: " + Path.GetFileName(path), path);
            yield return path;
        }
    }
}
