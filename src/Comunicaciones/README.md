# Ascenso.Comunicaciones (Área 6)

Microservicio **Comunicaciones (RF-29 a RF-32, HU-62 a HU-66): notificaciones de hitos, recordatorios de vencimiento, avisos al comité, consultas a la Fundación y tiempo real (SignalR).**
Sigue la plantilla del Área 2 (`src/Evaluacion`): hexagonal en cuatro proyectos, MediatR con behaviors, EF Core +
PostgreSQL, bitácora local y outbox despachado por Hangfire con el sobre común de eventos.

| | |
|---|---|
| Puerto local | 5006 (`dotnet run`) |
| Base | `ascenso_comunicaciones` |
| Audiencia del JWT | `comunicaciones-api` |
| Salud | `GET /salud` |
| Eventos entrantes | `POST /internos/eventos`: guarda cada evento una sola vez en `eventos_recibidos` |

## HU-62 · Notificaciones de hitos

Cada evento de otra área que entra por `POST /internos/eventos` queda en `eventos_recibidos`; un trabajo de Hangfire
(cada minuto) lo traduce con `CatalogoDeNotificaciones` (la capa anticorrupción con los nombres y campos reales de los
eventos de las Áreas 1, 2, 3, 4 y 7) y crea una notificación por destinatario, una sola vez por evento.
Incluye `AccesosDenegadosRepetidos` de Administración (HU-77 CA-77.5): aviso a la Dirección cuando un usuario acumula 10
accesos denegados en 10 minutos, sin datos de la persona.

**Postulaciones (Área 1).** Los avisos cubren recepción, cierre, rechazo y subsanación documental, resultado de completitud,
reapertura, admisión por anulación y retiro. Para recibirlos, configura `POSTULACIONES_EVENTOS_DESTINO_URL` en el servicio
de Postulaciones con la URL completa de `POST /internos/eventos` de Comunicaciones y habilita su despachador de outbox.
La prueba con cuentas de desarrollo usa `DirectorioSimulado` para asociar el `personaId` de la postulación con
la cuenta y el correo del postulante.

| | |
|---|---|
| Centro de notificaciones | `GET /api/comunicaciones/notificaciones?pagina=1&tamano=20` (no leídas primero) |
| Marcar leída | `POST /api/comunicaciones/notificaciones/{id}/leida` → 204; una ajena responde 404 |
| Tiempo real | SignalR en `/hubs/notificaciones` con `?access_token=<JWT>`; mensaje `notificacionNueva` |
| Correo | SMTP (`SMTP_*`, `PORTAL_URL`); sin `SMTP_HOST` se escribe en el log. Cola de Hangfire `notificaciones` |
| Reintentos | `Notificaciones__MaximoDeIntentos` (3) con espera de 2, 4, 8… minutos; al agotarse queda `Fallida` en la bitácora |

**Destinatarios.** Los eventos traen solo ids (postulante, becario, usuario, programa). Mientras no exista la consulta
de contactos de las Áreas 1, 3 y 7, en desarrollo se usa el directorio simulado (`DirectorioDeDestinatarios:UsarSimulado`
y la sección `DirectorioSimulado` de appsettings); fuera de desarrollo el evento queda en la bandeja y se reintenta.
Un destinatario sin correo recibe la notificación en el portal y el coordinador del programa recibe un aviso.

**Consentimiento (HU-67).** Reportería publica `ConsentimientoOtorgado` y `ConsentimientoRetirado`; el becario
recibe la confirmación con los datos que autorizó.

**Auditoría externa (HU-72).** Reportería publica `ExportacionParaAuditoriaGenerada`, `...SinDatos` y `...Fallida`;
el solicitante recibe el aviso con el enlace, la fecha en que vence y cuántos documentos faltaron.

**Reporte de impacto (HU-68).** Reportería publica `ReporteDeImpactoEnviado` con el nombre y el correo del donante:
el correo le llega con el enlace de descarga del PDF (el donante no tiene cuenta, así que el destinatario `Externo` no
pasa por el directorio y el correo no trae el enlace a la plataforma). `ReporteDeImpactoGeneradoSinEnvio` avisa a
quien lo pidió, o a la Dirección si fue un envío programado, que actualice el contacto del donante.

**Consolidado institucional (HU-69).** `ReporteInstitucionalExportado` avisa a quien lo pidió solo si la exportación se
generó en segundo plano (`enSegundoPlano: true`); `ExportacionDeReporteFallida` le avisa que vuelva a solicitarla.

## HU-63 · Recordatorios antes de un vencimiento

Los plazos se abren, se cumplen y se anulan con eventos de otras áreas (`CatalogoDePlazos`), que llegan por la misma
bandeja que los hitos:

| Plazo | Se abre con | Se cumple con | Se anula con |
|---|---|---|---|
| Cierre del ciclo (postulante) | `PostulacionIniciada` (`cierre`) | `PostulacionRecibida` | `PostulacionRetirada` |
| Subsanación (postulante) | `DocumentoRechazado` (`fechaLimiteSubsanacion`) | `DocumentoReemplazado` | |
| Respuesta a la oferta (postulante) | `OfertaEmitida` (`fechaLimiteDeRespuesta`) | `OfertaAceptada`, `OfertaRechazada` | `OfertaExpirada` |
| Compromiso (becario) | `CompromisoRequerido`, `CompromisoRechazado` (`fechaLimiteDeEntrega`) | `CompromisoCargado` | `CompromisoNoEntregadoATiempo` |

Cada día a las 07:00 de la Fundación (`Recordatorios__Cron`, `Fundacion__ZonaHoraria`) se recuerda cada plazo
Pendiente al que le faltan exactamente los días de antelación de su programa (7 y 2 por defecto). Cada antelación se
recuerda una sola vez y el recordatorio sale como notificación de la HU-62 (centro, correo y tiempo real).

| | |
|---|---|
| Ver la antelación | `GET /api/comunicaciones/programas/{programaId}/politica-de-comunicacion` |
| Cambiarla | `PUT .../politica-de-comunicacion/antelaciones` `{ "dias": [10, 3] }`: Dirección o el Coordinador del programa; aplica desde mañana |

Falta: reporte académico y ventana de renovación (el Área 5 todavía no publica sus eventos) y anular por revocación
de la beca.

## HU-64 · Avisos y recordatorios al comité

Con los eventos de Evaluación (`EvaluadorAsignado`, `EvaluacionEnviada`, `EvaluacionAnulada`,
`EvaluacionAdicionalSolicitada`) cada evaluador tiene un plazo de revisión por ciclo con sus evaluaciones pendientes.

- **Aviso agrupado (CA-64.1):** como Evaluación publica un evento por evaluación, las asignaciones que llegan con
  menos de un minuto entre sí forman un lote y el evaluador recibe un solo aviso con la cantidad y la fecha límite,
  sin datos de los postulantes. Al Área 2 le pedimos el id del lote en `EvaluadorAsignado` para no depender de la ventana.
- **Recordatorios (CA-64.2 a 64.4):** a 72 y 24 horas del cierre, solo si quedan pendientes; el último es urgente y
  lleva copia al Coordinador del programa. Una antelación anterior a la asignación no se envía.
- **Evaluación adicional (FA-3):** su propio plazo con su fecha límite (el aviso ya lo da la HU-62).
- **Antelación del programa (FA-4):** `PUT .../politica-de-comunicacion/antelaciones-del-comite` `{ "horas": [48, 12] }`, rige de inmediato.
- Trabajo de Hangfire cada minuto. Falta anular los plazos con `UsuarioDesactivado` (el Área 7 aún no lo publica).

## HU-65 y HU-66 · Consultas a la Fundación

El postulante o becario abre una consulta sobre **su** postulación o beca; el Coordinador del programa la ve en su
bandeja, responde, la deriva al Administrador financiero o la cierra. Cada cambio llega en tiempo real.

| | |
|---|---|
| Abrir | `POST /api/comunicaciones/consultas` (multipart: `tipoDeExpediente` Postulacion o Beca, `expedienteId`, `asunto`, `texto`, `idCliente`, `adjunto`) → 201 |
| Mis consultas | `GET /api/comunicaciones/consultas/mias` |
| Hilo | `GET /api/comunicaciones/consultas/{id}` (solicitante o quien la atiende; ajena → 404) |
| Escribir | `POST .../{id}/mensajes` (multipart `texto`, `idCliente`, `adjunto`): si estaba Respondida vuelve a Abierta |
| Cerrar | `POST .../{id}/cierre`: el solicitante o quien la atiende; Cerrada no admite más mensajes |
| Adjunto | `GET .../{id}/mensajes/{mensajeId}/adjunto` |
| Bandeja | `GET .../bandeja?estado=Abierta&programaId=`: Abiertas primero y las más antiguas arriba; `resaltada` si pasó el límite |
| Responder | `POST .../{id}/respuestas` (multipart): queda Respondida y se avisa al solicitante |
| Derivar | `POST .../{id}/derivacion` `{ "rol": "AdministradorFinanciero" }` |
| Límite sin respuesta | `PUT /api/comunicaciones/programas/{programaId}/politica-de-comunicacion/dias-sin-respuesta` `{ "dias": 3 }` (2 días hábiles por defecto, de 1 a 30) |
| Tiempo real | SignalR en `/hubs/consultas` con `?access_token=<JWT>`; mensaje `consultaActualizada` |

- **De quién es el expediente:** se sabe por eventos. `PostulacionRecibida` (sobre de Postulaciones: el `actor` es la
  cuenta del postulante), `OfertaAceptada` (beca → becario) y `BecarioHabilitado` (becario → cuenta). El receptor
  `POST /internos/eventos` acepta también el sobre de Postulaciones (`nombre`, `datos`, `actor`, `programaId`, `personaId`).
- **Quién atiende:** el Coordinador del programa (por el directorio); el Administrador financiero solo si se le derivó;
  el responsable alterno que asigna la Dirección. Con `ConflictoDeInteresDeclarado` (`declaranteId`) el Coordinador
  deja de verla; si no hay alterno, se avisa a la Dirección (`ResponsableReasignado` asigna el alterno).
- **Sin respuesta:** cada hora (Hangfire) se revisan las Abiertas; pasado el límite del programa en días hábiles se
  avisa una sola vez por apertura a quien la atiende.
- **Adjuntos:** PDF, PNG o JPG, comprobados por extensión y por contenido, hasta `Consultas__TamanoMaximoDelAdjuntoEnMb`
  (10 MB). Se guardan en la base del servicio hasta que haya almacenamiento de archivos.
- **Reintentos:** el `idCliente` evita duplicar la consulta o el mensaje si el portal reenvía.
- Avisos (HU-62): `ConsultaRecibida`, `ConsultaRespondida`, `ConsultaDerivada`, `ConsultaSinRespuesta` y
  `ConsultaRecibidaSinResponsable`, con enlace a `/consultas/{id}`. El texto de los mensajes no viaja en los eventos.

## HU-74 (Área 7) · Sesión con dos pasos

Toda ruta protegida responde 401 con `WWW-Authenticate: Bearer error="insufficient_user_authentication"` y
`title: Sesion.SegundoFactorRequerido` si el token es del personal (Coordinador, MiembroDelComite,
AdministradorFinanciero, Direccion, PersonalInterno o la marca `RequiereSegundoFactor`) y su `amr` no trae `otp`
(`Seguridad/SesionConDosPasosMiddleware.cs`). El portal debe llevar a la persona a iniciar sesión de nuevo.
Postulantes, becarios, servicios y rutas anónimas no cambian.

## Estado

- Hecho: HU-62, HU-63, HU-64, HU-65 y HU-66. Avisos de cuenta bloqueada (HU-73) y de verificación en dos pasos fallida (HU-74).
