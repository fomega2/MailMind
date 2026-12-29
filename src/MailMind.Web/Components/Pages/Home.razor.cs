using MailMind.Web.Application.Services;
using MailMind.Web.Components.Inbox;
using MailMind.Web.Domain;
using Microsoft.AspNetCore.Components;

namespace MailMind.Web.Components.Pages;

public partial class Home : IDisposable
{
    [Inject] private InboxService Inbox { get; set; } = default!;
    private readonly Mail[] demo = DemoInbox.Create();
    private readonly HashSet<string> stars = new();
    private readonly Dictionary<string, Mail> favorites = new();
    private string? selected;
    private bool dark, menu, reading;
    private bool gridView = true;
    private void SwitchView() { gridView = !gridView; query = ""; ClearSelection(); }
    private string query = "";
    private string folder = "Bandeja";
    private string status = "";
    private CancellationTokenSource? pending;
    private bool busy => pending is not null;
    private bool Connected => Inbox.Messages is not null;
    private IReadOnlyList<Mail> Messages => Inbox.Messages ?? demo;
    private Mail[] Results => folder == "Destacados"
        ? InboxService.Filter(favorites.Values, "Todos", query)
        : InboxService.Filter(Messages, folder == "Bandeja" ? "Todos" : folder, query);
    private string EmptyText => query.Length > 0 ? "No hay coincidencias."
        : folder == "Destacados" ? "Usá la estrella para destacar mensajes en esta sesión." : "Tu bandeja está vacía.";

    private void Read(string id) { selected = id; reading = true; }
    private void Back() => reading = false;
    private void ClearSelection() { selected = null; Back(); }
    private void CloseMenu() => menu = false;
    private void OnKey(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs e)
    {
        if (e.Key != "Escape") return;
        if (menu) CloseMenu();
        else Back();
    }

    private void ChooseFolder(string name)
    {
        folder = name;
        query = "";
        ClearSelection();
        CloseMenu();
    }

    private void ToggleStar(string id)
    {
        if (stars.Remove(id)) favorites.Remove(id);
        else if (Messages.FirstOrDefault(m => m.Id == id) is { } mail)
        {
            stars.Add(id);
            favorites[id] = mail;
        }
        if (folder == "Destacados" && stars.Count == 0) ClearSelection();
    }

    private async Task ToggleConnection()
    {
        CloseMenu();
        if (!Connected) { await LoadAsync(); return; }
        Inbox.Disconnect();
        stars.Clear(); favorites.Clear();
        ChooseFolder("Bandeja");
        status = "";
    }

    private void Cancel() => pending?.Cancel();
    public void Dispose() => Cancel();

    private Task LoadAsync() => NavigateAsync((Inbox.Query, 0));

    private async Task NavigateAsync((MailQuery Query, int Direction) request)
    {
        if (busy) return;
        var firstLoad = !Connected;
        status = firstLoad ? "Completá el inicio de sesión en el navegador de esta Mac." : "Actualizando…";
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(firstLoad ? 3 : 15));
        pending = timeout;
        try
        {
            await Inbox.LoadAsync(request.Query, request.Direction, timeout.Token);
            if (firstLoad)
            {
                stars.Clear(); favorites.Clear();
                ChooseFolder("Bandeja");
            }
            ClearSelection();
            status = "";
        }
        catch (OperationCanceledException)
        {
            status = "Solicitud cancelada o vencida.";
        }
        catch (InboxException ex)
        {
            status = ex.Message;
        }
        finally
        {
            pending = null;
        }
    }
}
