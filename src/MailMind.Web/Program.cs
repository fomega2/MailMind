using MailMind.Web.Application.Interfaces;
using MailMind.Web.Application.Services;
using MailMind.Web.Infrastructure.Outlook;
using MailMind.Web.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient<GraphInboxClient>().RemoveAllLoggers().SetHandlerLifetime(TimeSpan.FromMinutes(5))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    });
builder.Services.AddScoped<OutlookSession>();
builder.Services.AddScoped<IInboxProvider, OutlookProvider>();
builder.Services.AddScoped<InboxService>();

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
