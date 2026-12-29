using MailMind.Web.Application.Services;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using Microsoft.JSInterop;
using System.Security.Cryptography;

namespace MailMind.Web.Infrastructure.Sessions;

// ProtectedLocalStorage encrypts on the server. The browser only receives ciphertext.
public sealed class SessionVault(ProtectedLocalStorage storage)
{
    private static string Key(string provider) => $"MailMind.session.v1.{provider}";

    public async Task<string?> ReadAsync(string provider)
    {
        try
        {
            var result = await storage.GetAsync<string>(Key(provider));
            return result.Success ? result.Value : null;
        }
        catch (CryptographicException)
        {
            await DeleteAsync(provider);
            throw new InboxException($"No se pudo recuperar la sesión de {provider}. Volvé a conectar la cuenta.");
        }
        catch (JSException) { throw Unavailable(); }
    }

    public async Task SaveAsync(string provider, string value)
    {
        try { await storage.SetAsync(Key(provider), value); }
        catch (Exception ex) when (ex is JSException or CryptographicException) { throw Unavailable(); }
    }

    public async Task DeleteAsync(string provider)
    {
        try { await storage.DeleteAsync(Key(provider)); }
        catch (JSException) { throw Unavailable(); }
    }

    private static InboxException Unavailable() =>
        new("No se pudo acceder al almacenamiento de sesiones. Revisá los permisos del navegador.");
}
