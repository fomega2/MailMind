using Google.Apis.Auth.OAuth2.Responses;
using MailMind.Web.Application.Interfaces;
using MailMind.Web.Application.Services;
using MailMind.Web.Domain;
using System.Text.Json;

namespace MailMind.Web.Infrastructure.Gmail;

internal sealed class GmailProvider(GmailSession session, GmailClient client) : IInboxProvider
{
    public void Disconnect()
    {
        session.Disconnect();
        client.Clear();
    }

    public async Task<MailPage> GetInboxAsync(MailQuery query, MailCursor? cursor, CancellationToken cancellation)
    {
        try
        {
            var token = await session.GetTokenAsync(cancellation);
            return await client.ReadAsync(token, query, cursor, cancellation);
        }
        catch (Exception ex) when (ex is TokenResponseException or Google.GoogleApiException ||
            ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized })
        {
            Disconnect();
            throw new InboxException("Google no completó la autorización. Revisá el usuario de prueba y volvé a conectar Gmail.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException or UnauthorizedAccessException
            or System.Net.HttpListenerException or System.ComponentModel.Win32Exception)
        {
            throw new InboxException("No se pudo leer Gmail. Verificá el archivo OAuth, la conexión y que Gmail API esté habilitada.");
        }
    }
}
