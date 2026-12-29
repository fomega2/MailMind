namespace MailMind.Web.Domain;

public sealed record Mail(string Id, string Provider, string From, string Subject, string Body, DateTimeOffset? Received = null, string? Address = null, string Folder = "Recibidos");
