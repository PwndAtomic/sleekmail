using System.Collections.Concurrent;
using System.IO;
using MimeKit;

namespace SleekMail;

// In-memory caches so opening a message does not touch the disk or re-parse it.
public partial class MainWindow
{
    private readonly ConcurrentDictionary<string, MimeMessage> _mimeCache = new();
    private readonly ConcurrentQueue<string> _mimeOrder = new();
    private readonly ConcurrentDictionary<string, (string Html, bool HasRemote)> _htmlCache = new();
    private readonly ConcurrentQueue<string> _htmlOrder = new();

    private void PutMime(string id, MimeMessage m)
    {
        if (!_mimeCache.TryAdd(id, m)) return;
        _mimeOrder.Enqueue(id);
        while (_mimeCache.Count > 100 && _mimeOrder.TryDequeue(out var old)) _mimeCache.TryRemove(old, out _);
    }

    private void PutHtml(string key, (string Html, bool HasRemote) v)
    {
        if (!_htmlCache.TryAdd(key, v)) return;
        _htmlOrder.Enqueue(key);
        while (_htmlCache.Count > 200 && _htmlOrder.TryDequeue(out var old)) _htmlCache.TryRemove(old, out _);
    }

    private static string HtmlKey(string id, bool allowRemote) => id + "|" + (allowRemote ? "1" : "0") + (App.IsDark ? "d" : "l");

    private async Task<MimeMessage?> GetMimeFastAsync(AccountInfo acc, CachedMessage msg)
    {
        var id = msg.MsgId();
        if (_mimeCache.TryGetValue(id, out var hit)) return hit;
        var m = await _mail.GetMessageAsync(acc, msg.Folder, msg.Uid);
        if (m != null) PutMime(id, m);
        return m;
    }

    private async Task<(string Html, bool HasRemote)> GetHtmlFastAsync(MimeMessage mime, string id, bool allowRemote)
    {
        var key = HtmlKey(id, allowRemote);
        if (id.Length > 0 && _htmlCache.TryGetValue(key, out var hit)) return hit;
        var built = await Task.Run(() => BuildReaderHtml(mime, allowRemote));
        if (id.Length > 0) PutHtml(key, built);
        return built;
    }

    private async Task WarmMessageAsync(AccountInfo acc, CachedMessage m)
    {
        var mime = await GetMimeFastAsync(acc, m);
        if (mime == null) return;
        await GetHtmlFastAsync(mime, m.MsgId(), Db.Settings.RemoteImages == "Altijd");
    }

    /// <summary>At startup: parse and render the newest cached messages into memory before any network is needed.</summary>
    private async Task WarmUpAsync()
    {
        try
        {
            bool allow = Db.Settings.RemoteImages == "Altijd";
            await Task.Run(() =>
            {
                var rows = Cache.GetSmart("SMART_UNREAD", null, 25).Concat(Cache.GetSmart("SMART_INBOX", null, 70))
                    .GroupBy(m => m.MsgId()).Select(g => g.First()).ToList();
                foreach (var m in rows)
                {
                    var id = m.MsgId();
                    if (_htmlCache.ContainsKey(HtmlKey(id, allow))) continue;
                    var raw = Cache.GetBody(m.AccountId, m.Folder, m.Uid);
                    if (raw == null) continue;
                    try
                    {
                        using var ms = new MemoryStream(raw);
                        var mime = MimeMessage.Load(ms);
                        PutMime(id, mime);
                        PutHtml(HtmlKey(id, allow), BuildReaderHtml(mime, allow));
                    }
                    catch { }
                }
            });
        }
        catch (Exception ex) { App.LogCrash("WarmUp", ex); }
    }

    /// <summary>After the first sync: download + render the newest inbox messages of every account in the background.</summary>
    private async Task PrefetchInboxesAsync()
    {
        int n = Math.Max(Db.Settings.PrefetchCount, 40);
        var jobs = Db.Accounts.ToList().Select(acc => Task.Run(async () =>
        {
            int misses = 0;
            foreach (var m in Cache.GetMessages(acc.Id, "INBOX", n))
            {
                if (misses >= 3) break;
                try
                {
                    await WarmMessageAsync(acc, m);
                }
                catch { misses++; }
            }
        }));
        await Task.WhenAll(jobs);
    }
}
