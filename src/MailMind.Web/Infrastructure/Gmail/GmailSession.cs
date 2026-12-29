using MailMind.Web.Infrastructure.Sessions;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;
using MailMind.Web.Application.Services;
using System.Text.Json;

namespace MailMind.Web.Infrastructure.Gmail;

internal sealed class GmailSession(IConfiguration configuration, SessionVault vault)
{
    private UserCredential? credential;
    private const string Scope = "https://www.googleapis.com/auth/gmail.readonly";
    private string? savedRefresh;
    public void Disconnect() { savedRefresh = null; credential = null; }

    public async Task<bool> RestoreAsync(CancellationToken ct)
    {
        savedRefresh = await vault.ReadAsync("Gmail");
        ct.ThrowIfCancellationRequested();
        return !string.IsNullOrEmpty(savedRefresh);
    }

    public async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (credential is null)
        {
            var path = configuration["Gmail:CredentialsPath"] ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "mailmind", "gmail-oauth.json");
            if (!File.Exists(path))
                throw new InboxException("Falta el cliente OAuth de Gmail. Guardá el JSON de escritorio en ~/.config/mailmind/gmail-oauth.json o configurá Gmail__CredentialsPath.");
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path, ct));
            if (json.RootElement.ValueKind != JsonValueKind.Object ||
                !json.RootElement.TryGetProperty("installed", out var app) || app.ValueKind != JsonValueKind.Object ||
                !app.TryGetProperty("client_id", out var id) || id.ValueKind != JsonValueKind.String ||
                !app.TryGetProperty("client_secret", out var secret) || secret.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(secret.GetString()) || id.GetString()?.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) != true)
                throw new InboxException("Seleccioná un JSON de cliente OAuth de escritorio de Google.");
            var initializer = new GoogleAuthorizationCodeFlow.Initializer
            {
                Prompt = savedRefresh == null ? "consent" : null,
                ClientSecrets = new ClientSecrets { ClientId = id.GetString(), ClientSecret = secret.GetString() }
            };
            if (savedRefresh != null)
            {
                initializer.Scopes = [Scope];
                initializer.DataStore = new NullDataStore();
                credential = new UserCredential(new GoogleAuthorizationCodeFlow(initializer), "mailmind",
                    new TokenResponse { RefreshToken = savedRefresh });
            }
            else
            {
                credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(initializer, [Scope],
                    "mailmind", true, ct, new NullDataStore());
            }
        }
        var access = await credential.GetAccessTokenForRequestAsync(cancellationToken: ct);
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrEmpty(credential.Token.RefreshToken) && savedRefresh == null)
        {
            Disconnect();
            throw new InboxException("Google no entregó un token de renovación. Volvé a autorizar Gmail.");
        }
        if (credential.Token.RefreshToken is { Length: > 0 } refresh && refresh != savedRefresh)
        {
            await vault.SaveAsync("Gmail", refresh);
            savedRefresh = refresh;
        }
        return access;
    }
}
