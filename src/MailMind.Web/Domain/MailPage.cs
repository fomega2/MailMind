namespace MailMind.Web.Domain;

public sealed record MailQuery(int Size = 10, string FolderId = "", string Subject = "", string Sender = "");
public sealed record MailCursor(string? NextUrl, Mail[] Remainder, MergeState? Merge = null);
public sealed record FeedState(Mail[] Pending, MailCursor? Next);
public sealed record MergeState(FeedState Outlook, FeedState Gmail, IReadOnlyDictionary<string, string> Folders);
public sealed record MailPage(Mail[] Messages, MailCursor? Next, IReadOnlyDictionary<string, string> Folders);
