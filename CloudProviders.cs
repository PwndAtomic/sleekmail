using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SleekMail;

// ====================================================================== Google sign-in (Drive)
public static class GoogleAccess
{
    private const string AuthUrl = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    // One broad scope instead of drive.readonly + drive.file: with several scopes Google lets the user untick some of them,
    // which gives a 403 "insufficientPermissions" on later requests.
    public const string DriveScope = "https://www.googleapis.com/auth/drive";

    private static string _token = "";
    private static DateTime _expires = DateTime.MinValue;

    public static void Disconnect()
    {
        Db.Settings.GoogleDriveToken2 = "";
        _token = ""; _expires = DateTime.MinValue;
        Db.Save();
    }

    public static async Task<string> GetTokenAsync()
    {
        if (!string.IsNullOrEmpty(_token) && _expires > DateTime.UtcNow.AddMinutes(1)) return _token;

        var s = Db.Settings;
        if (string.IsNullOrWhiteSpace(s.GoogleClientId))
            throw new InvalidOperationException("Vul eerst een Google OAuth Client ID in via Instellingen > Algemeen.");
        string id = s.GoogleClientId.Trim(), secret = s.GoogleClientSecret.Trim();

        OAuthTokenResult? res = null;
        var stored = Db.Unprotect(s.GoogleDriveToken2);
        if (!string.IsNullOrEmpty(stored))
        {
            try { res = await OAuth2.RefreshTokenAsync(TokenUrl, id, secret, stored); }
            catch (Exception ex) { App.LogCrash("GoogleRefresh", ex); }
        }
        if (res == null)
        {
            res = await OAuth2.AuthorizePkceAsync(AuthUrl, TokenUrl, id, secret, DriveScope, null);
            if (!string.IsNullOrEmpty(res.RefreshToken))
            {
                s.GoogleDriveToken2 = Db.Protect(res.RefreshToken);
                Db.Save();
            }
        }
        _token = res.AccessToken;
        _expires = DateTime.UtcNow.AddSeconds(Math.Max(60, res.ExpiresIn));
        return _token;
    }
}

// ====================================================================== provider abstraction
public record CloudItem(string Id, string Name, bool IsFolder, long Size, DateTime? Modified, string Mime, string? ThumbUrl = null);

public interface ICloudProvider
{
    string Title { get; }
    string RootId { get; }
    Task<List<CloudItem>> ListAsync(string folderId, CancellationToken ct);
    Task DownloadAsync(CloudItem item, Stream dest, CancellationToken ct);
    Task UploadAsync(string folderId, string localPath, CancellationToken ct);
    Task CreateFolderAsync(string parentId, string name, CancellationToken ct);
    Task<byte[]?> GetThumbnailAsync(CloudItem item, int px, CancellationToken ct) => Task.FromResult<byte[]?>(null);
}

public class DriveProvider : ICloudProvider
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };
    public string Title => "Google Drive";
    public string RootId => "root";
    private const string Api = "https://www.googleapis.com/drive/v3/";

    /// <summary>Turns Google's JSON error into something that tells you what to fix.</summary>
    private static string Friendly(HttpStatusCode status, string body, out bool permissionProblem)
    {
        permissionProblem = false;
        string message = body, reason = "", activation = "";
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err))
            {
                if (err.ValueKind == JsonValueKind.Object)
                {
                    if (err.TryGetProperty("message", out var m)) message = m.GetString() ?? message;
                    if (err.TryGetProperty("errors", out var errs) && errs.ValueKind == JsonValueKind.Array && errs.GetArrayLength() > 0 &&
                        errs[0].TryGetProperty("reason", out var r)) reason = r.GetString() ?? "";
                    if (err.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
                        foreach (var d in details.EnumerateArray())
                        {
                            if (d.TryGetProperty("reason", out var dr) && string.IsNullOrEmpty(reason)) reason = dr.GetString() ?? "";
                            if (d.TryGetProperty("metadata", out var md) && md.ValueKind == JsonValueKind.Object && md.TryGetProperty("activationUrl", out var au))
                                activation = au.GetString() ?? "";
                        }
                }
            }
        }
        catch { }

        if (reason is "accessNotConfigured" or "SERVICE_DISABLED" || message.Contains("has not been used in project", StringComparison.OrdinalIgnoreCase))
            return "De Google Drive API staat niet aan in je Google Cloud-project. Open " +
                   (string.IsNullOrEmpty(activation) ? "https://console.cloud.google.com/apis/library/drive.googleapis.com" : activation) +
                   " in hetzelfde project als je OAuth client-ID, klik op 'Inschakelen', wacht een minuut en probeer opnieuw.";
        bool scopeProblem = reason is "insufficientPermissions" or "ACCESS_TOKEN_SCOPE_INSUFFICIENT"
            || (status == HttpStatusCode.Forbidden && message.Contains("insufficient authentication scopes", StringComparison.OrdinalIgnoreCase));
        if (scopeProblem)
        {
            permissionProblem = true;
            return "Niet alle Drive-rechten zijn toegestaan. SleekMail vraagt opnieuw om toestemming: vink bij het inloggen alle rechten aan.";
        }
        if (reason is "rateLimitExceeded" or "userRateLimitExceeded" or "quotaExceeded")
            return "Google beperkt tijdelijk het aantal aanvragen. Wacht even en probeer opnieuw.";
        if (reason == "appNotAuthorizedToFile" || reason == "insufficientFilePermissions")
            return "Je hebt geen schrijfrechten op dit bestand of deze map.";
        if (status == HttpStatusCode.Unauthorized) permissionProblem = true;
        return "Google Drive (" + (int)status + "): " + message;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpMethod m, string url, Func<HttpContent?>? content, CancellationToken ct, HttpCompletionOption opt = HttpCompletionOption.ResponseContentRead)
    {
        for (int attempt = 0; ; attempt++)
        {
            var token = await GoogleAccess.GetTokenAsync();
            using var req = new HttpRequestMessage(m, url) { Content = content?.Invoke() };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var resp = await Http.SendAsync(req, opt, ct);
            if (resp.IsSuccessStatusCode) return resp;

            var body = await resp.Content.ReadAsStringAsync(ct);
            var status = resp.StatusCode;
            resp.Dispose();
            var msg = Friendly(status, body, out bool perm);
            if (perm && attempt == 0)
            {
                GoogleAccess.Disconnect();      // forget the token and ask for consent again
                continue;
            }
            throw new InvalidOperationException(msg);
        }
    }

    public async Task<List<CloudItem>> ListAsync(string folderId, CancellationToken ct)
    {
        var result = new List<CloudItem>();
        string? page = null;
        do
        {
            var url = Api + "files?q=" + Uri.EscapeDataString("'" + folderId + "' in parents and trashed=false") +
                      "&fields=" + Uri.EscapeDataString("nextPageToken,files(id,name,mimeType,size,modifiedTime,thumbnailLink)") +
                      "&pageSize=200&orderBy=" + Uri.EscapeDataString("folder,name") +
                      "&supportsAllDrives=true&includeItemsFromAllDrives=true" +
                      (page != null ? "&pageToken=" + Uri.EscapeDataString(page) : "");
            using var resp = await SendAsync(HttpMethod.Get, url, null, ct);
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            page = doc.RootElement.TryGetProperty("nextPageToken", out var np) ? np.GetString() : null;
            if (!doc.RootElement.TryGetProperty("files", out var files)) break;
            foreach (var f in files.EnumerateArray())
            {
                var mime = f.TryGetProperty("mimeType", out var m) ? m.GetString() ?? "" : "";
                long size = f.TryGetProperty("size", out var sz) && long.TryParse(sz.GetString(), out var n) ? n : 0;
                DateTime? mod = f.TryGetProperty("modifiedTime", out var mt) && DateTime.TryParse(mt.GetString(), out var d) ? d.ToLocalTime() : null;
                var thumb = f.TryGetProperty("thumbnailLink", out var tl) ? tl.GetString() : null;
                result.Add(new CloudItem(f.GetProperty("id").GetString() ?? "", f.GetProperty("name").GetString() ?? "", mime == "application/vnd.google-apps.folder", size, mod, mime, thumb));
            }
        }
        while (page != null);
        return result;
    }

    public async Task<byte[]?> GetThumbnailAsync(CloudItem item, int px, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(item.ThumbUrl)) return null;
        var url = System.Text.RegularExpressions.Regex.IsMatch(item.ThumbUrl, @"=s\d+$")
            ? System.Text.RegularExpressions.Regex.Replace(item.ThumbUrl, @"=s\d+$", "=s" + px)
            : item.ThumbUrl + "=s" + px;
        try
        {
            var token = await GoogleAccess.GetTokenAsync();
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resp = await Http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
            {
                // some thumbnail links work without credentials
                using var plain = await Http.GetAsync(url, ct);
                return plain.IsSuccessStatusCode ? await plain.Content.ReadAsByteArrayAsync(ct) : null;
            }
            return await resp.Content.ReadAsByteArrayAsync(ct);
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }

    public async Task DownloadAsync(CloudItem item, Stream dest, CancellationToken ct)
    {
        string url = item.Mime.StartsWith("application/vnd.google-apps.", StringComparison.Ordinal)
            ? Api + "files/" + item.Id + "/export?mimeType=" + Uri.EscapeDataString("application/pdf")
            : Api + "files/" + item.Id + "?alt=media&supportsAllDrives=true";
        using var resp = await SendAsync(HttpMethod.Get, url, null, ct, HttpCompletionOption.ResponseHeadersRead);
        await resp.Content.CopyToAsync(dest, ct);
    }

    public async Task UploadAsync(string folderId, string localPath, CancellationToken ct)
    {
        var meta = JsonSerializer.Serialize(new { name = Path.GetFileName(localPath), parents = new[] { folderId } });
        using var resp = await SendAsync(HttpMethod.Post, "https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&supportsAllDrives=true", () =>
        {
            var content = new MultipartContent("related", "sleekmail-" + Guid.NewGuid().ToString("N"));
            content.Add(new StringContent(meta, Encoding.UTF8, "application/json"));
            var file = new StreamContent(File.OpenRead(localPath));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            content.Add(file);
            return content;
        }, ct);
    }

    public async Task CreateFolderAsync(string parentId, string name, CancellationToken ct)
    {
        var meta = JsonSerializer.Serialize(new { name, mimeType = "application/vnd.google-apps.folder", parents = new[] { parentId } });
        using var resp = await SendAsync(HttpMethod.Post, Api + "files?supportsAllDrives=true", () => new StringContent(meta, Encoding.UTF8, "application/json"), ct);
    }
}
