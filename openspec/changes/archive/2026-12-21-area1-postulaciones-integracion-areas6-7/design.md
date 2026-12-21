## Context

Primer change del Bloque B: cierra todas las brechas contractuales del **Área 1 (`Ascenso.Postulaciones`)** con las Áreas 4, 6 y 7, siguiendo `docs/acuerdos/contratos-interareas-areas6-7.md` (§3.1, §4.1, §5.1, §5.3, §6.1, §8.1, §8.2 y §10) y `src/Desembolsos/CONTRATOS-PENDIENTES.md` §5.1. No requiere migración EF Core y reutiliza el patrón `RegistroDeBitacora` del publicador HTTP ya mergeado en `src/Desembolsos` (PR #240).

## Goals / Non-Goals

**Goals:**
- Habilitar validación de emisor interno y público (`ValidIssuers`) y audiencia por defecto `postulaciones-api`.
- Emitir `identificacion` normalizada en eventos de alta y actualización de perfil para propagación a Keycloak (HU-40/HU-41).
- Exponer los 3 endpoints internos requeridos por Comunicaciones (`2.2`), Administración HU-79 (`6.5`) y Administración CA-78.6 (`6.3`).
- Integrar autorización dinámica (`IAutorizacion`) con proyección socioeconómica `VerDatosSocioeconomicos` (CA-77.3) y 2FA.
- Entregar eventos a múltiples destinos (`EVENTOS_DESTINOS`) y publicar `RegistroDeBitacora` saneado hacia Reportería sin duplicar filas en `postulaciones.outbox`.

**Non-Goals:**
- No modificar `src/Evaluacion`, `src/Programas`, `src/Desembolsos`, `src/GestionDeBecas`, `src/Comunicaciones`, `src/Reporteria` ni `src/Administracion`.
- No exigir todavía JWT M2M obligatorio en las rutas internas de Administración (corresponde al Change `15`).
- No añadir migraciones EF Core, secretos ni referencias a `Moq`.

## Decisions

### D1 — `ValidIssuers`, audiencia `postulaciones-api` y roles (`ConfiguracionDeSeguridad.cs`)

- Cambiar audiencia por defecto: `var audiencia = configuration["KEYCLOAK_AUDIENCE"] ?? "postulaciones-api";` (mantiene compatibilidad con `ApiDePrueba.cs`, que pasa explícitamente `KEYCLOAK_AUDIENCE = "ascenso-postulaciones"`).
- Reemplazar `ValidIssuer = emisorPublico` singular por `ValidIssuers` con `autoridad.TrimEnd('/')` y (si no está vacío) `emisorPublico.TrimEnd('/')`, deduplicados con `StringComparer.OrdinalIgnoreCase`.
- Añadir políticas:
  - `PersonalConSegundoFactor`: autenticado, claim `amr == "otp"` y rol en `["Coordinador de programa", "Coordinador", "MiembroDelComite", "Direccion", "AdministradorFinanciero", "PersonalInterno"]`.
  - `BusquedaDePostulantes`: autenticado y (`IsInRole("ServicioInterno")` **o** cumple `PersonalConSegundoFactor`).
- En `LecturaDeCiclos` y `ContextoDeUsuarioMiddleware`: reconocer `"Coordinador"` además de `"Coordinador de programa"`.
- Exponer `IReadOnlyCollection<string> Roles` y `bool TieneSegundoFactor` en `IContextoDeUsuario` / `ContextoDeUsuario` con valores por defecto seguros para no romper dobles/mocks existentes.

### D2 — Emisión de `identificacion` en eventos de perfil (§4.1 y §11.1)

- `EventosDelPostulante.cs`:
  - `PerfilDePostulanteRegistrado(Guid EventoId, PostulanteId PostulanteId, CuentaId CuentaId, string Identificacion, DateTimeOffset OcurridoEn)`
  - `PerfilDePostulanteActualizado(Guid EventoId, PostulanteId PostulanteId, CuentaId CuentaId, string Identificacion, IReadOnlyList<string> CamposCambiados, DateTimeOffset OcurridoEn)`
- En `Postulante.Registrar` y `Postulante.Actualizar`: pasar `Identificacion.ToString()` (formato normalizado `{Tipo}-{NumeroNormalizado}`, p. ej. `"V-12345678"`).
- **Compatibilidad con `PerfilApiTests.PutPerfil_RegistraElEventoConLosCamposCambiadosSinValoresSocioeconomicos_FA5_RD104`:** no incluir `correo`, `telefono`, `direccion`, `ingresoFamiliar` ni `integrantes` en los eventos (solo el valor de `Identificacion` y los nombres de `CamposCambiados`).

### D3 — `GET /internos/personas/{personaId}/contacto` (Tarea `2.2`, §3.1)

- En `PostulantesController`: `[HttpGet("internos/personas/{personaId:guid}/contacto")]`, `[Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
- Query `ObtenerContactoInterno(Guid PersonaId)` → `ContactoDePersonaDto(Guid PersonaId, Guid? CuentaId, string Nombre, string Correo, string? Telefono)`.
- `PersonaId == Guid.Empty` → `400` (`Error.Validacion`); postulante inexistente → `404` (`PostulanteErrors.NoEncontrado`); si `Guid.TryParse(postulante.CuentaId.Valor, out var cuentaGuid)` es válido, consultar `INombreDeCuentaPort.Obtener(cuentaGuid, ct)` (si falla → `503` fail-closed según §3.1); si `cuentaId` legado no es Guid, `cuentaId = null` y error `503` al no poder resolver el nombre.
- Prohibido devolver `direccion`, `ingresoFamiliar`, `integrantes`, `identificacion` ni datos académicos.

### D4 — `GET /internos/postulantes/buscar?termino=&programaId=` (Tarea `6.5`, HU-79, §8.2)

- En `PostulantesController`: `[HttpGet("internos/postulantes/buscar")]`, `[Authorize(Policy = PoliticasDeAutorizacion.BusquedaDePostulantes)]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
- Query `BuscarPostulantesParaConflictoQuery(string? Termino, Guid? ProgramaId, bool EsServicioInterno)` → `IReadOnlyList<PostulanteParaConflictoDto>` con `PostulanteParaConflictoDto(Guid PersonaId, Guid? PostulacionId, string Nombre, string Identificacion, Guid? ProgramaId, string? NombrePrograma)`.
- Validación: `termino` recortado obligatorio con longitud `>= 2`; si no, `400` (`Error.Validacion`).
- Autorización cuando `!EsServicioInterno`: consultar `IAutorizacion.ObtenerAsync(...)`; si falla → `503`; si `!acceso.Activo || !acceso.Tiene(PermisosDePostulaciones.DeclararConflictoDeInteres)` → `403` uniforme; si `ProgramaId.HasValue && !acceso.CubrePrograma(ProgramaId.Value)` → `403`; si `!ProgramaId.HasValue && !acceso.AlcanceTodos`, limitar a `acceso.Programas` (si vacío, retornar `[]`).
- Persistencia (`IBusquedaDePostulantes` en `Infrastructure/Persistencia/`): consulta de solo lectura sobre `Postulantes` + `Postulaciones` (respetando `programaId` / `programasPermitidos`), normalizando el término para coincidencia por identificación (`NumeroIdentificacion` y `"{Tipo}-{Numero}"`) y resolviendo nombres vía `INombreDeCuentaPort` (en lote acotado con caché por solicitud) para coincidencia case-insensitive por nombre; `NombrePrograma` best-effort desde `IProgramasParaCiclos` o `CicloRegistro.Elegibilidad` sin fallar si no está disponible; máximo **20** elementos; cero datos sensibles (RD-25).

### D5 — `GET /internos/periodos/{codigo}/en-uso` (Tarea `6.3`, CA-78.6, §8.1)

- En `CiclosController`: `[HttpGet("internos/periodos/{codigo}/en-uso")]`, `[Authorize(Policy = PoliticasDeAutorizacion.ServicioInterno)]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
- Query `ConsultarUsoDePeriodoQuery(string Codigo)` → `UsoDePeriodoDto(string Codigo, bool EnUso, string? Motivo)`.
- Validar `codigo` contra `^\d{4}-[12]$`; si no cumple → `400` (`Error.Validacion`).
- `IConsultaUsoDePeriodo` en `Infrastructure/Persistencia/`: `db.Ciclos.AsNoTracking().AnyAsync(c => c.PeriodoAcademico == codigo, ct)` (cubre ciclos en cualquier estado y postulaciones ligadas por FK). Si `enUso == true`, devolver motivo descriptivo; ante fallo de BD → `503`.

### D6 — Autorización dinámica `IAutorizacion` y proyección CA-77.3 (Tareas `4.1` y `4.2`)

- Puerto `IAutorizacion` (`Application/Abstracciones/Autorizacion.cs`), `ContextoDeAutorizacion(bool Activo, string Tipo, IReadOnlySet<string> Permisos, bool AlcanceTodos, IReadOnlySet<Guid> Programas)` y constantes `PermisosDePostulaciones`: `VerificarPostulaciones`, `AnularResultadoNoElegible`, `PublicarConvocatorias`, `VerDatosSocioeconomicos`, `DeclararConflictoDeInteres`.
- `AutorizacionHttp` (`Infrastructure/Adaptadores/Autorizacion.cs`): `GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{usuarioId}`, sin caché (HU-76 I-T4), timeout 5s, fail-closed `503` (`Error.ServicioNoDisponible("Area7.AutorizacionNoDisponible", ...)`). Si existen `POSTULACIONES_ADMINISTRACION_CLIENT_ID` y `POSTULACIONES_ADMINISTRACION_CLIENT_SECRET`, adjunta JWT M2M con `AutenticacionDeServicio` (`destino: "ADMINISTRACION"`); en etapa de transición antes de Change `15`, si faltan esas credenciales permite la llamada sin bloquearse.
- `AutorizacionSimulada` (activa cuando `usarAdaptadoresSimulados == true`): permite overrides por `usuarioId` para pruebas; sin override, deriva permisos base del rol del JWT (`Coordinador` / `Coordinador de programa` → permisos base de Coordinador + programas del JWT; `Direccion` → permisos base sin `VerDatosSocioeconomicos`, alcance global; `AdministradorFinanciero` → permisos base sin `VerDatosSocioeconomicos`; `MiembroDelComite` → `EvaluarPostulaciones` + `VerDatosSocioeconomicos`) para conservar intactas las pruebas existentes.
- `AutorizacionNoDisponible`: fail-closed `503` cuando `!usarAdaptadoresSimulados` y falta `AREA7_AUTORIZACION_URL`.
- **CA-77.3 en `PostulantesController.ObtenerPerfilPostulante` (`GET /postulantes/{id}`):** cambiar política a `PersonalConSegundoFactor`. En `ObtenerPerfilPostulanteQueryHandler`: si no es dueño, consultar `IAutorizacion`; si falla → `503`; si `!acceso.Activo` → `403`; `incluirSocioeconomicos = acceso.Tiene(PermisosDePostulaciones.VerDatosSocioeconomicos) && (acceso.AlcanceTodos || (acceso.Programas.Count > 0 && await repositorio.TienePostulacionEnviadaEnProgramasAsync(postulante.Id, acceso.Programas, ct)))`. Así, `AdministradorFinanciero`, `Direccion`, un tipo personalizado sin `VerDatosSocioeconomicos`, o un `Coordinador` fuera del programa ven el perfil con `ingresoFamiliar = null` e `integrantes = null` (preserva `PerfilApiTests.GetPerfilDePostulante_UnCoordinadorAjenoNoVeLosDatosSocioeconomicos_CA015`).
- Validar también permiso dinámico en `PublicarCicloCommand` / `ModificarCicloCommand` (`PublicarConvocatorias` + alcance), `VerificarDocumentos` (`VerificarPostulaciones`) y `AnularResultado` (`AnularResultadoNoElegible`).

### D7 — Multidestino `EVENTOS_DESTINOS`, `RegistroDeBitacora` hacia Reportería y Compose (Tarea `4.3`, §10)

- **Pitfall crítico (`DespachadorDeOutboxTests.cs` líneas 55 y 90):** esas pruebas ejecutan `db.Outbox.AsNoTracking().SingleAsync(o => o.PersonaId == postulanteId)`. Por lo tanto, **NO** se debe insertar una segunda fila en `postulaciones.outbox`.
- Seguir el patrón probado de `src/Desembolsos` (PR #240):
  - Actualizar `PublicadorDeIntegracionHttp` (`Infrastructure/Mensajeria/Publicadores.cs`) para recibir `IReadOnlyList<Uri> destinos` (parseando `EVENTOS_DESTINOS` + respaldo `POSTULACIONES_EVENTOS_DESTINO_URL`, separados por `,` o `;`, deduplicados) y `IServiceScopeFactory? scopes`.
  - Entregar el sobre de evento de dominio a cada destino.
  - Cuando un destino sea Reportería (`destino.Host.Contains("reporteria", StringComparison.OrdinalIgnoreCase)` o coincida con `POSTULACIONES_BITACORA_DESTINO_URL`), enviar adicionalmente un `POST` con el sobre común `RegistroDeBitacora`:
    - `eventoId`: determinista `new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"bitacora:{mensaje.EventoId:D}"))[..16])`.
    - `tipo`: `"RegistroDeBitacora"`, `origen`: `"Ascenso.Postulaciones"`.
    - `contenido`: `{ registroId: mensaje.EventoId, evento: mensaje.Nombre, agregado, actorId (Guid? si parsea), actorRol, ocurridoEn, programaId, personaAfectadaId: mensaje.PersonaId, datos }` con `datos` saneado (nunca `ingresoFamiliar`, `integrantes`, `composicionFamiliar`, contraseñas, tokens ni OTP).
- `docker-compose.yml` (SOLO bloque `postulacion`): agregar `AREA7_AUTORIZACION_URL: http://administracion:8080`, `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;http://administracion:8080/internos/eventos;${EVENTOS_DESTINOS:-};${POSTULACIONES_EVENTOS_DESTINO_URL:-}"` y `administracion: { condition: service_started }` en `depends_on`.
- `.env.example`: añadir vacías `POSTULACIONES_ADMINISTRACION_CLIENT_ID=` y `POSTULACIONES_ADMINISTRACION_CLIENT_SECRET=` (0 secretos).

## Risks / Trade-offs

- **Regresión en `DespachadorDeOutboxTests` por `SingleAsync`** → Mitigado publicando `RegistroDeBitacora` desde `PublicadorDeIntegracionHttp` sin insertar una segunda fila en `postulaciones.outbox`.
- **Regresión en `PerfilApiTests` por datos sensibles en `DatosJson`** → Mitigado emitiendo solo `Identificacion` (requerida por §4.1) sin valores de `correo`, `telefono`, `direccion`, `ingresoFamiliar` ni `integrantes`.
- **Dependencia de `INombreDeCuentaPort` al buscar por nombre en `/internos/postulantes/buscar`** → Mitigado resolviendo en lote acotado con caché por solicitud; ante coincidencia exacta/parcial por identificación evita llamadas innecesarias.
- **Autenticación M2M contra Administración antes de Change `15`** → Mitigado adjuntando token solo cuando `POSTULACIONES_ADMINISTRACION_CLIENT_ID/SECRET` están configuradas durante la transición.
