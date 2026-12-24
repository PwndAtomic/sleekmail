namespace SleekMail;

public static class GoogleAuth
{
    private const string AuthUrl = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenUrl = "https://oauth2.googleapis.com/token";
    private const string Scope = "https://mail.google.com/";

    public static Task<OAuthTokenResult> SignInAsync(string emailHint)
    {
        if (string.IsNullOrWhiteSpace(Db.Settings.GoogleClientId))
            throw new InvalidOperationException("Vul eerst een Google OAuth Client ID in via Instellingen > Algemeen.");
        return OAuth2.AuthorizePkceAsync(AuthUrl, TokenUrl, Db.Settings.GoogleClientId.Trim(), Db.Settings.GoogleClientSecret.Trim(), Scope, emailHint);
    }

    public static async Task<string> GetAccessTokenAsync(AccountInfo acc)
    {
        var rt = acc.GetRefreshToken();
        if (string.IsNullOrWhiteSpace(rt))
            throw new InvalidOperationException("Geen Google-token opgeslagen. Voeg het account opnieuw toe.");
        var res = await OAuth2.RefreshTokenAsync(TokenUrl, Db.Settings.GoogleClientId.Trim(), Db.Settings.GoogleClientSecret.Trim(), rt);
        if (!string.IsNullOrWhiteSpace(res.RefreshToken) && res.RefreshToken != rt)
        {
            acc.SetRefreshToken(res.RefreshToken);
            Db.Save();
        }
        return res.AccessToken;
    }
}
