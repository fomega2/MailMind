using MailMind.Web.Infrastructure.Sessions;
using MailMind.Web.Application.Services;
using Microsoft.Identity.Client;
using System.Text.RegularExpressions;

namespace MailMind.Web.Infrastructure.Outlook;

internal sealed class OutlookSession(IConfiguration configuration, SessionVault vault)
{
    private IPublicClientApplication? client;
    private IAccount? account;
    private byte[]? cache;
    private bool changed;
    private static readonly string[] Scopes = ["https://graph.microsoft.com/Mail.Read"];

    public async Task<bool> RestoreAsync(CancellationToken ct)
    {
        var data = await vault.ReadAsync("Outlook");
        if (data == null) return false;
        try
        {
            client = CreateClient();
            cache = Convert.FromBase64String(data);
            account = (await client.GetAccountsAsync()).FirstOrDefault();
            ct.ThrowIfCancellationRequested();
            if (account is not null) return true;
        }
        catch (Exception ex) when (ex is FormatException or MsalException) { }
        Disconnect();
        await vault.DeleteAsync("Outlook");
        throw new InboxException("Volvé a iniciar sesión en Outlook.");
    }

    public void Disconnect()
    {
        account = null;
        client = null;
        cache = null;
        changed = false;
    }

    private IPublicClientApplication CreateClient()
    {
        if (!Guid.TryParse(configuration["Outlook:ClientId"], out var id))
            throw new InboxException("Falta configurar Outlook:ClientId. Consultá el README de MailMind.");

        var app = PublicClientApplicationBuilder.Create(id.ToString())
            .WithAuthority(AzureCloudInstance.AzurePublic, AadAuthorityAudience.PersonalMicrosoftAccount)
            .WithRedirectUri("http://localhost").Build();
        app.UserTokenCache.SetBeforeAccess(args =>
        {
            if (cache != null) args.TokenCache.DeserializeMsalV3(cache, shouldClearExistingCache: true);
        });
        app.UserTokenCache.SetAfterAccess(args =>
        {
            if (!args.HasStateChanged) return;
            cache = args.TokenCache.SerializeMsalV3();
            changed = true;
        });
        return app;
    }

    public async Task<string> GetTokenAsync(CancellationToken cancellation)
    {
        try
        {
            client ??= CreateClient();
            var result = account is null
                ? await client.AcquireTokenInteractive(Scopes).WithUseEmbeddedWebView(false).ExecuteAsync(cancellation)
                : await client.AcquireTokenSilent(Scopes, account).ExecuteAsync(cancellation);
            cancellation.ThrowIfCancellationRequested();
            account = result.Account;
            if (changed && cache != null)
            {
                await vault.SaveAsync("Outlook", Convert.ToBase64String(cache));
                changed = false;
            }
            return result.AccessToken;
        }
        catch (MsalException ex)
        {
            if (ex is MsalUiRequiredException)
            {
                Disconnect();
                await vault.DeleteAsync("Outlook");
            }
            cancellation.ThrowIfCancellationRequested();
            var code = Regex.IsMatch(ex.ErrorCode ?? "", @"^[a-zA-Z0-9_-]{1,60}$") ? ex.ErrorCode : "msal_error";
            var detail = Regex.Match(ex.Message, @"AADSTS[0-9]+").Value;
            var reference = Guid.TryParse(ex.CorrelationId, out var correlation) ? $" Referencia {correlation}." : "";
            throw new InboxException($"Microsoft no completó el acceso ({code} {detail}).{reference} Volvé a conectar Outlook.");
        }
    }
}
