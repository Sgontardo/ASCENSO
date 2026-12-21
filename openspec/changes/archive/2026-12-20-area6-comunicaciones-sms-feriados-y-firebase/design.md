## Context

`Ascenso.Comunicaciones` cierra su núcleo autocontenido del Bloque A incorporando tres capacidades pendientes sobre la base ya mergeada de los Changes `05`, `06` y `07`: canal adicional SMS por programa (HU-62 FA-3), feriados configurables para días hábiles (HU-66 FA-1/CA-66.5) y almacenamiento externo de adjuntos de consultas en Firebase Storage sin `bytea` (RD-01 / RN-13). Se respeta el patrón existente en `src/Desembolsos` para Firebase Storage (`Google.Cloud.Storage.V1` `4.10.0` y `compose.firebase.yml`) y las reglas de `Program.cs` para prohibir adaptadores simulados fuera de `Development`.

## Goals / Non-Goals

**Goals:**
- Habilitar entrega adicional por SMS configurable por `programaId` sin afectar el registro de la notificación de plataforma ni la entrega por correo.
- Excluir feriados configurados (`YYYY-MM-DD`) junto a sábados y domingos en el conteo de días hábiles de consultas.
- Persistir y leer adjuntos de consultas únicamente a través de `IAlmacenDeArchivos` (Firebase Storage fuera de desarrollo, memoria solo en `Development`) y eliminar la tabla `bytea` `comunicaciones.adjunto_de_consulta`.
- Mantener compatibilidad total con las pruebas unitarias y de integración existentes.

**Non-Goals:**
- No modificar `src/Reporteria` (corresponde al Change `09`).
- No modificar `src/Administracion` ni exigir tokens M2M en rutas internas de Administración (corresponde al Change `15`).
- No introducir secretos ni referencias nuevas a `Moq`.

## Decisions

### D1 — Canal SMS configurable por programa (Tarea `6.1` · HU-62 FA-3)

1. **Modelo de dominio (`Domain/Notificaciones/ValoresDeNotificacion.cs`):**
   - Agregar propiedad `string? Telefono` a `Destinatario` (parámetro opcional `string? telefono = null` en `Destinatario.Crear(...)` para mantener 100% compatibilidad con pruebas existentes).
   - Agregar propiedad calculada `bool TieneTelefono => Telefono is not null`.
   - Normalización: recortar espacios, aceptar `+` inicial opcional más dígitos y separadores habituales (` `, `-`, `(`, `)`), conservando únicamente el `+` inicial y los dígitos. Si el valor queda vacío, contiene caracteres inválidos o tiene menos de 7 o más de 20 dígitos, tratar como `null` (mismo criterio que `CorreoValido`: no rechaza la notificación de plataforma).
   - **Pitfall crítico de compatibilidad (`NotificacionTests.FA_3_ConSmsDelProgramaTambienHayEntregaPorSms`):** en `NotificacionTests.cs`, `Nueva(adicionales: Canal.Sms)` construye un `Destinatario` **sin teléfono** y afirma que `Entregas` contiene `[Canal.Correo, Canal.Sms]`. Por lo tanto, `Notificacion.Crear` **NO debe omitir** la creación de `Entrega(Canal.Sms)` cuando `destinatario.Telefono` es `null`. La validación del teléfono ocurre al intentar enviar en `CanalDeSms.EnviarAsync`.

2. **Persistencia (`ComunicacionesDbContext.MapearNotificacion`):**
   - Mapear `destinatario.Property(d => d.Telefono).HasColumnName("destinatario_telefono").HasMaxLength(30);`.
   - Agregar explícitamente `destinatario.Ignore(d => d.TieneTelefono);` (pitfall EF Core 8 en `ComplexProperty`: toda propiedad calculada debe ignorarse).

3. **Propagación en directorio y creador:**
   - `DestinatarioResuelto` (`Application/Notificaciones/PuertosDeNotificaciones.cs`): añadir parámetro opcional `string? Telefono = null`.
   - `CreadorDeNotificaciones.cs`: pasar `resuelto.Telefono` a `Destinatario.Crear(..., resuelto.Telefono)`.
   - `DirectorioDeDestinatariosSimulado`: leer `contacto["Telefono"]`.
   - `DirectorioDeDestinatariosHttp.ContactoDelUsuarioDto`: añadir `string? Telefono = null` (100% retrocompatible con respuestas actuales de Administración).

4. **Puerto, canal y adaptadores (`Application/Notificaciones/PuertosDeNotificaciones.cs` e `Infrastructure/Notificaciones/CanalesDeSms.cs`):**
   - Puerto `ICanalSms`: `Task<Result> EnviarAsync(string telefono, string mensaje, CancellationToken ct = default);`.
   - `CanalDeSms : ICanalDeEnvio` (`Canal => Canal.Sms`): si `!notificacion.Destinatario.TieneTelefono`, retorna `Result.Fallo(new Error("Integracion.SmsSinTelefono", ...))` para que la entrega registre falla y reintentos sin afectar plataforma ni correo. Construye texto plano conciso (`ASCENSO · {titulo}: {QueOcurrio} {Accion}`, sin datos socioeconómicos, acotado a `<= 320` caracteres) y delega en `ICanalSms.EnviarAsync`.
   - `CanalSmsHttp` (cuando `SMS_WEBHOOK_URL` está definida): `HttpClient` nombrado (`Timeout = 5s`), `POST {SMS_WEBHOOK_URL}` con JSON `{ telefono, mensaje }` y header opcional `Authorization: Bearer {SMS_API_KEY}` si `SMS_API_KEY` no está vacía; fallos HTTP, timeout o status no-2xx retornan `Error("Integracion.SmsNoEnviado", ...)`.
   - `CanalSmsEnLog` (respaldo cuando `SMS_WEBHOOK_URL` está vacía): registra log informativo sin datos sensibles ni número completo y devuelve `Result.Exito()`, siguiendo el patrón de `CanalDeCorreoEnLog`.

5. **Configuración por programa (`CanalesDelProgramaDesdeConfiguracion : ICanalesDelPrograma`):**
   - Reemplaza `SinCanalesAdicionales` en `DependencyInjection.cs`.
   - Lee `Notificaciones:ProgramasConSms` (array o string) y `NOTIFICACIONES_PROGRAMAS_CON_SMS` (GUIDs separados por coma o punto y coma).
   - Si `programaId` pertenece al conjunto devuelve `[Canal.Sms]`; de lo contrario devuelve `[]`.
   - Ante cualquier token que no sea un GUID válido lanza `InvalidOperationException` al iniciar (fail-fast).

6. **Pitfall de `ApiDePrueba.cs`:**
   - Actualmente las líneas 93–94 ejecutan `services.RemoveAll<ICanalDeEnvio>(); services.AddSingleton<ICanalDeEnvio>(Correo);`, lo cual eliminaría `CanalDeSms`.
   - Debe conservarse `CanalDeSms` (eliminando solo el descriptor de `CanalDeCorreo*` o re-registrando `ICanalDeEnvio` con `Correo` y `CanalDeSms`) y sustituir `ICanalSms` por un doble `CanalSmsDePrueba` expuesto como `_api.Sms`. No activar SMS por defecto para `ProgramaConCoordinador` para no alterar pruebas existentes.

### D2 — Feriados configurables en `CalendarioHabil` (Tarea `6.2` · HU-66)

- `CalendarioHabil.DiasHabilesEntre(DateTime desde, DateTime hasta, IReadOnlySet<DateOnly>? feriados = null)` en `Domain/Consultas/Consulta.cs`: mantener firma retrocompatible; excluir `DayOfWeek.Saturday`, `DayOfWeek.Sunday` y cualquier `DateOnly` presente en `feriados`.
- `IHorarioDeLaFundacion` (`Application/Recordatorios/PuertosDeRecordatorios.cs`): agregar propiedad con implementación por defecto `IReadOnlySet<DateOnly> Feriados => EmptyFeriados;` (instancia estática vacía) para no romper dobles/mocks existentes.
- `HorarioDeLaFundacion` (`Infrastructure/Recordatorios/AdaptadoresDeRecordatorios.cs`): leer `Fundacion:Feriados` (sección/array o string) y `FUNDACION_FERIADOS` (fechas `YYYY-MM-DD` separadas por coma o punto y coma), validando con `DateOnly.TryParseExact(..., "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)`; ante cualquier fecha malformada lanzar `InvalidOperationException` en construcción/arranque (fail-fast).
- `CasosDeConsultas.DiasHabiles`: pasar `_horario.Feriados` a `CalendarioHabil.DiasHabilesEntre(...)`.

### D3 — Firebase Storage para adjuntos de consultas y eliminación de `bytea` (Tareas `5.1` y `5.2` Comunicaciones · RD-01 / RN-13)

- **Dependencia:** agregar `Google.Cloud.Storage.V1` versión `4.10.0` en `Ascenso.Comunicaciones.Infrastructure.csproj` (misma versión exacta que `src/Desembolsos`).
- **Puerto `IAlmacenDeArchivos` (`Application/Abstracciones/AlmacenDeArchivos.cs`):**
  - `Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default);`
  - `Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default);`
  - `Task<Result> EliminarAsync(string ruta, CancellationToken ct = default);`
  - Error estándar: `Integracion.AlmacenDeArchivosNoDisponible` (mapeado a HTTP `503 Service Unavailable`).
- **Implementaciones (`Infrastructure/Almacenamiento/AlmacenDeArchivos.cs`):**
  - `AlmacenDeArchivosFirebase`: inicialización perezosa reintentable con `GoogleCredential.FromFile(...)` + `StorageClient.Create(...)` (mismo patrón seguro de `src/Desembolsos`), leyendo `FIREBASE_STORAGE_BUCKET` y `FIREBASE_CREDENTIALS_PATH`. `UploadObjectAsync`, `DownloadObjectAsync` devolviendo `Result.Exito<byte[]?>(null)` ante `GoogleApiException` `404`, y `DeleteObjectAsync` ignorando `404`. Errores de credenciales, configuración o red retornan `Integracion.AlmacenDeArchivosNoDisponible` (fail-closed, sin degradar a disco ni BD).
  - `AlmacenDeArchivosEnMemoria`: `ConcurrentDictionary<string, byte[]>`, activo solo cuando `AlmacenDeArchivos:UsarSimulado` es `true`.
  - `AlmacenDeArchivosNoDisponible`: cuando no está en modo simulado y faltan `FIREBASE_STORAGE_BUCKET` o `FIREBASE_CREDENTIALS_PATH`, retorna siempre `Integracion.AlmacenDeArchivosNoDisponible` (fail-closed).
- **Seguridad en arranque (`Program.cs`):** añadir `"AlmacenDeArchivos:UsarSimulado"` a `clavesSimuladas` para prohibirlo fuera de `Development`. Configurar `"AlmacenDeArchivos": { "UsarSimulado": true }` en `appsettings.Development.json` y en `ApiDePrueba.cs`.
- **Puerto e implementación de adjuntos:**
  - `IAdjuntosDeConsultas` (`Application/Consultas/PuertosDeConsultas.cs`):
    - `Task<Result> GuardarAsync(Guid consultaId, Guid adjuntoId, string tipoDeContenido, byte[] contenido, CancellationToken ct = default);`
    - `Task<Result<byte[]?>> LeerAsync(Guid consultaId, Guid adjuntoId, CancellationToken ct = default);`
  - Reemplazar `AdjuntosDeConsultasEnBase` y eliminar `AdjuntoDeConsultaGuardado` por `AdjuntosDeConsultasEnAlmacen : IAdjuntosDeConsultas` usando clave sanitizada determinística `$"comunicaciones/consultas/{consultaId:D}/{adjuntoId:D}"` (nunca incluir el nombre original del archivo en la clave del bucket).
- **Comportamiento transaccional (`CasosDeConsultas.cs`):**
  - `AbrirConsulta`: ejecutar `await GuardarAdjuntoAsync(...)` **antes** de `_consultas.Agregar(...)`; si falla, retornar el `Error` (`503`) sin agregar ni confirmar la transacción.
  - `EscribirEnConsulta` y `ResponderConsulta`: si `mensaje.Valor.AdjuntoId == adjunto.Valor?.Id`, ejecutar `await GuardarAdjuntoAsync(...)`; si falla, retornar el `Error` (`503`) para que `TransaccionBehavior` no confirme cambios.
  - `DescargarAdjuntoDeConsulta`: leer con `var lectura = await _adjuntos.LeerAsync(consulta.ConsultaId, adjunto.Id, ct);`; si `lectura.EsFallo` retornar `lectura.Error` (`503`); si `lectura.Valor is null` retornar `ConsultasErrors.NoEncontrada` (`404`).
- Quitar el mapeo de `AdjuntoDeConsultaGuardado` en `ComunicacionesDbContext.MapearProyeccionesDeConsultas`.

### D4 — Migración EF Core única, overlay `compose.firebase.yml` y `.env.example`

- **Migración única `Hu65AdjuntosEnFirebaseYSms`** en `Infrastructure/Persistencia/Migraciones/` (generada con `dotnet ef migrations add`):
  1. `DropTable(name: "adjunto_de_consulta", schema: "comunicaciones")`.
  2. `AddColumn<string>(name: "destinatario_telefono", schema: "comunicaciones", table: "notificacion", type: "character varying(30)", maxLength: 30, nullable: true)`.
- **Overlay `src/Comunicaciones/compose.firebase.yml`** siguiendo el patrón exacto de `src/Desembolsos/compose.firebase.yml`:
  - Servicio `comunicaciones`.
  - `AlmacenDeArchivos__UsarSimulado: "false"`.
  - `FIREBASE_CREDENTIALS_PATH: /run/secrets/firebase-comunicaciones.json`.
  - `FIREBASE_STORAGE_BUCKET: ${FIREBASE_STORAGE_BUCKET:?Define FIREBASE_STORAGE_BUCKET en .env}`.
  - Volumen `${COMUNICACIONES_FIREBASE_ARCHIVO:?Define COMUNICACIONES_FIREBASE_ARCHIVO en .env}:/run/secrets/firebase-comunicaciones.json:ro`.
- **`.env.example`**: documentar vacías (0 secretos): `SMS_WEBHOOK_URL=`, `SMS_API_KEY=`, `NOTIFICACIONES_PROGRAMAS_CON_SMS=`, `FUNDACION_FERIADOS=`, `COMUNICACIONES_FIREBASE_ARCHIVO=`.

## Risks / Trade-offs

- **Regresión en `NotificacionTests.FA_3_ConSmsDelProgramaTambienHayEntregaPorSms`** → Mitigado manteniendo la creación de `Entrega(Canal.Sms)` en `Notificacion.Crear` incluso sin teléfono y validando en `CanalDeSms.EnviarAsync`.
- **Pérdida de `CanalDeSms` en `ApiDePrueba.cs`** → Mitigado conservando `CanalDeSms` al sustituir el canal de correo y registrando `CanalSmsDePrueba` para `ICanalSms`.
- **Adjuntos huérfanos en Storage si falla el commit posterior en PostgreSQL** → Mitigación aceptable en esta etapa (mejor que persistir metadatos apuntando a un objeto inexistente); el puerto `EliminarAsync` deja preparada la limpieza compensatoria si se requiere.
- **Datos antiguos en `comunicaciones.adjunto_de_consulta`** → La migración elimina la tabla `bytea` según RD-01 / RN-13; no existe aún tráfico productivo.
