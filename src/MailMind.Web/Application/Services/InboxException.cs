namespace MailMind.Web.Application.Services;

// Only include text that is safe to display in the browser.
public sealed class InboxException(string message) : Exception(message);
