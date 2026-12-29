using MailMind.Web.Application.Services;
using Microsoft.Identity.Client;
using System.Text.RegularExpressions;

namespace MailMind.Web.Infrastructure.Outlook;

internal sealed class OutlookSession(IConfiguration configuration)
{
    private IPublicClientApplication? client;
    private IAccount? account;
    private static readonly string[] Scopes = ["https://graph.microsoft.com/Mail.Read"];

    public void Disconnect()
    {
        account = null;
        client = null;
    }

    public async Task<string> GetTokenAsync(CancellationToken cancellation)
    {
        if (!Guid.TryParse(configuration["Outlook:ClientId"], out var id))
            throw new InboxException("Falta configurar Outlook:ClientId. Consultá el README de MailMind.");

        try
        {
            client ??= PublicClientApplicationBuilder.Create(id.ToString())
                .WithAuthority(AzureCloudInstance.AzurePublic, AadAuthorityAudience.PersonalMicrosoftAccount)
                .WithRedirectUri("http://localhost").Build();

            var result = account is null
                ? await client.AcquireTokenInteractive(Scopes).WithUseEmbeddedWebView(false).ExecuteAsync(cancellation)
                : await client.AcquireTokenSilent(Scopes, account).ExecuteAsync(cancellation);
            cancellation.ThrowIfCancellationRequested();
            account = result.Account;
            return result.AccessToken;
        }
        catch (MsalException ex)
        {
            Disconnect();
            cancellation.ThrowIfCancellationRequested();
            var code = Regex.IsMatch(ex.ErrorCode ?? "", @"^[a-zA-Z0-9_-]{1,60}$") ? ex.ErrorCode : "msal_error";
            var detail = Regex.Match(ex.Message, @"AADSTS[0-9]+").Value;
            var reference = Guid.TryParse(ex.CorrelationId, out var correlation) ? $" Referencia {correlation}." : "";
            throw new InboxException($"Microsoft no completó el acceso ({code} {detail}).{reference} Volvé a conectar Outlook.");
        }
    }
}
