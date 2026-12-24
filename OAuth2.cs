using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SleekMail;

public class OAuthTokenResult
{
    public string AccessToken { get; set; } = "";
    public string RefreshToken { get; set; } = "";
    public int ExpiresIn { get; set; }
}

public static class OAuth2
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };

    public static async Task<OAuthTokenResult> AuthorizePkceAsync(string authEndpoint, string tokenEndpoint, string clientId, string clientSecret, string scope, string? loginHint = null)
    {
        if (string.IsNullOrWhiteSpace(authEndpoint) || string.IsNullOrWhiteSpace(tokenEndpoint) || string.IsNullOrWhiteSpace(clientId))
            throw new InvalidOperationException("OAuth-eindpunten en client ID zijn vereist.");

        int port = GetFreePort();
        string redirectUri = "http://127.0.0.1:" + port + "/";
        string verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
        string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        string state = Base64Url(RandomNumberGenerator.GetBytes(16));

        var sb = new StringBuilder();
        sb.Append(authEndpoint).Append(authEndpoint.Contains('?') ? "&" : "?").Append("response_type=code");
        sb.Append("&client_id=").Append(Uri.EscapeDataString(clientId));
        sb.Append("&redirect_uri=").Append(Uri.EscapeDataString(redirectUri));
        sb.Append("&scope=").Append(Uri.EscapeDataString(scope));
        sb.Append("&code_challenge=").Append(Uri.EscapeDataString(challenge));
        sb.Append("&code_challenge_method=S256");
        sb.Append("&state=").Append(Uri.EscapeDataString(state));
        sb.Append("&access_type=offline&prompt=consent");
        if (!string.IsNullOrWhiteSpace(loginHint)) sb.Append("&login_hint=").Append(Uri.EscapeDataString(loginHint));

        using var listener = new HttpListener();
        listener.Prefixes.Add(redirectUri);
        listener.Start();
        Process.Start(new ProcessStartInfo(sb.ToString()) { UseShellExecute = true });

        var ctxTask = listener.GetContextAsync();
        var finished = await Task.WhenAny(ctxTask, Task.Delay(TimeSpan.FromMinutes(3)));
        if (finished != ctxTask)
        {
            listener.Stop();
            throw new TimeoutException("Aanmelding in de browser is niet op tijd afgerond.");
        }
        var ctx = await ctxTask;
        string? code = ctx.Request.QueryString["code"];
        string? returnedState = ctx.Request.QueryString["state"];
        string? error = ctx.Request.QueryString["error"];

        byte[] page = Encoding.UTF8.GetBytes("<html><head><meta charset='utf-8'></head><body style='font-family:Segoe UI;background:#1c1c1e;color:#fff;padding:40px'><h2>Aanmelding ontvangen</h2><p>U kunt dit tabblad sluiten en terugkeren naar SleekMail.</p></body></html>");
        ctx.Response.ContentType = "text/html; charset=utf-8";
        ctx.Response.ContentLength64 = page.Length;
        await ctx.Response.OutputStream.WriteAsync(page);
        ctx.Response.OutputStream.Close();
        listener.Stop();

        if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException("OAuth-fout: " + error);
        if (string.IsNullOrEmpty(code) || returnedState != state) throw new InvalidOperationException("Ongeldige OAuth-respons.");

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirectUri,
            ["client_id"] = clientId,
            ["code_verifier"] = verifier
        };
        if (!string.IsNullOrWhiteSpace(clientSecret)) form["client_secret"] = clientSecret;
        return await PostTokenAsync(tokenEndpoint, form);
    }

    public static async Task<OAuthTokenResult> RefreshTokenAsync(string tokenEndpoint, string clientId, string clientSecret, string refreshToken)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = clientId
        };
        if (!string.IsNullOrWhiteSpace(clientSecret)) form["client_secret"] = clientSecret;
        var res = await PostTokenAsync(tokenEndpoint, form);
        if (string.IsNullOrEmpty(res.RefreshToken)) res.RefreshToken = refreshToken;
        return res;
    }

    private static async Task<OAuthTokenResult> PostTokenAsync(string tokenEndpoint, Dictionary<string, string> form)
    {
        using var resp = await Http.PostAsync(tokenEndpoint, new FormUrlEncodedContent(form));
        var body = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException("Token-aanvraag mislukt (" + (int)resp.StatusCode + "): " + body);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        return new OAuthTokenResult
        {
            AccessToken = root.TryGetProperty("access_token", out var a) ? a.GetString() ?? "" : "",
            RefreshToken = root.TryGetProperty("refresh_token", out var r) ? r.GetString() ?? "" : "",
            ExpiresIn = root.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var sec) ? sec : 3600
        };
    }

    private static int GetFreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
}
