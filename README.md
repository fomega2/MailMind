# MailMind

Aplicación personal para una sola computadora. Requiere .NET 10 y Node.js 22 o superior. Ejecutá `npm ci` en la raíz antes de la primera compilación. En VS Code, usá Cmd+Shift+B o ejecutá `dotnet run --project src/MailMind.Web`. Abrí http://localhost:5201. Para detener el servidor usá Ctrl+C en la terminal. Mantené el servidor en localhost, sin túneles ni puertos compartidos.

## Sesiones y bandeja unificada

Usá siempre http://localhost:5201 en el mismo perfil de navegador. Conectá cada cuenta una vez en esta versión. Al abrir la app se restaura cada sesión de forma independiente. Con dos cuentas, **Ambas cuentas** muestra los mensajes mezclados por fecha y permite filtrar por carpeta o etiqueta de origen. Podés cambiar a Gmail u Outlook sin perder la página de cada vista.

ASP.NET Core Data Protection cifra la caché MSAL y el token de renovación de Google antes de guardarlos en el almacenamiento local del navegador. Las claves de la app deben conservarse entre reinicios y estar protegidas por los permisos de la cuenta del sistema. Usá un perfil privado de uso personal, sin navegación incógnita. Borrar el almacenamiento, cambiar de puerto o perder las claves requiere volver a ingresar. Desconectar elimina la sesión guardada de ese proveedor en este perfil. Cerrá otras pestañas activas para terminar sus sesiones en memoria.

Google limita a siete días los tokens de renovación de Gmail con la aplicación externa en modo de prueba. [Vencimiento de tokens](https://developers.google.com/identity/protocols/oauth2#expiration).

## Outlook personal

1. En Microsoft Entra, registrá MailMind para cuentas personales de Microsoft. En Autenticación elegí la plataforma de escritorio y móvil con redirección `http://localhost`. MSAL abre el navegador local con un puerto dinámico. No creés un secreto de cliente.
2. Configurá únicamente el permiso delegado Microsoft Graph Mail.Read para correo. Para cambiar de registro usá la variable de entorno `Outlook__ClientId` con el ID de aplicación antes de iniciar el servidor.
3. En la barra lateral, presioná Conectar Outlook y autorizá la lectura en Microsoft. La aplicación solicita la primera página del buzón y el catálogo de carpetas y reemplaza la demo. El permiso permite leer el buzón completo. No se solicita envío ni escritura.
4. Actualizar consulta de nuevo a Graph. Desconectar descarta la sesión de la app, sin revocar el consentimiento en Microsoft ni cerrar la sesión del navegador.

Los mensajes quedan en memoria del proceso durante la sesión Blazor. No hay sincronización persistente ni RAG todavía. La búsqueda de la vista de lectura filtra la página cargada en memoria.

## Gmail personal

1. En [Google Cloud](https://console.cloud.google.com/) usá un proyecto personal y habilitá Gmail API.
2. En Google Auth Platform configurá MailMind como aplicación externa en pruebas y agregá tu dirección de Gmail como usuario de prueba. En acceso a datos elegí únicamente https://www.googleapis.com/auth/gmail.readonly.
3. Creá un cliente OAuth de tipo aplicación de escritorio. Descargá el JSON y guardalo fuera del repositorio en `~/.config/mailmind/gmail-oauth.json` con acceso limitado a tu usuario. También podés indicar la ruta absoluta en `Gmail__CredentialsPath`. No compartas el archivo ni lo subas a Git.
4. Pulsá Conectar Gmail en el menú y completá la autorización en el navegador. El flujo usa PKCE y guarda el token de renovación cifrado. Desconectar borra la sesión local. Para revocar el permiso, usá la configuración de tu cuenta de Google.

El permiso de lectura cubre todo el buzón. La interfaz pide etiquetas, encabezados y extractos, sin descargar adjuntos. La lista incluye spam y papelera. Los filtros usan la búsqueda de Gmail por frase de asunto y remitente. El destacado de MailMind es local e independiente de las estrellas de Gmail.

## Prueba sin credenciales

Ejecutá `dotnet run --project tests/OutlookSmoke` para comprobar el procesamiento de respuestas ficticias de Graph.

## Arquitectura de la bandeja

Las capas se organizan por carpetas dentro de MailMind.Web. La dirección de las dependencias se mantiene por convención dentro del mismo proyecto.

- Domain contiene Mail, el modelo independiente de Blazor y Microsoft Graph.
- Application/Interfaces define IInboxProvider. Application/Services contiene InboxService, que conserva la última lectura correcta, permite filtrar y coordina la desconexión.
- Infrastructure/Outlook implementa el contrato con OutlookProvider. OutlookSession mantiene la sesión de MSAL y GraphInboxClient realiza las consultas HTTP. Los tokens nunca forman parte de Mail.
- Components/Pages/Home.razor contiene la vista. Home.razor.cs maneja los eventos y cancela la solicitud al salir de la página. Components/Inbox/MessageList.razor representa mensajes por su identificador estable.
- Program.cs registra las dependencias. La sesión y la bandeja viven en el circuito de Blazor Server. No las registres como singleton.

Infrastructure/Gmail implementa IInboxProvider. Cada proveedor tiene su propio InboxService por circuito y conserva la última página y los filtros aplicados. La barra lateral cambia de buzón sin mezclar las páginas.

## Verificación

Desde la raíz ejecutá `dotnet build` y luego `dotnet run --project tests/OutlookSmoke`. Las pruebas simulan HTTP y cubren el contrato de lectura, mensajes similares, respuestas inválidas, filtros, cancelación y desconexión. Para comprobar OAuth, iniciá la app, conectá Outlook, actualizá la bandeja y desconectá la cuenta.

Referencias de Microsoft sobre [inyección de dependencias](https://learn.microsoft.com/aspnet/core/blazor/fundamentals/dependency-injection?view=aspnetcore-10.0) y [claves en listas de Blazor](https://learn.microsoft.com/aspnet/core/blazor/components/element-component-model-relationships?view=aspnetcore-10.0).

## Interfaz y Tailwind CSS 4

El proyecto genera wwwroot/app.css al compilar si cambian los componentes o Styles/main.css. Para forzar la generación usá `npm run css`. Durante el desarrollo podés ejecutar `npm run watch` en otra terminal. Editá Styles/main.css y las clases Razor en lugar del CSS generado. Inter y los símbolos de Lucide se sirven desde wwwroot/assets con sus licencias.

Components/UI contiene Avatar, Icon, IconButton y ProviderMark. Components/Inbox agrupa Sidebar, MessageList y Reader. Home coordina sus eventos. Los componentes visuales reciben datos y callbacks, sin acceso a credenciales ni a Graph.

En pantallas pequeñas abrí el menú superior para conectar Outlook o cambiar el tema. Escape cierra el menú o vuelve a la lista. Los destacados y el tema se mantienen en memoria mientras la página está abierta. Las estrellas se eliminan al desconectar o recargar la aplicación. No se escriben cambios en Outlook.

## Tabla de mensajes

La tabla es la vista inicial. Combiná carpeta, asunto y remitente y pulsá los encabezados para ordenar. Al abrir un correo y volver a la tabla se conservan los filtros. Vista de lectura abre el diseño anterior. El icono de tabla junto al título permite regresar.

En Outlook, seleccioná una carpeta o escribí parte del asunto o remitente y pulsá Buscar o Enter. La tabla consulta el buzón por páginas de 10, 25, 50 o 100 mensajes. Cambiar el tamaño o aplicar filtros reinicia la navegación. El ordenamiento por columna se limita a la página visible. Los destacados se guardan en memoria entre páginas.

La tabla obtiene las rutas de carpetas mediante mailFolders/delta. La consulta continúa siguiendo @odata.nextLink. Las coincidencias parciales de remitente se verifican localmente por lotes de hasta 100. Si Graph rechaza la combinación de asunto y orden, se revisan lotes de la misma forma. En buzones grandes puede tardar, con cancelación manual o vencimiento a los 15 minutos. Una consulta fallida conserva los resultados anteriores.
