using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;
using MailMind.Web.Infrastructure.Sessions;
using MailMind.Web.Infrastructure.Gmail;
using MailMind.Web.Application.Interfaces;
using MailMind.Web.Application.Services;
using MailMind.Web.Domain;
using MailMind.Web.Infrastructure.Outlook;
using System.Text.Json;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine($"OK · {name}");
}

var handler = new FakeGraph();
using var http = new HttpClient(handler);
var graph = new GraphInboxClient(http);
handler.Json = """
{"value":[{"id":"1","parentFolderId":"f1","subject":" Solicitud ","from":{"emailAddress":{"address":"demo@example.org"}},"bodyPreview":"Ejemplo"},{"id":"2","parentFolderId":"f1","from":null,"subject":null},{"id":"3","parentFolderId":"f2"}]}
""";
var rows = (await graph.ReadAsync("fake", new(), null, default)).Messages;
Check(rows[2].Folder == "Archivo" && handler.Lookups == 1, "Catálogo de carpetas");
Check(rows[0] == new Mail("1","Outlook","demo@example.org","Solicitud","Ejemplo",null,"demo@example.org"), "Mapeo de Graph");
Check(rows[1] == new Mail("2","Outlook","Remitente desconocido","(Sin asunto)",""), "Campos ausentes");
Check(rows[2].Id != rows[1].Id, "Mensajes de contenido idéntico");
handler.Json = """{"value":[]}""";
Check(((await graph.ReadAsync("fake", new(), null, default)).Messages).Length == 0, "Bandeja vacía");
foreach (var json in new[] { "{}", """{"value":[{}]}""", """{"value":[{"id":"1"},{"id":"1"}]}""" })
{
    handler.Json = json;
    try { _ = (await graph.ReadAsync("fake", new(), null, default)).Messages; throw new Exception("Respuesta inválida aceptada"); }
    catch (JsonException) { Console.WriteLine("OK · Respuesta inválida rechazada"); }
}
Check(InboxService.Filter(rows, "Todos", " EJEMPLO ").Length == 1, "Búsqueda");
Check(InboxService.Filter(rows, "Gmail", "").Length == 0, "Proveedor");
var provider = new FakeProvider(rows);
var service = new InboxService(provider);
await service.RefreshAsync(default);
provider.Rows = [];
try { await service.RefreshAsync(new CancellationToken(true)); throw new Exception("Cancelación ignorada"); }
catch (OperationCanceledException) { Check(service.Messages?.Count == 3, "Cancelación conserva la bandeja"); }
await service.LoadAsync(new(), 1, default);
Check(service.Number == 2, "Siguiente");
await service.LoadAsync(new(), -1, default);
Check(service.Number == 1, "Anterior");
await service.LoadAsync(new(50), 0, default);
Check(service.Query.Size == 50 && service.Number == 1, "Cambio de tamaño");
service.Disconnect();
Check(service.Messages == null && provider.Disconnected, "Desconexión");

handler.Json = """
{"value":[{"id":"x","subject":"O'Brien"}],"@odata.nextLink":"https://graph.microsoft.com/v1.0/me/messages?token=opaque"}
""";
handler.Second = System.Text.Json.JsonSerializer.Serialize(new { value = Enumerable.Range(1, 23).Select(i =>
    new { id = i.ToString(), subject = "O'Brien", from = new { emailAddress = new { name = "Ada" } }, parentFolderId = "sub" }) });
var query = new MailQuery(10, "sub", "O'Brien", "ada");
var first = await graph.ReadAsync("fake", query, null, default);
Check(first.Messages.Length == 10 && first.Messages[0].Folder == "Archivo / Personal" &&
    handler.Last.Contains("mailFolders/sub/messages") && handler.Last.Contains("O''Brien"), "Filtro combinado en página posterior y subcarpeta");
var second = await graph.ReadAsync("fake", query, first.Next, default);
var third = await graph.ReadAsync("fake", query, second.Next, default);
Check(third.Next == null && third.Messages.Length == 3 && first.Messages.Concat(second.Messages).Concat(third.Messages)
    .Select(m => m.Id).SequenceEqual(Enumerable.Range(1, 23).Select(i => i.ToString())), "Páginas completas sin omisiones ni duplicados");
handler.Json = """{"value":[]}""";
foreach (var size in new[] { 10, 25, 50, 100 })
{
    await graph.ReadAsync("fake", new(size), null, default);
    Check(handler.Last.Contains($"$top={size}&"), $"Tamaño {size}");
}
try { await graph.ReadAsync("fake", new(101), null, default); throw new Exception("Sin límite"); }
catch (ArgumentOutOfRangeException) { Console.WriteLine("OK · Límite 100"); }

using var googleHttp = new HttpClient(new FakeGmail());
var gmail = new GmailClient(googleHttp);
var filter = new MailQuery(10, "INBOX", "pago", "Ana");
var googlePage = await gmail.ReadAsync("fake", filter, null, default);
Check(googlePage.Messages.Single() == new Mail("gmail:m1", "Gmail", "Ana", "Pago", "A & B",
    DateTimeOffset.UnixEpoch, "ana@example.org", "Recibidos, Finanzas"), "Gmail · etiquetas, encabezados y vista previa");
Check(googlePage.Next?.NextUrl == "next+=", "Gmail · token de página");
var end = await gmail.ReadAsync("fake", filter, googlePage.Next, default);
Check(end.Next == null && end.Messages.Length == 0, "Gmail · final de resultados");

var browser = new FakeStorage();
var ring = Directory.CreateTempSubdirectory("mailmind-test-");
SessionVault Reopen() => new(new ProtectedLocalStorage(browser, DataProtectionProvider.Create(ring)));
var vault = Reopen();
await vault.SaveAsync("Gmail", "fake-google-refresh");
await vault.SaveAsync("Outlook", "fake-microsoft-cache");
Check(browser.Values.Count == 2 && browser.Values.Values.All(v => !v.Contains("fake-")), "Sesiones cifradas");
Check(await Reopen().ReadAsync("Gmail") == "fake-google-refresh" &&
      await Reopen().ReadAsync("Outlook") == "fake-microsoft-cache", "Restauración al recrear el circuito");
await vault.DeleteAsync("Gmail");
Check(await Reopen().ReadAsync("Gmail") == null && await Reopen().ReadAsync("Outlook") != null, "Desconexión independiente");
ring.Delete(recursive: true);
var combined = new InboxService(new UnifiedProvider(new Feed("Outlook", 0, 24), new Feed("Gmail", 1, 13)));
var chronological = new List<Mail>();
do
{
    await combined.LoadAsync(new(), combined.Number == 0 ? 0 : 1, default);
    chronological.AddRange(combined.Messages!);
} while (combined.Page?.Next != null && combined.Number < 10);
Check(chronological.Count == 37 && chronological.DistinctBy(m => m.Id).Count() == 37 &&
      chronological.SequenceEqual(chronological.OrderByDescending(m => m.Received)), "Unificada · orden y paginación sin pérdidas");
await combined.LoadAsync(new(), -1, default);
Check(combined.Messages!.SequenceEqual(chronological.Skip(20).Take(10)), "Unificada · volver a página anterior");
await combined.LoadAsync(new(10, "Gmail:in"), 0, default);
Check(combined.Messages!.Count == 10 && combined.Messages.All(m => m.Provider == "Gmail")
      && combined.Page!.Folders.Count == 2, "Unificada · filtro por proveedor y carpeta");

sealed class FakeStorage : IJSRuntime
{
    public Dictionary<string,string> Values { get; } = [];
    public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => InvokeAsync<T>(identifier, default, args);
    public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args)
    {
        var key = (string)args![0]!;
        if (identifier.EndsWith("getItem")) return ValueTask.FromResult((T)(object)Values.GetValueOrDefault(key)!);
        if (identifier.EndsWith("setItem")) Values[key] = (string)args[1]!;
        else if (identifier.EndsWith("removeItem")) Values.Remove(key);
        else throw new Exception(identifier);
        return ValueTask.FromResult(default(T)!);
    }
}

sealed class Feed(string name, int offset, int count) : IInboxProvider
{
    public void Disconnect() { }
    public Task<MailPage> GetInboxAsync(MailQuery q, MailCursor? cursor, CancellationToken ct)
    {
        int start = int.Parse(cursor?.NextUrl ?? "0");
        var page = Enumerable.Range(start, Math.Min(q.Size, count - start)).Select(i =>
            new Mail(name+i, name, name, "Test", "", DateTimeOffset.UnixEpoch.AddMinutes(-2*i-offset))).ToArray();
        var next = start + page.Length;
        return Task.FromResult(new MailPage(page, next < count ? new MailCursor(next.ToString(), []) : null,
            new Dictionary<string,string> { ["in"] = "Inbox" }));
    }
}

sealed class FakeProvider(Mail[] rows) : IInboxProvider
{
    public Mail[] Rows = rows;
    public bool Disconnected;
    public void Disconnect() => Disconnected = true;
    public Task<MailPage> GetInboxAsync(MailQuery query, MailCursor? cursor, CancellationToken cancellation) =>
        Task.FromResult(new MailPage(Rows, new MailCursor("next", []), new Dictionary<string,string>()));
}

sealed class FakeGraph : HttpMessageHandler
{
    public string Second = "", Last = "";
    public int Lookups;
    public string Json = "";
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (request.Method != HttpMethod.Get || request.Headers.Authorization?.ToString() != "Bearer fake"
            || request.RequestUri?.Host != "graph.microsoft.com" )
            throw new Exception("Petición incorrecta");
        if (request.RequestUri.AbsolutePath.EndsWith("/mailFolders/delta"))
        {
            Lookups++;
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent("""
            {"value":[{"id":"f1","displayName":"Recibidos"},{"id":"f2","displayName":"Archivo"},{"id":"sub","displayName":"Personal","parentFolderId":"f2"}]}
            """) });
        }
        if (request.RequestUri.Query == "?token=opaque")
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(Second) });
        Last = Uri.UnescapeDataString(request.RequestUri.AbsoluteUri);
        if (!request.RequestUri.Query.Contains("parentFolderId")) throw new Exception("Falta carpeta");
        return Task.FromResult(new HttpResponseMessage { Content = new StringContent(Json) });
    }
}

sealed class FakeGmail : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri!;
        if (uri.Host != "gmail.googleapis.com" || request.Method != HttpMethod.Get ||
            request.Headers.Authorization?.ToString() != "Bearer fake") throw new Exception("Permiso incorrecto");
        var query = Uri.UnescapeDataString(uri.Query);
        string json = uri.Segments.Last() switch
        {
            "labels" => """{"labels":[{"id":"INBOX","name":"INBOX"},{"id":"L","name":"Finanzas"}]}""",
            "messages" when query.Contains("pageToken=next+=") => "{}",
            "messages" when query.Contains("labelIds=INBOX") && query.Contains("subject:\"pago\" from:\"Ana\"") =>
                """{"messages":[{"id":"m1"}],"nextPageToken":"next+="}""",
            "m1" when query.Contains("format=metadata") =>
                """{"labelIds":["INBOX","L"],"snippet":"A &amp; B","internalDate":"0","payload":{"headers":[{"name":"From","value":"Ana <ana@example.org>"},{"name":"Subject","value":"Pago"}]}}""",
            _ => throw new Exception("Consulta de Gmail incorrecta")
        };
        return Task.FromResult(new HttpResponseMessage { Content = new StringContent(json) });
    }
}
