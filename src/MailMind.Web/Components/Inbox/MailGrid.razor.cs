using MailMind.Web.Domain;
using Microsoft.AspNetCore.Components;

namespace MailMind.Web.Components.Inbox;

public partial class MailGrid
{
    [Parameter, EditorRequired] public Mail[] Messages { get; set; } = [];
    [Parameter, EditorRequired] public IReadOnlySet<string> Stars { get; set; } = new HashSet<string>();
    [Parameter] public string Provider { get; set; } = "";
    [Parameter] public string Folder { get; set; } = "";
    [Parameter] public string EmptyText { get; set; } = "";
    [Parameter] public bool Connected { get; set; }
    [Parameter] public bool Busy { get; set; }
    [Parameter] public EventCallback<string> Star { get; set; }
    [Parameter] public EventCallback Refresh { get; set; }
    [Parameter] public EventCallback Switch { get; set; }
    [Parameter] public EventCallback Menu { get; set; }

    [Parameter] public MailPage? Page { get; set; }
    [Parameter] public int Number { get; set; }
    [Parameter] public MailQuery Applied { get; set; } = new();
    [Parameter] public EventCallback<(MailQuery Query, int Direction)> Navigate { get; set; }
    private bool Remote => Connected && Folder != "Destacados";
    private int size = 10, localPage = 1;
    private int Current => Remote ? Number : localPage;
    private MailQuery? previous;
    private MailQuery Draft => new(size, mailFolder, subject.Trim(), sender.Trim());
    private IEnumerable<KeyValuePair<string,string>> Options => Remote && Page != null
        ? Page.Folders.OrderBy(pair => pair.Value)
        : Messages.Select(m => m.Folder).Distinct().Order().ToDictionary(name => name);

    private Task Apply() => Remote ? Navigate.InvokeAsync((Draft, 0)) : Task.CompletedTask;
    private Task Move(int direction)
    {
        if (Remote) return Navigate.InvokeAsync((Applied, direction));
        localPage += direction;
        return Task.CompletedTask;
    }
    private void Edited() => localPage = 1;
    private async Task Resize(ChangeEventArgs args)
    {
        if (!int.TryParse(args.Value?.ToString(), out var value)) return;
        if (Remote) await Navigate.InvokeAsync((Draft with { Size = value }, 0));
        else { size = value; Edited(); }
    }

    private static readonly System.Globalization.CultureInfo Culture = new("es-CR");
    private static readonly (string Name, string Width)[] Columns =
        [("Remitente", "w-[25%]"), ("Asunto", ""), ("Carpeta", "w-[20%]"), ("Fecha", "w-32")];
    private string subject = "", sender = "", mailFolder = "", sort = "Fecha";
    private bool descending = true;
    private string? openId;
    private bool Filtering => subject.Length + sender.Length + mailFolder.Length > 0;

    protected override void OnParametersSet()
    {
        if (Remote && previous != Applied)
        {
            previous = Applied;
            (size, mailFolder, subject, sender) = Applied;
        }
        if (!Remote && !Messages.Any(m => m.Folder == mailFolder)) mailFolder = "";
        if (!Messages.Any(m => m.Id == openId)) Close();
    }

    private void Close() => openId = null;
    private async Task Clear()
    {
        subject = sender = mailFolder = "";
        Edited();
        await Apply();
    }
    private void Order(string column)
    {
        descending = sort == column ? !descending : column == "Fecha";
        sort = column;
        Edited();
    }

    private Mail[] Filtered()
    {
        var matches = Remote ? Messages : Messages.Where(m => (mailFolder == "" || m.Folder == mailFolder)
            && m.Subject.Contains(subject.Trim(), StringComparison.OrdinalIgnoreCase)
            && (m.From.Contains(sender.Trim(), StringComparison.OrdinalIgnoreCase)
                || m.Address?.Contains(sender.Trim(), StringComparison.OrdinalIgnoreCase) == true));
        object? Key(Mail m) => sort switch
        {
            "Carpeta" => m.Folder,
            "Remitente" => m.From,
            "Asunto" => m.Subject,
            _ => m.Received
        };
        return (descending ? matches.OrderByDescending(Key) : matches.OrderBy(Key)).ToArray();
    }
}
