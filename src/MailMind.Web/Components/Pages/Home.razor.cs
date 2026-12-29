using MailMind.Web.Infrastructure.Sessions;
using MailMind.Web.Application.Services;
using MailMind.Web.Components.Inbox;
using MailMind.Web.Domain;
using Microsoft.AspNetCore.Components;

namespace MailMind.Web.Components.Pages;

public partial class Home : IDisposable
{
    [Inject(Key = "Outlook")] private InboxService Outlook { get; set; } = default!;
    [Inject(Key = "Gmail")] private InboxService Gmail { get; set; } = default!;
    [Inject(Key = "Unificada")] private InboxService Unified { get; set; } = default!;
    [Inject] private SessionVault Vault { get; set; } = default!;
    private string active = "Outlook";
    private InboxService Inbox => active switch { "Gmail" => Gmail, "Unificada" => Unified, _ => Outlook };
    private string[] Accounts => new[] { Outlook.Page != null ? "Outlook" : "", Gmail.Page != null ? "Gmail" : "" }
        .Where(name => name.Length > 0).ToArray();

    protected override void OnInitialized()
    {
        if (Outlook.Page == null && Gmail.Page != null) active = "Gmail";
    }
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender || Connected) return;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        pending = timeout;
        status = "Recuperando cuentas…";
        StateHasChanged();
        async Task<string?> Restore(string name, InboxService service)
        {
            try { await service.RestoreAsync(timeout.Token); return null; }
            catch (InboxException ex) { return $"{name} · {ex.Message}"; }
        }
        try
        {
            var notices = await Task.WhenAll(Restore("Outlook", Outlook), Restore("Gmail", Gmail));
            active = Accounts.FirstOrDefault() ?? "Outlook";
            status = string.Join(" ", notices.Where(n => n != null));
            if (Accounts.Length == 2) await OpenBothAsync(timeout.Token);
        }
        catch (InboxException ex) { status = ex.Message; }
        catch (OperationCanceledException) { status = "Recuperación cancelada."; }
        finally
        {
            pending = null;
            if (!disposed) StateHasChanged();
        }
    }

    private async Task OpenBothAsync(CancellationToken ct)
    {
        await Unified.RefreshAsync(ct);
        active = "Unificada";
        ChooseFolder("Bandeja");
    }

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

    private async Task ToggleConnection(string name)
    {
        if (busy) return;
        CloseMenu();
        var target = name == "Gmail" ? Gmail : Outlook;
        if (target.Page != null)
        {
            try { await Vault.DeleteAsync(name); }
            catch (InboxException ex) { status = ex.Message; return; }
            Unified.Disconnect();
            target.Disconnect();
            foreach (var id in favorites.Where(pair => pair.Value.Provider == name).Select(pair => pair.Key).ToArray())
            {
                favorites.Remove(id);
                stars.Remove(id);
            }
            active = Accounts.FirstOrDefault() ?? "Outlook";
            ChooseFolder("Bandeja");
            status = "";
            return;
        }
        await RunAsync(target, new MailQuery(), 0, name);
    }

    private async Task Activate(string name)
    {
        if (name == "Unificada" && Unified.Page == null && Accounts.Length == 2)
        {
            await RunAsync(Unified, new MailQuery(), 0, name);
            return;
        }
        if (busy || !(Accounts.Contains(name) || name == "Unificada" && Unified.Page != null)) return;
        active = name;
        ChooseFolder("Bandeja");
        status = "";
    }

    private void Cancel() => pending?.Cancel();
    private bool disposed;
    public void Dispose() { disposed = true; Cancel(); }

    private Task LoadAsync() => NavigateAsync((Inbox.Query, 0));

    private Task NavigateAsync((MailQuery Query, int Direction) request) =>
        RunAsync(Inbox, request.Query, request.Direction, active);

    private async Task RunAsync(InboxService target, MailQuery filters, int direction, string name)
    {
        if (busy) return;
        var firstLoad = target.Page == null;
        status = firstLoad ? "Completá el inicio de sesión en el navegador de esta Mac." : "Actualizando…";
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(firstLoad ? 3 : 15));
        pending = timeout;
        try
        {
            await target.LoadAsync(filters, direction, timeout.Token);
            if (firstLoad)
            {
                if (!Connected) { stars.Clear(); favorites.Clear(); }
                active = name;
                ChooseFolder("Bandeja");
                if (Accounts.Length == 2 && target != Unified)
                {
                    status = "Combinando Gmail y Outlook…";
                    await OpenBothAsync(timeout.Token);
                }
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
