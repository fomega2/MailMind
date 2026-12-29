using MailMind.Web.Application.Interfaces;
using MailMind.Web.Domain;

namespace MailMind.Web.Application.Services;

public sealed class UnifiedProvider(IInboxProvider outlook, IInboxProvider gmail) : IInboxProvider
{
    private IReadOnlyDictionary<string, string> catalog = new Dictionary<string, string>();
    public void Disconnect() => catalog = new Dictionary<string, string>();

    public async Task<MailPage> GetInboxAsync(MailQuery query, MailCursor? cursor, CancellationToken ct)
    {
        var state = cursor?.Merge;
        var left = FillAsync("Outlook", outlook, state?.Outlook, query, ct);
        var right = FillAsync("Gmail", gmail, state?.Gmail, query, ct);
        await Task.WhenAll(left, right);
        var a = await left;
        var b = await right;
        if (state != null) catalog = state.Folders;
        else if (query.FolderId == "")
            catalog = a.Folders.Concat(b.Folders).ToDictionary(p => p.Key, p => p.Value);

        // Merge two descending streams. Keep unread rows alongside each provider's opaque continuation.
        var sorted = a.Feed.Pending.Concat(b.Feed.Pending)
            .OrderByDescending(m => m.Received).Take(query.Size).ToArray();
        var used = sorted.Count(m => m.Provider == "Outlook");
        var outlookRest = a.Feed with { Pending = a.Feed.Pending.Skip(used).ToArray() };
        var gmailRest = b.Feed with { Pending = b.Feed.Pending.Skip(sorted.Length - used).ToArray() };
        var more = outlookRest.Pending.Length + gmailRest.Pending.Length > 0 ||
            outlookRest.Next != null || gmailRest.Next != null;
        return new MailPage(sorted, more ? new MailCursor(null, [], new(outlookRest, gmailRest, catalog)) : null, catalog);
    }

    private static async Task<(FeedState Feed, Dictionary<string, string> Folders)> FillAsync(
        string name, IInboxProvider source, FeedState? prior, MailQuery query, CancellationToken ct)
    {
        var prefix = name + ":";
        var folders = new Dictionary<string, string>();
        if (query.FolderId.Length > 0 && !query.FolderId.StartsWith(prefix, StringComparison.Ordinal))
            return (new FeedState([], null), folders);
        var local = query with { FolderId = query.FolderId.Length == 0 ? "" : query.FolderId[prefix.Length..] };
        var pending = new List<Mail>(prior?.Pending ?? []);
        var next = prior?.Next;
        while (pending.Count < query.Size && (prior == null || next != null))
        {
            ct.ThrowIfCancellationRequested();
            var page = await source.GetInboxAsync(local, next, ct);
            foreach (var pair in page.Folders) folders[prefix + pair.Key] = $"{name} · {pair.Value}";
            pending.AddRange(page.Messages);
            next = page.Next;
            if (next == null) break;
        }
        return (new FeedState(pending.OrderByDescending(m => m.Received).ToArray(), next), folders);
    }
}
