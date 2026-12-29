using MailMind.Web.Domain;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MailMind.Web.Infrastructure.Outlook;

public sealed class GraphInboxClient(HttpClient http)
{
    private const string Root = "https://graph.microsoft.com/v1.0/me/";
    private Dictionary<string, string>? folders;
    public void Clear() => folders = null;

    private async Task<Page<T>> Fetch<T>(string url, string token, CancellationToken cancellation)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.Host != "graph.microsoft.com" || !uri.IsDefaultPort || uri.UserInfo.Length > 0)
            throw new JsonException();

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request, cancellation);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<Page<T>>(cancellationToken: cancellation);
        if (result?.Value == null || result.Next == url) throw new JsonException();
        return result;
    }

    private async Task<Dictionary<string, string>> Catalog(string token, CancellationToken cancellation)
    {
        var all = new Dictionary<string, Folder>();
        string? url = Root + "mailFolders/delta";
        do
        {
            var page = await Fetch<Folder>(url, token, cancellation);
            foreach (var f in page.Value)
                if (f?.Id != null && !string.IsNullOrWhiteSpace(f.DisplayName)) all[f.Id] = f;
            url = page.Next;
        } while (url != null);

        string PathFor(Folder f)
        {
            var names = new Stack<string>();
            var seen = new HashSet<string>();
            while (seen.Add(f.Id))
            {
                names.Push(f.DisplayName);
                if (f.ParentFolderId == null || !all.TryGetValue(f.ParentFolderId, out var parent)) break;
                f = parent;
            }
            return string.Join(" / ", names);
        }
        return all.ToDictionary(pair => pair.Key, pair => PathFor(pair.Value));
    }

    private static string Start(MailQuery query, bool useFilter)
    {
        var path = query.FolderId == "" ? "" : $"mailFolders/{Uri.EscapeDataString(query.FolderId)}/";
        var batch = query.Sender.Length > 0 || !useFilter ? 100 : query.Size;
        var url = $"{Root}{path}messages?$top={batch}&$orderby=receivedDateTime%20desc" +
            "&$select=id,from,subject,bodyPreview,receivedDateTime,parentFolderId";
        if (!useFilter || query.Subject.Length == 0) return url;
        var subject = query.Subject.Replace("'", "''");
        return url + "&$filter=" + Uri.EscapeDataString(
            $"receivedDateTime ge 0001-01-01T00:00:00Z and contains(subject,'{subject}')");
    }

    public async Task<MailPage> ReadAsync(string token, MailQuery query, MailCursor? cursor, CancellationToken cancellation)
    {
        if (query.Size is not (10 or 25 or 50 or 100)) throw new ArgumentOutOfRangeException(nameof(query));
        if (folders == null || (cursor == null && query == new MailQuery()))
            folders = await Catalog(token, cancellation);
        var catalog = folders;
        var matches = new List<Mail>(cursor?.Remainder ?? []);
        string? url = cursor == null ? Start(query, true) : cursor.NextUrl;
        bool fallback = false;
        var ids = matches.Select(m => m.Id).ToHashSet();
        while (url != null && (matches.Count < query.Size ||
            (matches.Count == query.Size && (query.Sender.Length > 0 || fallback))))
        {
            Page<Message> page;
            try { page = await Fetch<Message>(url, token, cancellation); }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.BadRequest &&
                query.Subject.Length > 0 && cursor == null && !fallback && url == Start(query, true))
            {
                // Some Outlook stores reject combined filter/orderby. Scan the ordered feed instead.
                fallback = true;
                url = Start(query, false);
                continue;
            }
            foreach (var row in page.Value)
            {
                if (string.IsNullOrWhiteSpace(row?.Id) || !ids.Add(row.Id)) throw new JsonException();
                var address = row.From?.EmailAddress?.Address;
                var from = Display(row.From?.EmailAddress?.Name, Display(address, "Remitente desconocido"));
                var subject = Display(row.Subject, "(Sin asunto)");
                if (!subject.Contains(query.Subject, StringComparison.OrdinalIgnoreCase) ||
                    !(from.Contains(query.Sender, StringComparison.OrdinalIgnoreCase) ||
                      address?.Contains(query.Sender, StringComparison.OrdinalIgnoreCase) == true)) continue;
                matches.Add(new Mail(row.Id, "Outlook", from, subject, row.BodyPreview?.Trim() ?? "",
                    row.ReceivedDateTime, address, catalog.GetValueOrDefault(row.ParentFolderId ?? "", "Sin carpeta")));
            }
            url = page.Next;
        }
        var next = matches.Count > query.Size || url != null
            ? new MailCursor(url, matches.Skip(query.Size).ToArray()) : null;
        return new MailPage(matches.Take(query.Size).ToArray(), next, catalog);
    }

    private static string Display(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private sealed record Page<T>(T[] Value, [property: JsonPropertyName("@odata.nextLink")] string? Next);
    private sealed record Folder(string Id, string DisplayName, string? ParentFolderId);
    private sealed record Message(string? Id, Sender? From, string? Subject, string? BodyPreview, DateTimeOffset? ReceivedDateTime, string? ParentFolderId);
    private sealed record Sender(GraphAddress? EmailAddress);
    private sealed record GraphAddress(string? Address, string? Name);
}
