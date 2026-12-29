using MailMind.Web.Application.Interfaces;
using MailMind.Web.Application.Services;
using MailMind.Web.Domain;
using System.Text.Json;

namespace MailMind.Web.Infrastructure.Outlook;

internal sealed class OutlookProvider(OutlookSession session, GraphInboxClient graph) : IInboxProvider
{
    public Task<bool> RestoreAsync(CancellationToken ct) => session.RestoreAsync(ct);

    public void Disconnect() { session.Disconnect(); graph.Clear(); }

    public async Task<MailPage> GetInboxAsync(MailQuery query, MailCursor? cursor, CancellationToken cancellation)
    {
        try
        {
            var token = await session.GetTokenAsync(cancellation);
            return await graph.ReadAsync(token, query, cursor, cancellation);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            throw new InboxException("No se pudo leer la bandeja de Outlook. Intentá de nuevo.");
        }
    }
}
