using System.Collections.Concurrent;
using System.IO;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using Microsoft.Identity.Client;
using MimeKit;

namespace SleekMail;

public record FolderInfo(string FullName, string Name, bool NoSelect, List<FolderInfo> Children);

public class AccountSession : IDisposable
{
    public AccountInfo Account { get; }
    public ImapClient MainClient { get; } = new() { Timeout = 30000 };
    public ImapClient BodyClient { get; } = new() { Timeout = 30000 };
    public ImapClient IdleClient { get; } = new() { Timeout = 30000 };
    public SemaphoreSlim MainLock { get; } = new(1, 1);
    public SemaphoreSlim BodyLock { get; } = new(1, 1);
    public DateTime LastFail { get; set; } = DateTime.MinValue;
    public CancellationTokenSource? IdleCts { get; set; }
    public ConcurrentDictionary<string, (uint UidNext, int Count, DateTime LastSync)> SyncState { get; } = new();

    public AccountSession(AccountInfo account) { Account = account; }

    public void Dispose()
    {
        try { IdleCts?.Cancel(); } catch { }
        try { MainClient.Dispose(); } catch { }
        try { BodyClient.Dispose(); } catch { }
        try { IdleClient.Dispose(); } catch { }
    }
}

public class MailService : IDisposable
{
    private readonly ConcurrentDictionary<string, AccountSession> _sessions = new();
    private IPublicClientApplication? _msalApp;
    private string _msalKey = "";
    private static string MsalCachePath => Path.Combine(App.DataDir, "msal.cache");
    private static readonly string[] OutlookScopes =
    {
        "https://outlook.office.com/IMAP.AccessAsUser.All",
        "https://outlook.office.com/SMTP.Send"
    };

    public event Action<string>? InboxChanged;

    public AccountSession Session(AccountInfo acc) => _sessions.GetOrAdd(acc.Id, _ => new AccountSession(acc));

    public void ForgetAccount(AccountInfo acc)
    {
        if (_sessions.TryRemove(acc.Id, out var s)) s.Dispose();
    }

    public static bool IsConnectionLost(Exception ex) =>
        ex is ServiceNotConnectedException || ex is IOException || ex is ImapProtocolException ||
        ex is System.Net.Sockets.SocketException || ex is TimeoutException;

    public static bool IsIgnorable(Exception ex) =>
        ex is ImapCommandException ic &&
        (ic.Message.Contains("Unknown Mailbox", StringComparison.OrdinalIgnoreCase) ||
         ic.Message.Contains("Nonexistent", StringComparison.OrdinalIgnoreCase) ||
         ic.Message.Contains("NONEXISTENT", StringComparison.OrdinalIgnoreCase));

    // ---------- Authentication ----------

    private IPublicClientApplication GetMsal()
    {
        var clientId = Db.Settings.AzureClientId.Trim();
        var tenant = string.IsNullOrWhiteSpace(Db.Settings.AzureTenant) ? "common" : Db.Settings.AzureTenant.Trim();
        if (string.IsNullOrWhiteSpace(clientId))
            throw new InvalidOperationException("Vul eerst een Azure Client ID in via Instellingen > Algemeen.");
        var key = clientId + "|" + tenant;
        if (_msalApp != null && key == _msalKey) return _msalApp;

        var app = PublicClientApplicationBuilder.Create(clientId)
            .WithAuthority(AzureCloudInstance.AzurePublic, tenant)
            .WithRedirectUri("http://localhost")
            .Build();

        app.UserTokenCache.SetBeforeAccess(args =>
        {
            try
            {
                if (File.Exists(MsalCachePath))
                {
                    var plain = Db.Unprotect(File.ReadAllText(MsalCachePath));
                    if (!string.IsNullOrEmpty(plain)) args.TokenCache.DeserializeMsalV3(Convert.FromBase64String(plain));
                }
            }
            catch { }
        });
        app.UserTokenCache.SetAfterAccess(args =>
        {
            try
            {
                if (args.HasStateChanged)
                    File.WriteAllText(MsalCachePath, Db.Protect(Convert.ToBase64String(args.TokenCache.SerializeMsalV3())));
            }
            catch { }
        });
        _msalApp = app;
        _msalKey = key;
        return app;
    }

    public async Task<string> AcquireOutlookTokenAsync(AccountInfo acc, bool interactive)
    {
        var app = GetMsal();
        var hint = string.IsNullOrWhiteSpace(acc.LoginName) ? acc.Email : acc.LoginName;
        var accounts = (await app.GetAccountsAsync()).ToList();
        var existing = accounts.FirstOrDefault(a => a.Username.Equals(hint, StringComparison.OrdinalIgnoreCase))
                    ?? accounts.FirstOrDefault(a => a.Username.Equals(acc.Email, StringComparison.OrdinalIgnoreCase));
        if (existing != null)
        {
            try { return (await app.AcquireTokenSilent(OutlookScopes, existing).ExecuteAsync()).AccessToken; }
            catch (MsalUiRequiredException) { }
        }
        if (!interactive)
            throw new InvalidOperationException("Microsoft 365-sessie verlopen. Voeg het account opnieuw toe via Instellingen > Accounts.");
        try
        {
            var result = await app.AcquireTokenInteractive(OutlookScopes).WithLoginHint(hint).ExecuteAsync();
            return result.AccessToken;
        }
        catch (MsalException ex)
        {
            throw new InvalidOperationException("Microsoft-aanmelding mislukt: " + ex.Message +
                "\nMogelijk vereist uw organisatie (bv. UAntwerpen) beheerderstoestemming voor deze app, of staat IMAP/SMTP AUTH uitgeschakeld voor uw tenant.");
        }
    }

    public async Task ConnectImapAsync(ImapClient client, AccountInfo acc, bool interactive = false, CancellationToken ct = default)
    {
        if (client.IsConnected && client.IsAuthenticated) return;
        if (client.IsConnected) { try { await client.DisconnectAsync(false, ct); } catch { } }

        var opts = acc.ImapSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(acc.ImapHost, acc.ImapPort, opts, ct);

        switch (acc.Provider)
        {
            case AccountProvider.GmailOAuth:
            {
                var token = await GoogleAuth.GetAccessTokenAsync(acc);
                await client.AuthenticateAsync(new SaslMechanismOAuth2(acc.Email, token), ct);
                break;
            }
            case AccountProvider.iCloudOAuth:
            {
                var res = await OAuth2.RefreshTokenAsync(acc.OAuthTokenUrl, acc.OAuthClientId, "", acc.GetRefreshToken());
                await client.AuthenticateAsync(new SaslMechanismOAuth2(acc.Email, res.AccessToken), ct);
                break;
            }
            case AccountProvider.OutlookOAuth:
            {
                var token = await AcquireOutlookTokenAsync(acc, interactive);
                Exception? last = null;
                foreach (var u in UserCandidates(acc))
                {
                    try
                    {
                        await client.AuthenticateAsync(new SaslMechanismOAuth2(u, token), ct);
                        if (acc.ImapUser != u) { acc.ImapUser = u; Db.Save(); }
                        return;
                    }
                    catch (Exception ex) when (ex is AuthenticationException) { last = ex; }
                }
                throw new InvalidOperationException(
                    "Microsoft 365 IMAP-aanmelding mislukt. De tenant (bv. UAntwerpen) kan beheerderstoestemming vereisen of IMAP/SMTP AUTH uitgeschakeld hebben. Details: " + last?.Message);
            }
            case AccountProvider.iCloud:
            {
                var pwd = acc.GetPassword();
                var local = acc.Email.Contains('@') ? acc.Email.Split('@')[0] : acc.Email;
                var candidates = new List<string>();
                if (!string.IsNullOrWhiteSpace(acc.ImapUser)) candidates.Add(acc.ImapUser);
                if (!candidates.Contains(local)) candidates.Add(local);
                if (!candidates.Contains(acc.Email)) candidates.Add(acc.Email);
                Exception? last = null;
                foreach (var u in candidates)
                {
                    try
                    {
                        await client.AuthenticateAsync(u, pwd, ct);
                        if (acc.ImapUser != u) { acc.ImapUser = u; Db.Save(); }
                        return;
                    }
                    catch (AuthenticationException ex) { last = ex; }
                }
                throw new InvalidOperationException("iCloud-aanmelding mislukt. Gebruik een app-specifiek wachtwoord (geen 6-cijferige 2FA-code). Details: " + last?.Message);
            }
            default:
            {
                var user = string.IsNullOrWhiteSpace(acc.ImapUser) ? acc.Email : acc.ImapUser;
                await client.AuthenticateAsync(user, acc.GetPassword(), ct);
                break;
            }
        }
    }

    private static List<string> UserCandidates(AccountInfo acc)
    {
        var list = new List<string>();
        void Add(string? s) { if (!string.IsNullOrWhiteSpace(s) && !list.Contains(s)) list.Add(s); }
        Add(acc.ImapUser); Add(acc.Email); Add(acc.LoginName);
        return list;
    }

    public async Task TestAccountAsync(AccountInfo acc)
    {
        using var client = new ImapClient { Timeout = 20000 };
        await ConnectImapAsync(client, acc, true);
        await client.DisconnectAsync(true);
    }

    // ---------- Main-connection helper (serialised) ----------

    private async Task<T> WithMain<T>(AccountInfo acc, Func<ImapClient, Task<T>> work, CancellationToken ct = default)
    {
        var s = Session(acc);
        await s.MainLock.WaitAsync(ct);
        try
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    await ConnectImapAsync(s.MainClient, acc, false, ct);
                    return await work(s.MainClient);
                }
                catch (Exception ex) when (attempt == 0 && IsConnectionLost(ex) && !ct.IsCancellationRequested)
                {
                    try { await s.MainClient.DisconnectAsync(false); } catch { }
                }
            }
        }
        finally { s.MainLock.Release(); }
    }

    // ---------- Folders ----------

    public Task<List<FolderInfo>> GetFoldersAsync(AccountInfo acc, CancellationToken ct = default) =>
        WithMain(acc, async c =>
        {
            var root = c.PersonalNamespaces.Count > 0 ? c.GetFolder(c.PersonalNamespaces[0]) : c.Inbox;
            var list = await LoadChildren(root, ct);
            list.Sort((a, b) =>
            {
                int ra = a.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                int rb = b.FullName.Equals("INBOX", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
                return ra != rb ? ra.CompareTo(rb) : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }, ct);

    private static async Task<List<FolderInfo>> LoadChildren(IMailFolder parent, CancellationToken ct)
    {
        var res = new List<FolderInfo>();
        foreach (var f in await parent.GetSubfoldersAsync(false, ct))
        {
            bool noSelect = f.Attributes.HasFlag(FolderAttributes.NoSelect) || f.Attributes.HasFlag(FolderAttributes.NonExistent);
            var kids = f.Attributes.HasFlag(FolderAttributes.HasNoChildren) ? new List<FolderInfo>() : await LoadChildren(f, ct);
            res.Add(new FolderInfo(f.FullName, f.Name, noSelect, kids));
        }
        res.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return res;
    }

    public Task CreateFolderAsync(AccountInfo acc, string? parentFullName, string name) =>
        WithMain(acc, async c =>
        {
            IMailFolder parent = parentFullName == null ? c.GetFolder(c.PersonalNamespaces[0]) : await c.GetFolderAsync(parentFullName);
            await parent.CreateAsync(name, true);
            return true;
        });

    public Task RenameFolderAsync(AccountInfo acc, string fullName, string newName) =>
        WithMain(acc, async c =>
        {
            var f = await c.GetFolderAsync(fullName);
            var parent = f.ParentFolder ?? c.GetFolder(c.PersonalNamespaces[0]);
            await f.RenameAsync(parent, newName);
            return true;
        });

    public Task DeleteFolderAsync(AccountInfo acc, string fullName) =>
        WithMain(acc, async c =>
        {
            var f = await c.GetFolderAsync(fullName);
            await f.DeleteAsync();
            Cache.ClearFolder(acc.Id, fullName);
            return true;
        });

    public Task MarkAllReadAsync(AccountInfo acc, string folderName) =>
        WithMain(acc, async c =>
        {
            var f = await c.GetFolderAsync(folderName);
            await f.OpenAsync(FolderAccess.ReadWrite);
            var uids = await f.SearchAsync(SearchQuery.NotSeen);
            if (uids.Count > 0) await f.AddFlagsAsync(uids, MessageFlags.Seen, true);
            Cache.MarkAllRead(acc.Id, folderName);
            return true;
        });

    public Task<int> GetUnseenCountAsync(AccountInfo acc, string folderName, CancellationToken ct = default) =>
        WithMain(acc, async c =>
        {
            var f = await c.GetFolderAsync(folderName, ct);
            await f.StatusAsync(StatusItems.Unread, ct);
            return f.Unread;
        }, ct);

    // ---------- Sync ----------

    public Task<bool> SyncFolderAsync(AccountInfo acc, string folderName, CancellationToken ct)
    {
        return WithMain(acc, async c =>
        {
            IMailFolder folder;
            try { folder = await c.GetFolderAsync(folderName, ct); }
            catch (FolderNotFoundException) { return false; }
            catch (ImapCommandException ex) when (IsIgnorable(ex)) { return false; }

            if (folder.Attributes.HasFlag(FolderAttributes.NoSelect)) return false;

            try { await folder.OpenAsync(FolderAccess.ReadOnly, ct); }
            catch (ImapCommandException ex) when (IsIgnorable(ex)) { return false; }

            var s = Session(acc);
            Cache.EnsureUidValidity(acc.Id, folder.FullName, folder.UidValidity);

            uint uidNext = folder.UidNext?.Id ?? 0;
            int count = folder.Count;
            if (s.SyncState.TryGetValue(folder.FullName, out var st) && st.UidNext == uidNext && st.Count == count &&
                (DateTime.UtcNow - st.LastSync).TotalSeconds < 20)
                return false;

            var remoteUids = await folder.SearchAsync(SearchQuery.All, ct);
            var remoteSet = remoteUids.Select(u => u.Id).ToHashSet();
            var localSet = Cache.GetUids(acc.Id, folder.FullName);

            bool changed = false;
            var vanished = localSet.Where(u => !remoteSet.Contains(u)).ToList();
            if (vanished.Count > 0) { Cache.DeleteUids(acc.Id, folder.FullName, vanished); changed = true; }

            var missing = remoteUids.Where(u => !localSet.Contains(u.Id)).ToList();
            if (missing.Count > Db.Settings.SyncCount) missing = missing.Skip(missing.Count - Db.Settings.SyncCount).ToList();
            missing.Reverse(); // newest first

            for (int i = 0; i < missing.Count; i += 100)
            {
                ct.ThrowIfCancellationRequested();
                var chunk = missing.Skip(i).Take(100).ToList();
                var summaries = await folder.FetchAsync(chunk,
                    MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.Flags |
                    MessageSummaryItems.BodyStructure | MessageSummaryItems.PreviewText, ct);

                var batch = new List<CachedMessage>();
                foreach (var sum in summaries)
                {
                    var frm = sum.Envelope?.From?.Mailboxes.FirstOrDefault();
                    var email = frm?.Address ?? "";
                    var name = string.IsNullOrWhiteSpace(frm?.Name) ? (string.IsNullOrEmpty(email) ? "Onbekend" : email) : frm!.Name;
                    if (!string.IsNullOrEmpty(email)) Db.AddContact(frm?.Name, email);
                    batch.Add(new CachedMessage
                    {
                        AccountId = acc.Id,
                        Folder = folder.FullName,
                        Uid = sum.UniqueId.Id,
                        Sender = name,
                        SenderEmail = email,
                        Subject = string.IsNullOrWhiteSpace(sum.Envelope?.Subject) ? "(Geen onderwerp)" : sum.Envelope!.Subject,
                        DateTicks = (sum.Envelope?.Date ?? DateTimeOffset.UtcNow).UtcDateTime.Ticks,
                        Preview = (sum.PreviewText ?? "").Replace('\r', ' ').Replace('\n', ' '),
                        Unread = !(sum.Flags?.HasFlag(MessageFlags.Seen) ?? false),
                        Flagged = sum.Flags?.HasFlag(MessageFlags.Flagged) ?? false,
                        HasAttachment = sum.Attachments.Any()
                    });
                }
                if (batch.Count > 0) { Cache.UpsertMessages(batch); changed = true; }
            }

            var latest = remoteUids.Where(u => localSet.Contains(u.Id)).ToList();
            // Refresh flags of all cached messages, in bounded IMAP batches.
            for (int i = 0; i < latest.Count; i += 500)
            {
                ct.ThrowIfCancellationRequested();
                var flagSums = await folder.FetchAsync(latest.Skip(i).Take(500).ToList(), MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, ct);
                foreach (var fs in flagSums)
                {
                    if (Cache.UpdateFlags(acc.Id, folder.FullName, fs.UniqueId.Id,
                            !(fs.Flags?.HasFlag(MessageFlags.Seen) ?? false),
                            fs.Flags?.HasFlag(MessageFlags.Flagged) ?? false))
                        changed = true;
                }
            }

            s.SyncState[folder.FullName] = (uidNext, count, DateTime.UtcNow);
            return changed;
        }, ct);
    }

    public void InvalidateSyncState(AccountInfo acc, string folderName) => Session(acc).SyncState.TryRemove(folderName, out _);

    // ---------- Bodies (separate connection) ----------

    public async Task<MimeMessage?> GetMessageAsync(AccountInfo acc, string folderName, uint uid, CancellationToken ct = default)
    {
        var cached = Cache.GetBody(acc.Id, folderName, uid);
        if (cached != null)
        {
            try { using var ms = new MemoryStream(cached); return await MimeMessage.LoadAsync(ms, ct); }
            catch { }
        }

        var s = Session(acc);
        await s.BodyLock.WaitAsync(ct);
        try
        {
            // Another prefetch may have filled the cache while we waited.
            var latest = Cache.GetBody(acc.Id, folderName, uid);
            if (latest != null)
            {
                try { using var ms = new MemoryStream(latest); return await MimeMessage.LoadAsync(ms, ct); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { App.LogCrash("CachedMessage", ex); }
            }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    await ConnectImapAsync(s.BodyClient, acc, false, ct);
                    var folder = await s.BodyClient.GetFolderAsync(folderName, ct);
                    if (!folder.IsOpen) await folder.OpenAsync(FolderAccess.ReadOnly, ct);
                    var msg = await folder.GetMessageAsync(new UniqueId(uid), ct);
                    using var outMs = new MemoryStream();
                    await msg.WriteToAsync(outMs, ct);
                    Cache.SaveBody(acc.Id, folderName, uid, outMs.ToArray());
                    return msg;
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    if (IsConnectionLost(ex)) { try { await s.BodyClient.DisconnectAsync(false); } catch { } continue; }
                    App.LogCrash("GetMessage", ex);
                    return null;
                }
            }
            return null;
        }
        finally { s.BodyLock.Release(); }
    }

    // ---------- Actions ----------

    public Task SetFlagAsync(AccountInfo acc, string folderName, uint uid, MessageFlags flag, bool add) =>
        WithMain(acc, async c =>
        {
            var f = await c.GetFolderAsync(folderName);
            await f.OpenAsync(FolderAccess.ReadWrite);
            if (add) await f.AddFlagsAsync(new UniqueId(uid), flag, true);
            else await f.RemoveFlagsAsync(new UniqueId(uid), flag, true);
            InvalidateSyncState(acc, folderName);
            return true;
        });

    private static async Task<IMailFolder?> FindSpecialAsync(ImapClient c, SpecialFolder sf, params string[] fallbackNames)
    {
        try { var f = c.GetFolder(sf); if (f != null) return f; } catch { }
        foreach (var n in fallbackNames)
        {
            try { return await c.GetFolderAsync(n); } catch { }
        }
        return null;
    }

    /// <summary>Moves to target, or archive/trash; falls back to flag+expunge for delete. Returns false when no target exists.</summary>
    public Task<bool> MoveOrDeleteAsync(AccountInfo acc, string folderName, uint uid, string? targetFolder, bool isArchive = false, bool isDelete = false) =>
        WithMain(acc, async c =>
        {
            var folder = await c.GetFolderAsync(folderName);
            await folder.OpenAsync(FolderAccess.ReadWrite);

            IMailFolder? dest = null;
            if (!string.IsNullOrEmpty(targetFolder)) dest = await c.GetFolderAsync(targetFolder);
            else if (isArchive)
            {
                dest = await FindSpecialAsync(c, SpecialFolder.Archive, "Archive", "Archives");
                dest ??= await FindSpecialAsync(c, SpecialFolder.All);
            }
            else if (isDelete) dest = await FindSpecialAsync(c, SpecialFolder.Trash, "Trash", "Deleted Messages", "Deleted Items");

            if (isArchive && (dest == null || dest.FullName.Equals(folder.FullName, StringComparison.OrdinalIgnoreCase))) return false;
            if (!isDelete && dest != null && dest.FullName.Equals(folder.FullName, StringComparison.OrdinalIgnoreCase)) return false;

            if (dest != null && !dest.FullName.Equals(folder.FullName, StringComparison.OrdinalIgnoreCase))
            {
                await folder.MoveToAsync(new UniqueId(uid), dest);
            }
            else if (isDelete)
            {
                // Never expunge unrelated messages on a server without UIDPLUS.
                if (!c.Capabilities.HasFlag(ImapCapabilities.UidPlus))
                    throw new InvalidOperationException("Definitief verwijderen is niet veilig mogelijk op deze server. Kies een prullenbakmap.");
                var uids = new[] { new UniqueId(uid) };
                await folder.AddFlagsAsync(uids, MessageFlags.Deleted, true);
                await folder.ExpungeAsync(uids);
            }
            Cache.DeleteUids(acc.Id, folderName, new[] { uid });
            InvalidateSyncState(acc, folderName);
            return true;
        });

    public Task<bool> AppendAsync(AccountInfo acc, SpecialFolder special, string fallbackName, MimeMessage message, MessageFlags flags) =>
        WithMain(acc, async c =>
        {
            var f = await FindSpecialAsync(c, special, fallbackName);
            if (f == null) return false;   // no Sent/Drafts folder found: not fatal, the mail itself was already sent
            await f.AppendAsync(message, flags);
            return true;
        });

    // ---------- SMTP ----------

    public async Task SendAsync(AccountInfo acc, MimeMessage message)
    {
        var attempts = new List<(int Port, SecureSocketOptions Opts)>
        {
            (acc.SmtpPort, acc.SmtpSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls),
            (587, SecureSocketOptions.StartTls),
            (465, SecureSocketOptions.SslOnConnect)
        }.Distinct().ToList();

        var tried = new List<string>();
        Exception? lastEx = null;
        bool connected = false;

        foreach (var (port, opts) in attempts)
        {
            tried.Add(acc.SmtpHost + ":" + port);
            using var smtp = new SmtpClient { Timeout = 20000 };
            try
            {
                await smtp.ConnectAsync(acc.SmtpHost, port, opts);
                connected = true;
            }
            catch (Exception ex) { lastEx = ex; continue; }

            // Connection works: authenticate and send. Errors here are not port problems.
            try
            {
                await AuthenticateSmtpAsync(smtp, acc);
                await smtp.SendAsync(message);
                // SMTP accepted the message. Failure to close the connection must
                // not turn a successful delivery into a retryable send error.
                try { await smtp.DisconnectAsync(true); }
                catch (Exception ex) { App.LogCrash("SmtpDisconnect", ex); }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Verzenden mislukt via " + acc.SmtpHost + ":" + port + ": " + ex.Message);
            }

            bool ssl = opts == SecureSocketOptions.SslOnConnect;
            if (acc.SmtpPort != port || acc.SmtpSsl != ssl) { acc.SmtpPort = port; acc.SmtpSsl = ssl; Db.Save(); }

            if (acc.Provider is AccountProvider.iCloud or AccountProvider.Yahoo or AccountProvider.Custom)
            {
                try { await AppendAsync(acc, SpecialFolder.Sent, "Sent", message, MessageFlags.Seen); }
                catch (Exception ex) { App.LogCrash("AppendSent", ex); }
            }
            foreach (var r in message.To.Mailboxes.Concat(message.Cc.Mailboxes)) Db.AddContact(r.Name, r.Address);
            return;
        }

        throw new InvalidOperationException("Verzenden mislukt. Geprobeerd: " + string.Join(", ", tried) + ". Fout: " + lastEx?.Message + (connected ? "" : ""));
    }

    private async Task AuthenticateSmtpAsync(SmtpClient smtp, AccountInfo acc)
    {
        switch (acc.Provider)
        {
            case AccountProvider.GmailOAuth:
                await smtp.AuthenticateAsync(new SaslMechanismOAuth2(acc.Email, await GoogleAuth.GetAccessTokenAsync(acc)));
                break;
            case AccountProvider.iCloudOAuth:
            {
                var res = await OAuth2.RefreshTokenAsync(acc.OAuthTokenUrl, acc.OAuthClientId, "", acc.GetRefreshToken());
                await smtp.AuthenticateAsync(new SaslMechanismOAuth2(acc.Email, res.AccessToken));
                break;
            }
            case AccountProvider.OutlookOAuth:
            {
                var token = await AcquireOutlookTokenAsync(acc, false);
                Exception? last = null;
                foreach (var u in UserCandidates(acc))
                {
                    try { await smtp.AuthenticateAsync(new SaslMechanismOAuth2(u, token)); return; }
                    catch (AuthenticationException ex) { last = ex; }
                }
                throw new InvalidOperationException("SMTP-aanmelding bij Microsoft 365 mislukt (SMTP AUTH kan uitgeschakeld zijn voor uw tenant): " + last?.Message);
            }
            default:
                await smtp.AuthenticateAsync(acc.Email, acc.GetPassword());
                break;
        }
    }

    // ---------- IDLE / reconnect ----------

    public void StartIdle(AccountInfo acc)
    {
        if (!Db.Settings.EnablePush) return;
        var s = Session(acc);
        try { s.IdleCts?.Cancel(); } catch { }
        var cts = new CancellationTokenSource();
        s.IdleCts = cts;
        var token = cts.Token;

        _ = Task.Run(async () =>
        {
            int backoff = 5;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await ConnectImapAsync(s.IdleClient, acc, false, token);
                    var inbox = s.IdleClient.Inbox;
                    await inbox.OpenAsync(FolderAccess.ReadOnly, token);

                    EventHandler<EventArgs> handler = (_, _) => InboxChanged?.Invoke(acc.Id);
                    inbox.CountChanged += handler;
                    try
                    {
                        using var done = CancellationTokenSource.CreateLinkedTokenSource(token);
                        done.CancelAfter(TimeSpan.FromMinutes(9));
                        await s.IdleClient.IdleAsync(done.Token, token);
                    }
                    finally { inbox.CountChanged -= handler; }
                    backoff = 5;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    App.LogCrash("Idle " + acc.Email, ex);
                    try { if (s.IdleClient.IsConnected) await s.IdleClient.DisconnectAsync(false); } catch { }
                    try { await Task.Delay(TimeSpan.FromSeconds(backoff), token); } catch { break; }
                    backoff = Math.Min(backoff * 2, 120);
                }
            }
        }, token);
    }

    public bool IsAnyDisconnected() => _sessions.Values.Any(x => !x.MainClient.IsConnected && (DateTime.UtcNow - x.LastFail).TotalMinutes > 3);

    /// <summary>Reconnects only dead main connections in place; folders are looked up by FullName on every call, so nothing needs re-binding.</summary>
    public async Task<List<AccountInfo>> ReconnectDeadAsync()
    {
        var revived = new List<AccountInfo>();
        foreach (var s in _sessions.Values.Where(x => !x.MainClient.IsConnected && (DateTime.UtcNow - x.LastFail).TotalMinutes > 3).ToList())
        {
            try
            {
                await WithMain(s.Account, c => Task.FromResult(true));
                s.SyncState.Clear();
                StartIdle(s.Account);
                revived.Add(s.Account);
            }
            catch (Exception ex) { s.LastFail = DateTime.UtcNow; App.LogCrash("Reconnect " + s.Account.Email, ex); }
        }
        return revived;
    }

    public void Dispose()
    {
        foreach (var s in _sessions.Values) s.Dispose();
        _sessions.Clear();
    }
}

