namespace MailMind.Web.Domain;

public sealed record MailQuery(int Size = 10, string FolderId = "", string Subject = "", string Sender = "");
public sealed record MailCursor(string? NextUrl, Mail[] Remainder);
public sealed record MailPage(Mail[] Messages, MailCursor? Next, IReadOnlyDictionary<string, string> Folders);
