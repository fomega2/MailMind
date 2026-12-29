using MailMind.Web.Domain;

namespace MailMind.Web.Application.Interfaces;

public interface IInboxProvider
{
    Task<MailPage> GetInboxAsync(MailQuery query, MailCursor? cursor, CancellationToken cancellation);
    void Disconnect();
}
