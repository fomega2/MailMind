using MailMind.Web.Application.Interfaces;
using MailMind.Web.Domain;

namespace MailMind.Web.Application.Services;

public sealed class InboxService(IInboxProvider provider)
{
    private readonly List<MailCursor?> history = [];
    public MailPage? Page { get; private set; }
    public IReadOnlyList<Mail>? Messages => Page?.Messages;
    public MailQuery Query { get; private set; } = new();
    public int Number => history.Count;

    public async Task RestoreAsync(CancellationToken ct)
    {
        if (Page == null && await provider.RestoreAsync(ct)) await RefreshAsync(ct);
    }

    public Task RefreshAsync(CancellationToken cancellation) => LoadAsync(Query, 0, cancellation);

    public async Task LoadAsync(MailQuery query, int direction, CancellationToken cancellation)
    {
        if (query.Size is not (10 or 25 or 50 or 100)) throw new ArgumentOutOfRangeException(nameof(query));
        if (query != Query) direction = 0;
        if (direction > 0 && Page?.Next == null || direction < 0 && Number < 2) return;
        var cursor = direction switch { > 0 => Page?.Next, < 0 => history[^2], _ => null };
        var page = await provider.GetInboxAsync(query, cursor, cancellation);
        cancellation.ThrowIfCancellationRequested();
        if (direction == 0) history.Clear();
        if (direction < 0) history.RemoveAt(Number - 1);
        else history.Add(cursor);
        Query = query;
        Page = page;
    }

    public void Disconnect()
    {
        history.Clear();
        Page = null;
        Query = new();
        provider.Disconnect();
    }

    public static Mail[] Filter(IEnumerable<Mail> messages, string source, string query)
    {
        var term = query.Trim();
        return messages.Where(m => (source == "Todos" || source == m.Provider) &&
            (m.Address?.Contains(term, StringComparison.OrdinalIgnoreCase) == true || m.From.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             m.Subject.Contains(term, StringComparison.OrdinalIgnoreCase) ||
             m.Body.Contains(term, StringComparison.OrdinalIgnoreCase))).ToArray();
    }
}
