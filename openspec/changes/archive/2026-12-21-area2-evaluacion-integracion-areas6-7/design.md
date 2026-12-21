# Diseño técnico — `area2-evaluacion-integracion-areas6-7`

Referencias obligatorias:

- Acuerdo congelado: `docs/acuerdos/contratos-interareas-areas6-7.md` (§5.3, §6, §7.1, §7.2, §9, §10).
- Evento de origen: `src/Administracion/Ascenso.Administracion.Domain/Usuarios/EventosDeUsuario.cs` (`UsuarioDesactivado(UsuarioId, Tipo, Clase, Motivo, OcurridoEn)`).
- Flujo existente en Evaluación: `AnularEvaluacionesDelMiembroDesactivado`, `ComiteEvaluador.DesactivarMiembro`, `Evaluacion.AnularPorDesactivacionDelMiembro`, `PublicadorDeIntegracionHttp`, `AlcanceDelProgramaBehavior`, `EvaluacionDbContext`.

## Decisión 1 — Consumo de `UsuarioDesactivado` en `POST /internos/eventos` (Tarea 1.2, CA-75.5)

- **Autenticación del receptor:** ampliar `PoliticaIntegracionDeEventos` en `Api/Seguridad/ConfiguracionDeSeguridad.cs` para aceptar rol `Integracion`, rol `ServicioInterno` o rol `Coordinador` con segundo factor (`amr=otp`), alineado con §5.3 del acuerdo. Nunca anónimo (`401`).
- **Enrutamiento en `EventosInternosController`:**
  - Añadir constante `public const string UsuarioDesactivado = "UsuarioDesactivado";`.
  - En `Recibir`, añadir `case UsuarioDesactivado:` que lea `usuarioId` desde `sobre.Contenido` aceptando cadena UUID (`"usuarioId": "guid"`) o el objeto del value object (`"usuarioId": { "valor": "guid" }`), `motivo` opcional (`string?`) y `ocurridoEn` desde `contenido` o desde `sobre.OcurridoEn` (respaldo `DateTimeOffset.UtcNow` solo si ambos faltan? Mejor usar `sobre.OcurridoEn ?? ahora` en el handler). Si `usuarioId` falta o es `Guid.Empty`, devolver `400 Bad Request` (`SobreDeEventoInvalido`).
  - Despachar `ProcesarUsuarioDesactivado(Guid EventoId, Guid UsuarioId, string? Motivo, DateTimeOffset? OcurridoEn)` (`IComando`, `IRequest<Result<UsuarioDesactivadoProcesadoDto>>`, **sin** `IRequiereProgramaACargo`).
- **Repositorios nuevos de soporte:**
  - `IComiteEvaluadorRepository.ObtenerActivosDelMiembro(UsuarioId usuarioId, CancellationToken ct = default)`: devuelve los agregados `ComiteEvaluador` donde `Miembros` contiene `usuarioId` con `EstaActivo == true` (en todos los programas).
  - `IEvaluacionRepository.ObtenerPendientesDelEvaluador(UsuarioId evaluadorId, CancellationToken ct = default)`: devuelve las evaluaciones con `EvaluadorId == evaluadorId` y `Estado` en `Asignada` o `EnBorrador` (en todos los programas).
- **Comando y manejador (`Application/Evaluaciones/UsuarioDesactivado/`):**
  - `ProcesarUsuarioDesactivadoHandler` verifica idempotencia con `IRegistroDeEventosProcesados.YaFueProcesado(eventoId, nameof(ProcesarUsuarioDesactivadoHandler), ct)`. Si ya fue procesado, devuelve `200 OK` con `UsuarioDesactivadoProcesadoDto(YaProcesado: true, ComitesDesactivados: 0, EvaluacionesAnuladas: 0)`.
  - En la misma transacción (`TransaccionBehavior`):
    1. Para cada comité activo del usuario, llama `comite.DesactivarMiembro(usuarioId, ahora)` (si era jefatura, libera `JefaturaId` y registra `MiembroDesactivadoDelComite`).
    2. Para cada evaluación pendiente (`Asignada` o `EnBorrador`), llama `evaluacion.AnularPorDesactivacionDelMiembro(ahora)` (emite `EvaluacionAnulada` con `MotivoDeAnulacion.MiembroDesactivado`, lo que alerta al Coordinador y deja la postulación para reasignación). Las evaluaciones `Enviada` NO se tocan.
    3. Llama `MarcarProcesado(eventoId, nameof(ProcesarUsuarioDesactivadoHandler), ct)`.
  - Si el usuario no pertenece a ningún comité ni tiene evaluaciones pendientes, igualmente marca el evento como procesado y devuelve `200 OK` con contadores en `0`.
  - Nota: si el evento `MiembroDesactivadoDelComite` se despacha posteriormente por el outbox, `AnularEvaluacionesDelMiembroDesactivado` es inocuo sobre las evaluaciones ya anuladas.

## Decisión 2 — Autorización dinámica D-A7-08 + 2FA + `PersonalInterno` (Tareas 4.1 y 4.2)

- **Puerto (`Application/Abstracciones/Autorizacion.cs`):**
  - `public sealed record ContextoDeAutorizacion(Guid UsuarioId, bool Activo, string Tipo, IReadOnlySet<string> Permisos, string Alcance, IReadOnlySet<Guid> Programas)` con `bool Tiene(string permiso)`, `bool TieneAlguno(IReadOnlyCollection<string> permisos)` y `bool TieneAccesoAlPrograma(Guid programaId)` (`Alcance` `"Todos"` sin distinguir mayúsculas o `Programas.Contains(programaId)`).
  - `public interface IAutorizacion { Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default); }`
  - `public sealed class RequierePermisoAttribute : Attribute` que recibe `params string[] permisos` (semántica OR entre permisos aceptados).
  - `public static class PermisosDeEvaluacion` con los 7 permisos congelados D-A7-08 del Área 2 (`ConformarComite`, `ConfigurarRubrica`, `AsignarEvaluadores`, `CerrarRevision`, `EmitirRanking`, `ResolverCasosLimite`, `EvaluarPostulaciones`) más `VerDatosSocioeconomicos`.
  - En `Domain/Comun/Error.cs` (o en `Autorizacion.cs` usando `new Error(...)`): `Integracion.AutorizacionNoDisponible` mapeado a `503 Service Unavailable` en `Api/Http/ResultadoHttp.cs`.
- **Atributos `[RequierePermiso]` sobre los requests reales de `Application`:**
  - `ConformarComite`: `ObtenerComiteDelPrograma`, `BuscarCandidatosAlComite`, `AgregarMiembrosAlComite`, `DesactivarMiembroDelComite`, `DesignarJefaturaDelComite`, `ObtenerEvaluacionesQueRequierenReasignacion`.
  - `ConfigurarRubrica`: `GuardarRubricaDelCiclo`, `ObtenerRubricaDelCiclo`, `ObtenerRubricaDelCicloAnterior`.
  - `AsignarEvaluadores`: `ObtenerBandejaDeAsignacion`, `ObtenerEvaluadoresDisponibles`, `AsignarEvaluadores`.
  - `CerrarRevision`: `ObtenerAvanceDeRevision`, `CerrarPeriodoDeRevision`.
  - `EmitirRanking`: `ConsolidarEvaluaciones`, `EmitirRanking`, `ObtenerDiscrepancia`, `PedirEvaluacionAdicional`, `ConfirmarPuntajeEnDiscrepancia`, `ObtenerListaDeEspera`.
  - `EmitirRanking` | `ResolverCasosLimite` | `EvaluarPostulaciones`: `ObtenerRanking` (conserva acceso de `JefaturaDelComite`, validado en handler por `ResolutorDeDecisor`).
  - `ResolverCasosLimite` | `EvaluarPostulaciones`: `ObtenerCasoLimite`, `ResolverCasoLimite` (conserva acceso de `JefaturaDelComite`, validado en handler por `ResolutorDeDecisor`).
  - `EvaluarPostulaciones`: `ObtenerMiBandeja`, `ObtenerMiEvaluacion`, `ObtenerExpedienteDeMiEvaluacion`, `ObtenerPuntuacionesDelComite`, `DeclararSinConflicto`, `DeclararConflictoDeInteres`, `GuardarBorradorDeEvaluacion`, `EnviarEvaluacion`.
- **Pipeline MediatR (`Application/DependencyInjection.cs`):**
  - Registrar `AutorizacionBehavior<,>` inmediatamente antes de `AlcanceDelProgramaBehavior<,>`.
  - `AutorizacionBehavior<TRequest, TResponse>(IUsuarioActual usuario, IAutorizacion? autorizacion = null)`:
    - Si `autorizacion is null` o el tipo `TRequest` no tiene `[RequierePermiso]`, delega a `next()`.
    - Si `_usuario.Rol == "Sistema"`, delega a `next()`.
    - Si `!_usuario.Tiene2FA`, devuelve `Error.AccesoDenegado` (`403`).
    - Consulta `await _autorizacion.ObtenerContextoAsync(_usuario.Id.Valor, ct)`. Si es `null`, devuelve `Integracion.AutorizacionNoDisponible` (`503`).
    - Si `!contexto.Activo` o `!contexto.TieneAlguno(permisosRequeridos)`, devuelve `Error.AccesoDenegado` (`403`).
  - `AlcanceDelProgramaBehavior<TRequest, TResponse>(IUsuarioActual usuario, IAutorizacion? autorizacion = null)`:
    - **Compatibilidad de tests:** el parámetro opcional `autorizacion = null` conserva las llamadas existentes de `BehaviorsTests` y `CadenaDeBehaviorsTests`.
    - Si `request is IRequiereProgramaACargo sobrePrograma`:
      - Si `_usuario.Rol == "Sistema"`, delega a `next()`.
      - Si `autorizacion is not null`: consulta el contexto (reutilizado dentro de la misma solicitud por `AutorizacionHttp` scoped); si es `null`, devuelve `503`; si `!contexto.Activo || !contexto.TieneAccesoAlPrograma(sobrePrograma.ProgramaId)`, devuelve `Error.AccesoDenegado` (`403`). Esto garantiza que cambios de alcance o tipo en Área 7 surtan efecto inmediato (I-T4).
      - Si `autorizacion is null`: conserva `_usuario.ProgramasACargo.Contains(new ProgramaId(sobrePrograma.ProgramaId))`.
- **Políticas JWT y middleware:**
  - En `ClaimsDeAscenso.cs`, añadir `RolPersonalInterno = "PersonalInterno"`, `RolServicioInterno = "ServicioInterno"`, `RolAdministradorFinanciero = "AdministradorFinanciero"` y `PoliticaAuditoriaInterna = "AuditoriaInterna"`.
  - En `ConfiguracionDeSeguridad.cs`:
    - `PoliticaCoordinadorDelPrograma`: roles `Coordinador` o `PersonalInterno` + 2FA (`AdministradorFinanciero` queda rechazado con `403`, reforzando CA-77.8).
    - `PoliticaEvaluadorDelComite`: roles `MiembroDelComite` o `PersonalInterno` + 2FA.
    - `PoliticaCoordinadorOJefaturaDelComite`: roles `Coordinador`, `MiembroDelComite` o `PersonalInterno` + 2FA.
    - `PoliticaIntegracionDeEventos`: roles `Integracion`, `ServicioInterno` o `Coordinador` + 2FA.
    - `PoliticaAuditoriaInterna`: rol `Integracion`, audiencia `evaluacion-api`, y si `EVALUACION_AUDITORIA_CLIENT_ID` no está vacía exige claim `azp == EVALUACION_AUDITORIA_CLIENT_ID`.
  - En `ContextoDeUsuarioMiddleware.cs`, reconocer `PersonalInterno` al establecer el rol de ejecución (manteniendo prioridad `Coordinador`, `MiembroDelComite`, `PersonalInterno`, primer rol del token).
- **Adaptadores (`Infrastructure/Identidad/Autorizacion.cs`):**
  - `AutorizacionHttp`: registrado **scoped** (memoiza el resultado únicamente en memoria del request HTTP actual para no hacer doble llamada entre `AutorizacionBehavior` y `AlcanceDelProgramaBehavior`, pero **sin caché entre solicitudes**, cumpliendo I-T4). Llama `GET {AREA7_AUTORIZACION_URL}/internos/autorizacion/contexto/{usuarioId}` con timeout 5 s y handler M2M opcional con prefijo `EVALUACION_ADMINISTRACION` cuando existen credenciales. `404` devuelve contexto inactivo (salvo `Autorizacion:PermitirPersonalSinAlta=true` exclusivamente en `Development`); error de red, timeout, `5xx`, `401`, `403` o JSON inválido devuelven `null` (fail-closed `503`).
  - `AutorizacionSimulada`: solo `Development` y `ApiDePrueba`. Permite overrides por `usuarioId` (`Configurar`, `Revocar`, `Desactivar`, `Restablecer`) y, para usuarios sin override, deriva el contexto base D-A7-08 desde `IUsuarioActual.Rol` y `IUsuarioActual.ProgramasACargo`:
    - `Coordinador`: `ConformarComite`, `ConfigurarRubrica`, `AsignarEvaluadores`, `CerrarRevision`, `EmitirRanking`, `ResolverCasosLimite`, `VerDatosSocioeconomicos`.
    - `MiembroDelComite`: `EvaluarPostulaciones`, `VerDatosSocioeconomicos`, alcance `Todos` (el dueño de la evaluación lo filtra cada handler con RD-56).
    - `AdministradorFinanciero`: sin permisos de Área 2 (bloqueado con `403` también en el pipeline).
    - `PersonalInterno` (sin override): sin permisos (deny-by-default).
  - `AutorizacionNoDisponible`: devuelve `null` (`503` en tiempo de solicitud). Se registra cuando ni `Autorizacion:UsarSimulado` ni `AREA7_AUTORIZACION_URL` están definidos, para no lanzar en `PublicadorDeIntegracionTests.Servicios()`.
  - `Program.cs`: guardia `if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Autorizacion:UsarSimulado")) throw new InvalidOperationException(...)`.
  - `appsettings.Development.json`: añadir `"Autorizacion": { "UsarSimulado": true }`.
- **CA-77.7 (evaluador solo ve y registra sus propias evaluaciones):** se conserva y refuerza el filtrado por `evaluadorId == _usuario.Id` en los handlers de `MisEvaluaciones` (evaluación ajena o no asignada → `404`/`403` sin revelar datos ni mutar estado). Añadir pruebas de integración explícitas con dos evaluadores.
- **CA-77.8 (finanzas no accede ni modifica rúbricas):** pruebas de integración explícitas con `AdministradorFinanciero` (+2FA) en `GET` y `PUT` de rúbrica → `403`, y con `PersonalInterno` (+2FA) sin `ConfigurarRubrica` (con `ProgramarDesembolsos`) → `403`.

## Decisión 3 — Emisión de `RegistroDeBitacora` hacia Reportería (Tarea 4.3, sin duplicar outbox)

- **Invariante de persistencia:** `UnidadDeTrabajo.cs` sigue escribiendo exactamente **1 fila** en `evaluacion.bitacora` + **1 fila** en `evaluacion.outbox` por evento de dominio (conserva intactos `BitacoraYOutboxTests` y `PublicadorDeIntegracionTests`).
- **Envío en `PublicadorDeIntegracionHttp`:**
  - Constructor compatible: `PublicadorDeIntegracionHttp(HttpClient http, IEnumerable<Uri> destinos, IServiceScopeFactory? scopeFactory = null, Uri? destinoBitacora = null)`.
  - `DestinoBitacoraDesde(IConfiguration)` lee `EVALUACION_BITACORA_DESTINO_URL` (opcional).
  - Un destino se reconoce como Reportería si `destino.Host.Contains("reporteria", StringComparison.OrdinalIgnoreCase)` o coincide exactamente con `destinoBitacora`.
  - Tras enviar el sobre de dominio a cada destino configurado, si el destino es Reportería (o al final hacia `destinoBitacora` si no está ya incluido en `_destinos`), construye y envía un segundo `POST` con sobre común:
    - `eventoId`: determinista `SHA256("bitacora:{mensaje.Id:D}")` truncado a 16 bytes (`new Guid(hash.AsSpan(0, 16))`), evitando duplicados en reintentos.
    - `tipo`: `"RegistroDeBitacora"`.
    - `origen`: `"Ascenso.Evaluacion"`.
    - `ocurridoEn`: `mensaje.OcurridoEn`.
    - `correlacion`: `mensaje.Correlacion`.
    - `contenido`: consulta `db.Bitacora.AsNoTracking().FirstOrDefaultAsync(b => b.EventoId == mensaje.Id, ct)` cuando `scopeFactory` está presente (con respaldo desde el propio `MensajeDeOutbox` si no hay fila local). Incluye `registroId`, `eventoId`, `accion`, `evento`, `agregado`, `programaId`, `actor` (`{ tipo, usuarioId, rol }`), `actorId`, `actorRol`, `ocurridoEn`, `justificacion` (extraída si existe en el payload) y `datos` saneados recursivamente.
  - **Saneamiento RD-25:** eliminar recursivamente (sin distinguir mayúsculas/guiones) propiedades sensibles: `ingreso`, `ingresoFamiliar`, `composicionFamiliar`, `contrasena`, `password`, `otp`, `codigoOtp`, `token`, `secreto`, `numeroCuenta`, `cuentaBancaria`, `identificacion`.

## Decisión 4 — Endpoint `GET /internos/auditoria/documentos/{documentoId}` (Tarea 5.3, §7.1 y §7.2)

- **Controlador:** `Api/Controllers/AuditoriaDocumentosController.cs`, ruta `[Route("internos/auditoria/documentos")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
- **Validación:** `documentoId == Guid.Empty` → `400 Bad Request` (`ProblemDetails`).
- **Consulta y puerto:** `ILecturaDeAuditoria` en `Application/Abstracciones/` con `ObtenerActaDelComite(Guid cicloId, CancellationToken ct)` y `ObtenerCasoLimiteResuelto(Guid casoLimiteId, CancellationToken ct)`, implementado en `Infrastructure/Persistencia/LecturaDeAuditoria.cs` con `AsNoTracking()`.
- **Orden de resolución:**
  1. `Ranking` con `CicloId == documentoId` y `Estado == EstadoRanking.Emitido` → genera PDF determinista (`%PDF-1.4`) con ciclo, programa, fechas de consolidación y emisión, condiciones de otorgamiento, línea de corte, posiciones (`Posicion`, `PostulacionId`, `PuntajeConsolidado`, `Ubicacion`) y resumen de discrepancias/casos límite resueltos — **sin `identificacion` ni datos socioeconómicos (RD-25)**. Responde `200 OK`, `application/pdf`, `filename="acta-comite-{documentoId:D}.pdf"`.
  2. `CasoLimite` con `Id == documentoId` y `Resuelto == true` → genera PDF determinista (`%PDF-1.4`) con `CasoLimiteId`, `CicloId`, `ProgramaId`, `Tipo`, `CuposEnDisputa`, `PresupuestoRestante`, `DecisorId`, `Rol`, `ResueltoEn`, `Seleccionadas`, `JustificacionGeneral` y justificaciones por postulación — **sin `identificacion` ni datos socioeconómicos (RD-25)**. Responde `200 OK`, `application/pdf`, `filename="caso-limite-{documentoId:D}.pdf"`.
  3. Inexistente, ranking `Preliminar` o caso límite pendiente → `404 Not Found` (`ProblemDetails`).
- **Generador PDF:** `GeneradorPdfAuditoria` en puro C# (`%PDF-1.4`, Helvetica estándar, escape de paréntesis/barras y tabla xref correcta, sin añadir paquetes NuGet externos ni dependencias en `Domain`).

## Decisión 5 — Docker Compose y `.env.example`

- **`docker-compose.yml`:**
  - Servicio `evaluacion`: añadir `AREA7_AUTORIZACION_URL: http://administracion:8080`, `EVENTOS_DESTINOS: "http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;${EVENTOS_DESTINOS:-};${EVALUACION_EVENTOS_DESTINO_URL:-}"` y `administracion: { condition: service_started }` en `depends_on`.
  - Servicio `administracion`: actualizar `EVENTOS_DESTINOS` a `"http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;http://evaluacion:8080/internos/eventos;${EVENTOS_DESTINOS:-}"`.
- **`.env.example`:** añadir vacías en el bloque `# Microservicio Evaluación (Área 2)`:
  - `EVALUACION_ADMINISTRACION_CLIENT_ID=`
  - `EVALUACION_ADMINISTRACION_CLIENT_SECRET=`
  - `EVALUACION_AUDITORIA_CLIENT_ID=`
  - `EVALUACION_BITACORA_DESTINO_URL=`

## Riesgos y compatibilidad con pruebas existentes

- `BehaviorsTests` y `CadenaDeBehaviorsTests` construyen `AlcanceDelProgramaBehavior` con 1 argumento: mantener `IAutorizacion? autorizacion = null` evita romperlas.
- `PublicadorDeIntegracionTests.Servicios()` arma `AgregarInfraestructura` sin `AREA7_AUTORIZACION_URL`: registrar `AutorizacionNoDisponible` (no lanzar en startup) mantiene esas pruebas en verde.
- `PublicadorDeIntegracionTests` afirma cantidad exacta de requests hacia `http://a:8080/...`, `http://b:8080/...` y `http://area6:8080/...`: emitir `RegistroDeBitacora` **únicamente** cuando el host contiene `reporteria` o coincide con `EVALUACION_BITACORA_DESTINO_URL` conserva intactas esas aserciones.
- `BitacoraYOutboxTests` verifica 1 fila de bitácora y 1 de outbox por evento: no modificar `UnidadDeTrabajo.cs`.
- `ApiDePrueba.cs` de integración debe activar `Autorizacion:UsarSimulado = true` para no depender de un servidor real de Área 7.
