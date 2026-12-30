using System.IO;
using System.Security.Cryptography;
using MimeKit;

namespace SleekMail;

internal static class ScheduledStore
{
    private static string PathFor(ScheduledMail item)
    {
        if (!Guid.TryParseExact(item.Id, "N", out _)) throw new InvalidOperationException("Ongeldig gepland bericht.");
        return Path.Combine(App.DataDir, "outbox", item.Id + ".bin");
    }

    public static void Save(ScheduledMail item, MimeMessage message)
    {
        var path = PathFor(item);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = new MemoryStream();
        message.WriteTo(stream);
        File.WriteAllBytes(path, ProtectedData.Protect(stream.ToArray(), null, DataProtectionScope.CurrentUser));
    }

    public static MimeMessage Load(ScheduledMail item)
    {
        using var stream = new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(PathFor(item)), null, DataProtectionScope.CurrentUser));
        return MimeMessage.Load(stream);
    }

    public static void Delete(ScheduledMail item)
    {
        if (!item.HasSnapshot) return;
        try { File.Delete(PathFor(item)); }
        catch (Exception ex) { App.LogCrash("OutboxCleanup", ex); }
    }
}
