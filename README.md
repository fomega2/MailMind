# MailMind

Aplicación personal para una sola computadora. Requiere .NET 10 y Node.js 22 o superior. Ejecutá `npm ci` en la raíz antes de la primera compilación. En VS Code, usá Cmd+Shift+B o ejecutá `dotnet run --project src/MailMind.Web`. Abrí http://localhost:5186. Para detener el servidor usá Ctrl+C en la terminal. Mantené el servidor en localhost, sin túneles ni puertos compartidos.

## Outlook personal

1. En Microsoft Entra, registrá MailMind para cuentas personales de Microsoft. En Autenticación elegí la plataforma de escritorio y móvil con redirección `http://localhost`. MSAL abre el navegador local con un puerto dinámico. No creés un secreto de cliente.
2. Configurá únicamente el permiso delegado Microsoft Graph Mail.Read para correo. Para cambiar de registro usá la variable de entorno `Outlook__ClientId` con el ID de aplicación antes de iniciar el servidor.
3. En la barra lateral, presioná Conectar Outlook y autorizá la lectura en Microsoft. La aplicación solicita la primera página del buzón y el catálogo de carpetas y reemplaza la demo. El permiso permite leer el buzón completo. No se solicita envío ni escritura.
4. Actualizar consulta de nuevo a Graph. Desconectar descarta la sesión de la app, sin revocar el consentimiento en Microsoft ni cerrar la sesión del navegador. Una recarga completa requiere volver a conectar.

Los mensajes y la caché de MSAL quedan en memoria del proceso durante la sesión Blazor. No hay sincronización persistente, acceso a Gmail ni RAG todavía. La búsqueda de la vista de lectura filtra la página cargada en memoria.

## Prueba sin credenciales

Ejecutá `dotnet run --project tests/OutlookSmoke` para comprobar el procesamiento de respuestas ficticias de Graph.

## Arquitectura de la bandeja

Las capas se organizan por carpetas dentro de MailMind.Web. La dirección de las dependencias se mantiene por convención dentro del mismo proyecto.

- Domain contiene Mail, el modelo independiente de Blazor y Microsoft Graph.
- Application/Interfaces define IInboxProvider. Application/Services contiene InboxService, que conserva la última lectura correcta, permite filtrar y coordina la desconexión.
- Infrastructure/Outlook implementa el contrato con OutlookProvider. OutlookSession mantiene la sesión de MSAL y GraphInboxClient realiza las consultas HTTP. Los tokens nunca forman parte de Mail.
- Components/Pages/Home.razor contiene la vista. Home.razor.cs maneja los eventos y cancela la solicitud al salir de la página. Components/Inbox/MessageList.razor representa mensajes por su identificador estable.
- Program.cs registra las dependencias. La sesión y la bandeja viven en el circuito de Blazor Server. No las registres como singleton.

Para incorporar Gmail, implementá IInboxProvider con un cliente propio y agregá selección por proveedor en la capa de aplicación. Para combinar cuentas, usá una clave compuesta por cuenta, proveedor e identificador del mensaje.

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
