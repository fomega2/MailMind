using MailMind.Web.Domain;

namespace MailMind.Web.Components.Inbox;

internal static class DemoInbox
{
    public static Mail[] Create()
    {
        var time = DateTimeOffset.Now;
        Mail[] original = [
            new("demo-0", "Gmail", "Hotel Brisa", "Tu reserva en Monteverde está confirmada",
                "¡Hola!\n\nNos alegra recibirte en Hotel Brisa. Tu reserva para dos personas está confirmada. Te esperamos para disfrutar de unos días entre las montañas y el bosque nuboso.\n\nEntrada: viernes, a partir de las 15:00\nSalida: domingo, antes de las 11:00\nIncluye desayuno y acceso a los senderos.\n\n¡Nos vemos pronto!\nEquipo de Hotel Brisa", time, "reservas@hotelbrisa.example"),
            new("demo-1", "Outlook", "Sofía Vargas", "Propuesta para el nuevo sitio", "Te comparto las ideas de la reunión. ¿Podemos revisar la propuesta el jueves por la tarde?", time.AddMinutes(-32), "sofia@example.org"),
            new("demo-2", "Gmail", "Tienda Norte", "Tu pedido está en camino", "La entrega está prevista para el viernes. Código de seguimiento TN-2048.", time.AddHours(-2), Folder: "Compras"),
            new("demo-3", "Outlook", "Academia Digital", "Taller de inteligencia artificial", "El taller de RAG empieza el martes a las 18:00. Traé tu computadora.", time.AddHours(-4), Folder: "Cursos"),
            new("demo-4", "Gmail", "Nube Personal", "Renovación de tu suscripción", "Tu plan de almacenamiento se renueva el 15 de enero por $3.", time.AddDays(-1), Folder: "Archivo"),
            new("demo-5", "Outlook", "Daniel Mora", "Fotos del fin de semana", "Ya subí las fotos de la caminata. ¡Quedaron buenísimas!", time.AddDays(-1)),
            new("demo-6", "Gmail", "Casa Verde", "Recibo de tu compra", "Gracias por elegir nuestro vivero. Tu pedido está listo para retirar.", time.AddDays(-2), Folder: "Compras"),
            new("demo-7", "Outlook", "Club de lectura", "Encuentro de este mes", "Nos vemos este sábado a las cuatro en la biblioteca.", time.AddDays(-3), Folder: "Archivo")
        ];
        return [..original, ..Enumerable.Range(1, 16).Select(i => new Mail(
            $"demo-extra-{i}", i % 2 == 0 ? "Gmail" : "Outlook", "Club de lectura",
            $"Boletín semanal · Edición {17-i}", "Lecturas recomendadas para esta semana.",
            time.AddDays(-3 - 7*i), Folder: "Boletines"))];
    }
}
