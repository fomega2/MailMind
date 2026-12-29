using MailMind.Web.Domain;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text.Json;

namespace MailMind.Web.Infrastructure.Gmail;

public sealed class GmailClient(HttpClient http)
{
    private const string Root = "https://gmail.googleapis.com/gmail/v1/users/me/";
    private Dictionary<string, string>? labels;
    public void Clear() => labels = null;

    private async Task<T> Get<T>(string path, string token, CancellationToken ct) where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Root + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct) ?? throw new JsonException();
    }

    public async Task<MailPage> ReadAsync(string token, MailQuery query, MailCursor? cursor, CancellationToken ct)
    {
        if (query.Size is not (10 or 25 or 50 or 100)) throw new ArgumentOutOfRangeException(nameof(query));
        if (labels == null || cursor == null)
        {
            var catalog = await Get<Catalog>("labels?fields=labels(id,name)", token, ct);
            labels = (catalog.Labels ?? []).ToDictionary(l => l.Id, l => Localize(l.Name));
        }
        var names = labels;
        var path = $"messages?maxResults={query.Size}&includeSpamTrash=true&fields=messages(id),nextPageToken";
        if (cursor?.NextUrl is { Length: > 0 } next) path += "&pageToken=" + Uri.EscapeDataString(next);
        if (query.FolderId.Length > 0) path += "&labelIds=" + Uri.EscapeDataString(query.FolderId);
        var terms = new List<string>();
        if (query.Subject.Length > 0) terms.Add($"subject:\"{Phrase(query.Subject)}\"");
        if (query.Sender.Length > 0) terms.Add($"from:\"{Phrase(query.Sender)}\"");
        if (terms.Count > 0) path += "&q=" + Uri.EscapeDataString(string.Join(" ", terms));
        var result = await Get<MessageList>(path, token, ct);
        var ids = (result.Messages ?? []).Select(m => m.Id).Distinct().ToArray();
        var rows = new Mail[ids.Length];
        await Parallel.ForEachAsync(Enumerable.Range(0, ids.Length),
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, async (i, cancel) =>
        {
            var item = await Get<Message>("messages/" + Uri.EscapeDataString(ids[i]) +
                "?format=metadata&metadataHeaders=From&metadataHeaders=Subject&fields=id,labelIds,snippet,internalDate,payload(headers)", token, cancel);
            string Header(string name) => item.Payload?.Headers?.FirstOrDefault(h =>
                string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase))?.Value?.Trim() ?? "";
            var raw = Header("From");
            MailAddress.TryCreate(raw, out var address);
            var sender = !string.IsNullOrWhiteSpace(address?.DisplayName) ? address.DisplayName :
                raw.Length == 0 ? "Remitente desconocido" : raw;
            var subject = Header("Subject");
            var tags = (item.LabelIds ?? []).Select(id => names.GetValueOrDefault(id, id));
            var folder = string.Join(", ", tags);
            var time = long.TryParse(item.InternalDate, out var ms) && ms is >= 0 and <= 253402300799999
                ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : (DateTimeOffset?)null;
            rows[i] = new Mail("gmail:" + ids[i], "Gmail", sender, subject.Length > 0 ? subject : "(Sin asunto)",
                System.Net.WebUtility.HtmlDecode(item.Snippet ?? ""), time, address?.Address,
                folder.Length == 0 ? "Sin etiquetas" : folder);
        });
        return new MailPage(rows, string.IsNullOrEmpty(result.NextPageToken) ? null : new MailCursor(result.NextPageToken, []), names);
    }

    private static string Phrase(string value) => value.Replace('"', ' ').Replace('\\', ' ').Trim();
    private static string Localize(string name) => name switch
    {
        "INBOX" => "Recibidos", "SENT" => "Enviados", "TRASH" => "Papelera", "DRAFT" => "Borradores",
        "UNREAD" => "No leídos", "STARRED" => "Destacados de Gmail", "IMPORTANT" => "Importantes",
        "SPAM" => "Spam", _ => name
    };
    private sealed record Catalog(Label[]? Labels);
    private sealed record Label(string Id, string Name);
    private sealed record MessageList(Reference[]? Messages, string? NextPageToken);
    private sealed record Reference(string Id);
    private sealed record Message(string[]? LabelIds, string? Snippet, string? InternalDate, Payload? Payload);
    private sealed record Payload(Header[]? Headers);
    private sealed record Header(string Name, string Value);
}
