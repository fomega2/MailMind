using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;
using MailMind.Web.Application.Services;
using System.Text.Json;

namespace MailMind.Web.Infrastructure.Gmail;

internal sealed class GmailSession(IConfiguration configuration)
{
    private UserCredential? credential;
    private const string Scope = "https://www.googleapis.com/auth/gmail.readonly";
    public void Disconnect() => credential = null;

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
                ClientSecrets = new ClientSecrets { ClientId = id.GetString(), ClientSecret = secret.GetString() }
            };
            credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(initializer, [Scope],
                "mailmind", true, ct, new NullDataStore());
        }
        return await credential.GetAccessTokenForRequestAsync(cancellationToken: ct);
    }
}
