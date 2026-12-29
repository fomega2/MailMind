using MailMind.Web.Infrastructure.Sessions;
using MailMind.Web.Application.Interfaces;
using MailMind.Web.Application.Services;
using MailMind.Web.Infrastructure.Outlook;
using MailMind.Web.Infrastructure.Gmail;
using MailMind.Web.Components;

var builder = WebApplication.CreateBuilder(args);
RegisterMailClient<GraphInboxClient>();
RegisterMailClient<GmailClient>();

void RegisterMailClient<T>() where T : class =>
    builder.Services.AddHttpClient<T>().RemoveAllLoggers().SetHandlerLifetime(TimeSpan.FromMinutes(5))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    });
builder.Services.AddScoped<SessionVault>();
builder.Services.AddScoped<OutlookSession>();
builder.Services.AddScoped<GmailSession>();
builder.Services.AddKeyedScoped<IInboxProvider, OutlookProvider>("Outlook");
builder.Services.AddKeyedScoped<IInboxProvider, GmailProvider>("Gmail");
builder.Services.AddKeyedScoped<IInboxProvider>("Unificada", (services, _) => new UnifiedProvider(
    services.GetRequiredKeyedService<IInboxProvider>("Outlook"),
    services.GetRequiredKeyedService<IInboxProvider>("Gmail")));
foreach (var key in new[] { "Outlook", "Gmail", "Unificada" })
    builder.Services.AddKeyedScoped<InboxService>(key, (services, name) =>
        new InboxService(services.GetRequiredKeyedService<IInboxProvider>(name)));

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
