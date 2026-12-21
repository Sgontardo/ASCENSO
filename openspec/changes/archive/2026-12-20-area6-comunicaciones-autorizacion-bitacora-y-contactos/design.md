## Context

Este change cierra tres pendientes P0 internos de `Ascenso.Comunicaciones` (Área 6A) siguiendo los contratos congelados en `docs/acuerdos/contratos-interareas-areas6-7.md` (§3.1, §3.2, §5.2, §6.1, §9.1, §10.1 y §10.2) y reutilizando patrones ya validados en el repositorio:

- **`RegistroDeBitacora` en outbox:** patrón idéntico al implementado en `src/Administracion` en el Change `04` (`UnidadDeTrabajo.cs` y `DespachadorDeOutbox.cs`).
- **Autorización dinámica:** patrón de `IAutorizacion` y `AutorizacionHttp` ya existente en `src/Reporteria/Ascenso.Reporteria.{Application,Infrastructure}/Autorizacion/`.
- **Cliente M2M `client_credentials`:** patrón de `ProveedorDeTokenDeServicio` y `ManejadorTokenDeServicio` ya existente en `src/Desembolsos/Ascenso.Desembolsos.Infrastructure/Seguridad/AutenticacionDeServicio.cs`.

## Goals / Non-Goals

**Goals:**
- Garantizar que cada evento de dominio confirmado en `Comunicaciones` genere en la misma transacción un mensaje `RegistroDeBitacora` en el outbox y que `DespachadorDeOutbox` lo publique hacia Reportería sin deserializarlo como evento de dominio local.
- Reemplazar las validaciones por rol estático en `ConsultasController` y `PoliticaDeComunicacionController` por autorización dinámica (`IAutorizacion` + `PoliticaPersonal` con 2FA), soportando tipos personalizados `PersonalInterno` y aplicando cambios de permisos en la siguiente operación (I-T4).
- Implementar el adaptador HTTP real de contactos hacia `GET /internos/usuarios/{id}/contacto` de Administración con JWT M2M (`comunicaciones-administracion`) y caché corta configurable basada en `IReloj`.
- Mantener la suite de pruebas de `src/Comunicaciones/Ascenso.Comunicaciones.sln` en verde con TDD (`xUnit + NSubstitute + FluentAssertions`).

**Non-Goals:**
- No tocar `src/Administracion` ni retirar `[AllowAnonymous]` de `UsuariosInternosController` o `AutorizacionController` (pendiente del Change `15`).
- No implementar adaptadores HTTP de contactos hacia Área 1 (`Postulaciones`) ni Área 3 (`Programas`) (Tarea 2.2, Changes `10`, `12` y `15`).
- No crear migraciones EF Core, no introducir secretos ni valores en `docker-compose.yml` o `.env.example`, y no añadir referencias a `Moq`.

## Decisions

### D1 — Outbox `RegistroDeBitacora` alineado con Administración (§10.1)

En `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Persistencia/UnidadDeTrabajo.cs`, dentro de `ConfirmarAsync`, por cada evento de dominio confirmado (además de la fila en `_db.Bitacora` y el `MensajeDeOutbox` del evento de dominio), se encola un `MensajeDeOutbox` adicional:

- `Id = Guid.NewGuid()`
- `Tipo = "RegistroDeBitacora"`
- `Contenido` serializado con `SerializadorDeEventos.Opciones`: `{ eventoId = evento.EventoId, evento = tipo, agregado = entrada.Entity.GetType().Name, actorId = _usuario.Id.Valor, actorRol = _usuario.Rol, ocurridoEn = evento.OcurridoEn, datos = contenido }`
- `OcurridoEn = evento.OcurridoEn`
- `Correlacion = _correlacion.Id`

En `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Mensajeria/DespachadorDeOutbox.cs`, dentro de `ProcesarAsync`, si `mensaje.Tipo == "RegistroDeBitacora"`, se omite `SerializadorDeEventos.Deserializar` y la invocación de manejadores locales, y se procede directamente a `IPublicadorDeIntegracion.Publicar(mensaje, ct)` antes de marcar `ProcesadoEn`.

Los eventos de dominio de `Comunicaciones` ya excluyen contenido sensible (por ejemplo, `ConsultaAbierta`, `MensajeDeConsultaEnviado` y `ConsultaRespondida` no incluyen el texto de los mensajes ni datos socioeconómicos).

### D2 — Autorización dinámica por permiso y alcance (HU-76 / HU-77)

1. **Puerto en Application (`src/Comunicaciones/Ascenso.Comunicaciones.Application/Abstracciones/Autorizacion.cs`):**
   - `IAutorizacion`: `Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default);`
   - `ContextoDeAcceso(bool Activo, string? Tipo, IReadOnlySet<string> Permisos, bool Todos, IReadOnlyList<Guid> Programas, IReadOnlySet<Guid>? PersonasConConflicto = null, IReadOnlySet<Guid>? PostulantesComoAlterno = null)` con `SinAcceso`, `Tiene(string permiso)` y `CubrePrograma(Guid programaId)`.
   - `PermisosDeComunicaciones`: `ConfigurarComunicacionesDelPrograma` y `ResponderConsultas`.
   - `AutorizacionErrors.NoDisponible`: código `"Integracion.AutorizacionNoDisponible"` (mapeado a HTTP `503` por `ResultadoHttp`).
2. **Adaptadores en Infrastructure (`Autorizacion/AdaptadoresDeAutorizacion.cs`):**
   - `AutorizacionHttp`: `GET internos/autorizacion/contexto/{usuario.Valor}?roles={Uri.EscapeDataString(rol)}` contra `AREA7_AUTORIZACION_URL` (respaldo `COMUNICACIONES_ADMINISTRACION_URL`, timeout 5 s), usando `ManejadorTokenDeServicio`. Sin caché local para cumplir I-T4 (un cambio de permisos rige desde la siguiente operación). Mapea `alcance == "Todos"`, `tipo`, `permisos`, `programas`, `personasConConflicto` y `postulantesComoAlterno`. Ante fallo HTTP/JSON/timeout devuelve `AutorizacionErrors.NoDisponible` (fail-closed `503`).
   - `AutorizacionSimulada` (solo `Development`, bloqueada fuera de `Development` en `Program.cs`): permite `Asignar(Guid usuario, params Guid[] programas)` y `Configurar(Guid usuario, ContextoDeAcceso contexto)`. Permisos base por defecto: `Direccion` (`ConfigurarComunicacionesDelPrograma`, `Todos = true`), `Coordinador` (`ConfigurarComunicacionesDelPrograma`, `ResponderConsultas`, programas asignados), `AdministradorFinanciero` (`ResponderConsultas`, `Todos = true`), resto `SinAcceso`.
   - `AutorizacionNoDisponible`: devuelve siempre `AutorizacionErrors.NoDisponible`.
3. **Política HTTP y middleware (`ClaimsDeAscenso`, `ConfiguracionDeSeguridad`, `ContextoDeUsuarioMiddleware`):**
   - Añadir `RolPersonalInterno = "PersonalInterno"` y `PoliticaPersonal = "Personal"`.
   - `PoliticaPersonal` exige usuario autenticado, alguno de los roles `Direccion`, `Coordinador`, `AdministradorFinanciero`, `MiembroDelComite` o `PersonalInterno`, y `TieneSegundoFactor(contexto.User)`.
   - Añadir `RolPersonalInterno` a `RolesConocidos` en `ContextoDeUsuarioMiddleware`.
4. **Reglas de aplicación y controladores:**
   - `PoliticaDeComunicacionController`: `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]`. Tanto `ObtenerPoliticaDeComunicacion` (`ManejadorDeConsultaDePolitica`) como los tres comandos `PUT` (`ManejadoresDeRecordatorios.PuedeConfigurar`) consultan `IAutorizacion`: exigen `Tiene(PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma)` y `CubrePrograma(programaId)`. Si falla `IAutorizacion`, propagan el `503`.
   - `ConsultasController`: `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]` en `Bandeja`, `Responder` y `Derivar` (conservando `[Authorize]` en `Abrir`, `Mias`, `Obtener`, `Escribir`, `Cerrar` y `Adjunto`).
   - `AccesoAConsultas` y `CasosDeConsultas`: verifican `IAutorizacion`, exigen `Tiene(PermisosDeComunicaciones.ResponderConsultas)` y combinan conflictos/alternos locales (`IConflictosConocidos`) con los de `ContextoDeAcceso`. Si `contexto.Tipo == Consulta.RolAdministradorFinanciero`, solo puede ver/atender consultas con `DerivadaA == "AdministradorFinanciero"` y no puede re-derivar. Para el resto de tipos con `ResponderConsultas` (incluidos `Coordinador` y tipos `PersonalInterno`), puede atender si es alterno del solicitante, o si no tiene conflicto con él y `CubrePrograma(programaId)`.
   - En `ObtenerConsulta` y `DescargarAdjuntoDeConsulta`, si `_usuario.Rol` es `"Postulante"`, `"Becario"` o `"BecarioA"` y no es el solicitante, se devuelve `404 ConsultasErrors.NoEncontrada` sin invocar `IAutorizacion`. El personal sin permiso o fuera de alcance recibe `403 Error.AccesoDenegado`.

### D3 — Adaptador HTTP de contactos y token M2M (Tarea 2.1)

1. **`Seguridad/AutenticacionDeServicio.cs`:**
   - `ProveedorDeTokenDeServicio`: solicita `POST {KEYCLOAK_URL}/realms/{KEYCLOAK_REALM}/protocol/openid-connect/token` con `grant_type=client_credentials`, `client_id` y `client_secret`. Cachea el token por `clientId` con margen de seguridad (`expires_in - 60` s, o `expires_in / 2` si `<= 60` s), sincroniza con `SemaphoreSlim` por `clientId` y permite `Invalidar(clientId, token)` ante `401`.
   - `ManejadorTokenDeServicio` (`DelegatingHandler`): usa `COMUNICACIONES_ADMINISTRACION_CLIENT_ID` y `COMUNICACIONES_ADMINISTRACION_CLIENT_SECRET`. Cuando ambos están definidos adjunta `Authorization: Bearer` (y ante `401` invalida el token cacheado). Si faltan credenciales: en `Development` deja pasar sin cabecera (compatibilidad local hasta Change `15`); fuera de `Development` lanza `HttpRequestException` (fail-closed → `Integracion.*`).
2. **`Notificaciones/DirectorioDeDestinatarios.cs`:**
   - `DirectorioDeDestinatariosHttp`: resuelve `ClaseDeDestinatario.Usuario` con `GET internos/usuarios/{id}/contacto` (base `COMUNICACIONES_ADMINISTRACION_URL` o respaldo `AREA7_AUTORIZACION_URL`, timeout 5 s, con `ManejadorTokenDeServicio`).
   - Mapea `ContactoDelUsuarioDto(Guid UsuarioId, string Nombre, string? Correo, bool Activo, string? Tipo)` a `DestinatarioResuelto`: `Tipo` `"Postulante"` → `TipoDeDestinatario.Postulante`; `"Becario"`/`"BecarioA"` → `TipoDeDestinatario.Becario`; resto → `TipoDeDestinatario.Interno`. Conserva contactos con `Activo == false` para permitir avisos como `UsuarioDesactivado` en el Change `06`.
   - Caché corta en memoria (`ConcurrentDictionary<Guid, EntradaCache>`) usando `IReloj.Ahora`, con TTL configurable en `DirectorioDeDestinatarios:CacheSegundos` (por defecto `60` s; `<= 0` desactiva caché).
   - `404 Not Found` devuelve lista vacía (`Result.Exito([])`) sin cachear.
   - `401`, `403`, `5xx`, timeout o JSON inválido devuelven `DirectorioDeDestinatariosNoDisponible.NoDisponible` sin cachear, para que la bandeja reintente el evento.
   - Clases `Postulante`, `Becario`, `CoordinadorDelPrograma` y `Rol` devuelven `DirectorioDeDestinatariosNoDisponible.NoDisponible` hasta el Change `15` (Tarea 2.2).
3. **Registro en `DependencyInjection.cs`:**
   - Si `DirectorioDeDestinatarios:UsarSimulado` es `true` → `DirectorioDeDestinatariosSimulado` (bloqueado fuera de `Development`).
   - Si no, y `COMUNICACIONES_ADMINISTRACION_URL` o `AREA7_AUTORIZACION_URL` tiene valor → `DirectorioDeDestinatariosHttp`.
   - En otro caso → `DirectorioDeDestinatariosNoDisponible`.
   - `Program.cs` bloquea explícitamente `["DirectorioDeDestinatarios:UsarSimulado", "Autorizacion:UsarSimulado"]` fuera de `Development`.

### D4 — Sin cambios en `src/Administracion`

Verificado en el repositorio que `src/Postulaciones/.../NombreDeCuentaHttp.cs` llama a `/internos/usuarios/{cuentaId}/contacto` sin token y que `Desembolsos`, `GestionDeBecas`, `Postulaciones` y `Reporteria` llaman a `/internos/autorizacion/*` sin token. Por lo tanto, no se quita `[AllowAnonymous]` de `UsuariosInternosController` ni `AutorizacionController` en este change; el endurecimiento coordinado ocurre en el Change `15`.

### D5 — `docker-compose.yml`

En el servicio `comunicaciones`:
- Añadir `COMUNICACIONES_ADMINISTRACION_URL: http://administracion:8080`.
- Añadir `COMUNICACIONES_ADMINISTRACION_CLIENT_ID: ${COMUNICACIONES_ADMINISTRACION_CLIENT_ID:-comunicaciones-administracion}`.
- Añadir `administracion: { condition: service_started }` en `depends_on`.
- No escribir secretos ni tocar otros servicios.

## Risks / Trade-offs

- **Pruebas unitarias existentes de `Recordatorios`:** `ManejadoresDeRecordatoriosTests.cs` y `DesactivacionDeEvaluadorTests.cs` instancian `ManejadoresDeRecordatorios` directamente y deberán pasar el parámetro `IAutorizacion`. No se introduce `Moq` en ningún archivo nuevo (en `DesactivacionDeEvaluadorTests.cs`, que ya lo usa desde el Paso 00, solo se ajusta la llamada al constructor).
- **`ApiDePrueba` en integración:** deberá habilitar `Autorizacion:UsarSimulado = true` y llamar a `Asignar(CoordinadorDelPrograma, ProgramaConCoordinador)` para mantener en verde las pruebas existentes de `ConsultasTests` y `RecordatoriosTests`.
- **Modo simulado de contactos en `Development`:** `appsettings.Development.json` mantiene `DirectorioDeDestinatarios:UsarSimulado: true` hasta el Change `15` porque Áreas 1 y 3 aún no exponen contactos reales; las pruebas de integración de `DirectorioDeDestinatariosHttp` lo sobreescriben a `false` y validan el adaptador real contra un `HttpMessageHandler` controlado.
