## Diseño técnico (`area6-7-cierre-integraciones-reales-y-otp`)

Diseño hexagonal (DDD + CQRS + AOP), sin nuevas migraciones EF Core y sin dependencias del dominio hacia infraestructura. Los tres microservicios reutilizan el mismo patrón M2M (`client_credentials` con caché en memoria por `client_id`, invalidación ante `401`, `AllowAutoRedirect = false` y fallo cerrado fuera de `Development`).

---

### 1. Administración (`src/Administracion`) — Tarea 6.3 y cierre M2M de OTP

#### 1.1 Infraestructura de autenticación de servicio (M2M)
- Crear `Ascenso.Administracion.Infrastructure/Seguridad/AutenticacionDeServicio.cs` replicando el patrón de `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Seguridad/AutenticacionDeServicio.cs`:
  - `AutenticacionDeServicioExtensions.AgregarProveedorDeTokenDeServicio(services, configuracion)`.
  - `ProveedorDeTokenDeServicio`: caché concurrente por `client_id` con `SemaphoreSlim`, renovación con margen de 60 s (o mitad si `expires_in` está entre 6 y 60 s), `Invalidar(clientId, token)` ante `401`, y cliente HTTP nombrado `KeycloakTokenDeServicio` con `Timeout = 10 s` y `AllowAutoRedirect = false`.
  - `ManejadorTokenDeServicio` (`DelegatingHandler`): adjunta `Authorization: Bearer` si la solicitud no lo trae; si faltan credenciales, en `Development` deja pasar sin cabecera y fuera de `Development` lanza `HttpRequestException`.

#### 1.2 `ConsultaDeUsoDePeriodoHttp` (`IConsultaDeUsoDePeriodo`, CA-78.6)
- Ubicación: `Ascenso.Administracion.Infrastructure/Calendario/AdaptadoresDelCalendario.cs` y registro en `DependencyInjection.cs` (`AgregarCalendario`).
- Activación:
  - Si `UsoDePeriodo:UsarSimulado` es `true` → `ConsultaDeUsoDePeriodoSimulada` (ya bloqueada fuera de `Development` en `Program.cs`).
  - Si las tres URLs `AREA1_POSTULACIONES_URL`, `AREA3_PROGRAMAS_URL` y `AREA5_GESTION_BECAS_URL` están definidas y son URIs absolutas `http`/`https` válidas → `ConsultaDeUsoDePeriodoHttp` con `ManejadorTokenDeServicio` (`ADMINISTRACION_CALENDARIO_CLIENT_ID` / `ADMINISTRACION_CALENDARIO_CLIENT_SECRET`, cliente `administracion-calendario` con roles `Integracion` + `ServicioInterno` y audiencias `postulaciones-api`, `programas-api`, `gestion-becas-api`), `Timeout = 5 s` y `AllowAutoRedirect = false`.
  - Si falta cualquiera de las 3 URLs o alguna es inválida → mantener `ConsultaDeUsoDePeriodoNoDisponible` (retorna `null` → `503 Integracion.UsoDePeriodoNoVerificable`).
- Comportamiento de `EstaLigadoAsync(CodigoDePeriodo codigo, CancellationToken ct)`:
  - Consulta `GET {baseUrl}/internos/periodos/{Uri.EscapeDataString(codigo.Valor)}/en-uso` en las 3 áreas.
  - Si cualquiera responde `200` con `{ enUso: true }` → retorna `true` (el handler responde `422 Calendario.PeriodoEnUso`).
  - Si cualquiera responde distinto de `200` (`401`, `403`, `404`, `5xx`), timeout, error de red o JSON inválido / sin campo booleano `enUso` → registra error y retorna `null` (`503 Integracion.UsoDePeriodoNoVerificable`).
  - Solo si las **3** áreas responden `200` con `{ enUso: false }` → retorna `false` (permite eliminar).

#### 1.3 Endurecimiento de `CodigosDeVerificacionController` (`/api/identidad/otp/*`)
- Endpoints afectados:
  - `POST /api/identidad/otp/emitir`
  - `POST /api/identidad/otp/validar`
- Autorización: reemplazar `[AllowAnonymous]` por `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` (JWT válido, audiencia `administracion-api`, rol `Integracion` o `ServicioInterno`). `SesionConDosPasosMiddleware` ya excluye tokens de servicio sin `amr=otp` porque solo inspecciona `RolesConSegundoFactor`.
- Restricción opcional por `azp`: leer `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS` (lista separada por `,` o `;`). Cuando no está vacía, exigir que el claim `azp` coincida (case-insensitive) con uno de los valores configurados; si no coincide, devolver `403 Forbidden` con `ProblemDetails` uniforme (`title = "Acceso.ClienteNoAutorizado"`, sin revelar existencia de cuentas ni códigos). Si está vacía, cualquier cuenta de servicio que cumpla `PoliticaServicioInterno` es aceptada.
- Contratos HTTP y seguridad de datos: se conservan `200`/`400`/`422`/`429`/`503` y la prohibición de registrar códigos OTP o huellas completas en bitácora o logs. Los demás endpoints `[AllowAnonymous]` de Administración (`/internos/autorizacion/*`, `/internos/usuarios/*`, `GET /api/conflictos-de-interes`, `POST /internos/eventos`) no se modifican en `15a`.

---

### 2. Reportería (`src/Reporteria`) — Tarea 5.3, M2M en `AutorizacionHttp` y contrato D8 (HU-61)

#### 2.1 Infraestructura M2M y `AutorizacionHttp`
- Crear `Ascenso.Reporteria.Infrastructure/Seguridad/AutenticacionDeServicio.cs` con el mismo patrón `ProveedorDeTokenDeServicio` + `ManejadorTokenDeServicio` y registrar `AgregarProveedorDeTokenDeServicio` en `DependencyInjection.cs`.
- En `AgregarAutorizacion`, encadenar `ManejadorTokenDeServicio` con `REPORTERIA_ADMINISTRACION_CLIENT_ID` y `REPORTERIA_ADMINISTRACION_CLIENT_SECRET` sobre el `HttpClient` de `AutorizacionHttp`.

#### 2.2 `RecuperadorDeDocumentosHttp` (`IRecuperadorDeDocumentos`, Tarea 5.3)
- Ubicación: `Ascenso.Reporteria.Infrastructure/AuditoriaExterna/AdaptadoresDeExportacion.cs` y registro en `DependencyInjection.cs` (`AgregarExportacionParaAuditoria`).
- Activación:
  - Si `DocumentosDeAuditoria:UsarSimulado` es `true` → `RecuperadorDeDocumentosSimulado` (bloqueada fuera de `Development`).
  - Si existe al menos una URL válida entre `AREA2_EVALUACION_URL`, `AREA3_PROGRAMAS_URL` y `AREA4_DESEMBOLSOS_URL` → `RecuperadorDeDocumentosHttp` con `ManejadorTokenDeServicio` (`REPORTERIA_AUDITORIA_CLIENT_ID` / `REPORTERIA_AUDITORIA_CLIENT_SECRET`), `Timeout = 10 s` y `AllowAutoRedirect = false`.
  - Si ninguna está configurada → `RecuperadorDeDocumentosNoDisponible`.
- Enrutamiento por `documento.Tipo` (`TiposDeDocumento`):
  - `ComprobanteDeDesembolso` → `AREA4_DESEMBOLSOS_URL`
  - `CartaDeOtorgamiento`, `ConvenioConUniversidad` → `AREA3_PROGRAMAS_URL`
  - `ActaDelComite`, `CasoLimiteDelComite` → `AREA2_EVALUACION_URL`
- Llamada HTTP: `GET {baseUrl}/internos/auditoria/documentos/{documento.ReferenciaId:D}`.
  - Un único reintento acotado solo ante `5xx` o `HttpRequestException` transitoria (nunca en `401`, `403` ni `404`).
  - Nombre de archivo: extraer de `Content-Disposition` (`FileNameStar` o `FileName`), saneado con `Path.GetFileName`; respaldo `$"{documento.Tipo}{ExtensionDe(contentType)}"` (por defecto `.pdf`).
- Política *fail-soft* (HU-72 FA-2): ante URL no configurada para el tipo, `404`, `401`, `403`, `5xx`, timeout, error de red o cuerpo vacío, retornar `Result.Fallo<ArchivoDeDocumento>(...)` con código y motivo distinguibles (`Integracion.DocumentoNoEncontrado`, `Integracion.DocumentoNoAutorizado`, `Integracion.DocumentoNoDisponible`, etc.) para que `ArmarPaqueteDeAuditoria` lo anote en `faltantes.csv` sin abortar el ZIP.

#### 2.3 Contrato D8 — `GET /internos/becas/{becaId}/linea-de-tiempo` (HU-61)
- Capa Application (`Ascenso.Reporteria.Application/Bitacora/`):
  - Puerto `ILecturaDeLineaDeTiempoDeBeca` con `Task<IReadOnlyList<RegistroDeBitacora>> DeBecaAsync(Guid becaId, CancellationToken ct)`.
  - Query CQRS `ConsultarLineaDeTiempoDeBeca(Guid BecaId)` que valida `becaId != Guid.Empty` (`Validacion.BecaIdInvalido` → `400`), consulta el puerto y proyecta únicamente campos no sensibles.
- Capa Infrastructure (`Ascenso.Reporteria.Infrastructure/Bitacora/ConsultaDeBitacora.cs` + registro en `DependencyInjection.cs`):
  - Implementación sobre `ReporteriaDbContext.RegistrosDeBitacora.AsNoTracking()` (sin migraciones).
  - Filtro SQL: `r.EntidadId == becaIdStr || EF.Functions.ILike(r.Datos, $"%{becaIdStr}%")`.
  - Validación exacta en memoria: incluir el registro si `string.Equals(r.EntidadId, becaIdStr, StringComparison.OrdinalIgnoreCase)` o si `r.Datos` es un objeto JSON cuya propiedad `becaId` (case-insensitive, string UUID u objeto `{ valor }` / `{ value }`) coincide exactamente con `becaId`. Ordenar por `OcurridoEn`, luego `Secuencia`.
  - Extraer `periodo` opcional desde la propiedad JSON `periodo` (case-insensitive, string no vacío) de `r.Datos`; de lo contrario `null`.
- Capa Api (`Ascenso.Reporteria.Api/Controllers/LineaDeTiempoInternaController.cs`):
  - Ruta: `[Route("internos/becas")]`, `[HttpGet("{becaId:guid}/linea-de-tiempo")]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
  - Autorización: `[Authorize(Policy = ClaimsDeAscenso.PoliticaServicioInterno)]` (JWT válido, audiencia `reporteria-api`, rol `Integracion` o `ServicioInterno`). Si `REPORTERIA_D8_CLIENT_ID` está configurada no vacía, validar coincidencia case-insensitive con el claim `azp` o responder `403 Forbidden`.
  - DTO exacto compatible con `src/GestionDeBecas/Ascenso.GestionDeBecas.Infrastructure/Mensajeria/LineaDeTiempoHttp.cs`:
    ```json
    {
      "becaId": "uuid",
      "completa": true,
      "registros": [
        {
          "registroId": "uuid",
          "eventoId": "uuid",
          "becaId": "uuid",
          "accion": "BecaActivada",
          "tipo": "BecaActivada",
          "ocurridoEn": "2027-01-10T12:00:00Z",
          "periodo": "2027-1",
          "actorUsuarioId": "uuid-o-null",
          "actorRol": "Coordinador"
        }
      ]
    }
    ```
  - **Privacidad (RD-25):** no devolver `datos`, `justificacion`, `actorNombre`, cuentas bancarias ni texto libre.
  - `POST /internos/eventos` de Reportería no se modifica en `15a`.

---

### 3. Comunicaciones (`src/Comunicaciones`) — Tarea 2.2 y 11 eventos del Área 5

#### 3.1 `DirectorioDeDestinatariosHttp` completo (Tarea 2.2)
- `PuertosDeNotificaciones.cs`: añadir `ClaseDeDestinatario.TitularDeBeca` y fábrica `DestinatarioSolicitado.TitularDeBeca(Guid becaId)`.
- `DirectorioDeDestinatariosSimulado`: resolver `TitularDeBeca` como `Contacto(destinatario.Id!.Value, TipoDeDestinatario.Becario)`.
- `DirectorioDeDestinatariosHttp`:
  - Mantener la firma actual usable agregando parámetros opcionales (`HttpClient? httpPostulaciones = null, HttpClient? httpProgramas = null, IServiceScopeFactory? alcances = null`) para preservar compatibilidad con pruebas existentes.
  - Clave de caché: `(ClaseDeDestinatario, Guid)` con el mismo TTL (`DirectorioDeDestinatarios:CacheSegundos`, 60 s por defecto con `IReloj`, sin cachear `404` ni errores).
  - Registro en `DependencyInjection.cs`:
    - `AdministracionContactos` (`COMUNICACIONES_ADMINISTRACION_URL ?? AREA7_AUTORIZACION_URL`, `COMUNICACIONES_ADMINISTRACION_CLIENT_ID/SECRET`).
    - `PostulacionesContactos` (`COMUNICACIONES_POSTULACIONES_URL ?? AREA1_POSTULACIONES_URL`, `COMUNICACIONES_POSTULACIONES_CLIENT_ID/SECRET`).
    - `ProgramasContactos` (`COMUNICACIONES_PROGRAMAS_URL ?? AREA3_PROGRAMAS_URL`, `COMUNICACIONES_PROGRAMAS_CLIENT_ID/SECRET`).
    - Registrar `DirectorioDeDestinatariosHttp` siempre que exista al menos una de las 3 URLs (cuando `DirectorioDeDestinatarios:UsarSimulado` sea `false`).
  - Resolución por clase:
    - `Usuario(id)` → Área 7 `GET internos/usuarios/{id}/contacto` (comportamiento actual).
    - `Postulante(personaId)` → Área 1 `GET internos/personas/{personaId}/contacto` (`{ personaId, cuentaId, nombre, correo, telefono }`) → `DestinatarioResuelto(new UsuarioId(cuentaId ?? personaId), TipoDeDestinatario.Postulante, nombre, correo, telefono)`. `404` → lista vacía sin cachear; error/URL ausente → `NoDisponible` sin cachear.
    - `Becario(becarioId)` → consultar en un scope `ExpedienteConocido` (`BecarioId == becarioId && PostulanteId != Guid.Empty` → `personaId`); llamar Área 1 `GET internos/personas/{personaId ?? becarioId}/contacto` con `TipoDeDestinatario.Becario`. Si Área 1 devuelve `404` y existe `CuentaDeBecario` para `becarioId`, consultar respaldo Área 7 `GET internos/usuarios/{usuarioId}/contacto` con `TipoDeDestinatario.Becario`.
    - `TitularDeBeca(becaId)` → buscar en `ExpedienteConocido` (`Tipo == Beca && Id == becaId`) o `BecaVigenteParaPlazos` (`BecaId == becaId`) para obtener `PostulanteId` / `BecarioId` y delegar en la resolución de `Becario`/`Postulante`. Si no hay proyección local ni datos, devolver lista vacía o `NoDisponible` (sin llamar HTTP con un `becaId` como si fuera `personaId`).
    - `CoordinadorDelPrograma(programaId)` → Área 3 `GET internos/programas/{programaId}/responsables` (`{ programaId, coordinadores: [{ usuarioId, nombre, correo }] }`) → lista de `DestinatarioResuelto(new UsuarioId(c.UsuarioId), TipoDeDestinatario.Interno, c.Nombre, c.Correo)`. `404` → lista vacía sin cachear; error/URL ausente → `NoDisponible` sin cachear.
    - `Rol` → mantiene `DirectorioDeDestinatariosNoDisponible.NoDisponible` sin llamada HTTP (no existe endpoint de listado por rol en Área 7).

#### 3.2 11 eventos adicionales del Área 5 en `CatalogoDeNotificaciones.cs`
Alineados byte-a-byte con `TraductorDeEventosDeOutbox` y `AvanceDeConclusion.cs` de `src/GestionDeBecas` (sin exponer `promedio`, `obtenido` ni `justificacion` interna al becario, RD-25):

| Evento | HU | Destinatario(s) | Campos usados | Enlace |
|---|---|---|---|---|
| `ConsecuenciaDescartada` | HU-55 | `Becario(becarioId)` si `!Tiene("avisarBecario") \|\| Booleano("avisarBecario")` | `becaId`, `becarioId`, `periodo`, `original` | `/becas/{becaId}/seguimiento` |
| `RenovacionRechazada` | HU-57 | `Becario(becarioId)` | `becaId`, `becarioId`, `periodo`, `motivo` | `/becas/{becaId}/renovacion` |
| `RenovacionNoSolicitada` | HU-58 | `Becario(becarioId)` y `ResponsableDeBeca(e)` | `becaId`, `becarioId`, `programaId`, `periodo` | `/becas/{becaId}/renovacion` |
| `SolicitudTardiaAutorizada` | HU-58 | `Becario(becarioId)` si viene `becarioId`; si no, `TitularDeBeca(becaId)` | `becaId`, `plazo` (`fechaLimite`; no incluir `justificacion`) | `/becas/{becaId}/renovacion` |
| `AvisoDeConclusion` | HU-58 | `ConRol("AdministradorFinanciero")` si `rol == "AdministradorFinanciero"`; si no `ResponsableDeBeca(e)` | `becaId`, `programaId`, `aviso`, `rol`, `vence` opcional | `/desembolsos` o `/becas/{becaId}` |
| `BecaConcluida` | HU-58 | `Becario(becarioId)`, `ConRol("Direccion")`, `ConRol("AdministradorFinanciero")` | `becaId`, `becarioId`, `periodo`, `causa` | `/becas/{becaId}` y `/desembolsos` |
| `PausaSolicitada` | HU-59 | `Becario(becarioId)` y `ResponsableDeBeca(e)` | `becaId`, `becarioId`, `inicio`, `fin`, `urgente` | `/becas/{becaId}/pausas` |
| `SolicitudDePausaRetirada` | HU-59 | `Becario(becarioId)` y `ResponsableDeBeca(e)` | `becaId`, `becarioId` | `/becas/{becaId}/pausas` |
| `PausaAprobada` | HU-60 | `Becario(becarioId)` y `ConRol("AdministradorFinanciero")` | `becaId`, `becarioId`, `inicio`, `fin`, `accionEsperada` opcional | `/becas/{becaId}/pausas` y `/desembolsos` |
| `PausaRechazada` | HU-60 | `Becario(becarioId)` | `becaId`, `becarioId`, `motivo` | `/becas/{becaId}/pausas` |
| `PausaNoAplicada` | HU-60 | `ResponsableDeBeca(e)` | `becaId`, `programaId`, `inicio`, `fin`, `causa` | `/becas/{becaId}/pausas` |

- **Nota de idempotencia:** NO añadir `BecaConcluida` a `EsAvisoDeFinOConciliacion`, porque `ManejadoresDeNotificaciones` usaría `eventoDeFinDeBecaId` (campo inexistente en `BecaConcluida`). Debe usar `hechoId = comando.EventoId` igual que el resto de hitos del Área 5.
- `POST /internos/eventos` de Comunicaciones no se modifica en `15a`.

---

### 4. Keycloak, `aprovisionar-demo.ps1`, `docker-compose.yml` y `.env.example`

- **`deploy/keycloak/realm-ascenso.json`:** añadir los 9 clientes M2M faltantes con `publicClient: false`, `protocol: "openid-connect"`, `clientAuthenticatorType: "client-secret"`, `standardFlowEnabled: false`, `implicitFlowEnabled: false`, `directAccessGrantsEnabled: false`, `serviceAccountsEnabled: true`, `fullScopeAllowed: true`, `defaultClientScopes: ["roles", "basic"]`, `oidc-audience-mapper` por audiencia y cuenta `service-account-<clientId>` con su rol de realm exacto (**sin propiedad `secret`**):
  1. `gestion-becas-configuracion-academica` → rol `Integracion`, aud `programas-api`
  2. `gestion-becas-presupuesto` → rol `Integracion`, aud `programas-api`
  3. `gestion-becas-d8` → rol `Integracion`, aud `reporteria-api`
  4. `postulaciones-administracion` → rol `ServicioInterno`, aud `administracion-api`
  5. `evaluacion-administracion` → rol `Integracion`, aud `administracion-api`
  6. `programas-administracion` → rol `Integracion`, aud `administracion-api`
  7. `programas-comunicaciones` → rol `Integracion`, aud `comunicaciones-api`
  8. `gestion-becas-administracion` → rol `Integracion`, aud `administracion-api`
  9. `desembolsos-eventos` → rol `Integracion`, aud `comunicaciones-api`, `reporteria-api`
- **`deploy/keycloak/aprovisionar-demo.ps1`:** agregar los 9 clientes nuevos en `$script:VariablesDeSecreto` y `$clientesDeServicio` (conservando idempotencia y sin imprimir secretos).
- **`docker-compose.yml`:**
  - `administracion`: `AREA1_POSTULACIONES_URL: http://postulacion:8080`, `AREA3_PROGRAMAS_URL: http://programas:8080`, `AREA5_GESTION_BECAS_URL: http://gestion-de-becas:8080`, `ADMINISTRACION_CALENDARIO_CLIENT_ID: ${ADMINISTRACION_CALENDARIO_CLIENT_ID:-administracion-calendario}`.
  - `reporteria`: `AREA2_EVALUACION_URL: http://evaluacion:8080`, `AREA4_DESEMBOLSOS_URL: http://desembolsos:8080`, `REPORTERIA_ADMINISTRACION_CLIENT_ID: ${REPORTERIA_ADMINISTRACION_CLIENT_ID:-reporteria-administracion}`, `REPORTERIA_AUDITORIA_CLIENT_ID: ${REPORTERIA_AUDITORIA_CLIENT_ID:-reporteria-auditoria}`, `REPORTERIA_D8_CLIENT_ID: ${REPORTERIA_D8_CLIENT_ID:-gestion-becas-d8}` y `administracion: { condition: service_started }` en `depends_on`.
  - `comunicaciones`: `COMUNICACIONES_POSTULACIONES_URL: http://postulacion:8080`, `COMUNICACIONES_PROGRAMAS_URL: http://programas:8080`, `COMUNICACIONES_POSTULACIONES_CLIENT_ID: ${COMUNICACIONES_POSTULACIONES_CLIENT_ID:-comunicaciones-postulaciones}`, `COMUNICACIONES_PROGRAMAS_CLIENT_ID: ${COMUNICACIONES_PROGRAMAS_CLIENT_ID:-comunicaciones-programas}`.
  - `gestion-de-becas`: `GESTION_BECAS_D8_URL: http://reporteria:8080`, `GESTION_BECAS_D8_CLIENT_ID: ${GESTION_BECAS_D8_CLIENT_ID:-gestion-becas-d8}`, `GESTION_BECAS_CONFIGURACION_ACADEMICA_CLIENT_ID: ${GESTION_BECAS_CONFIGURACION_ACADEMICA_CLIENT_ID:-gestion-becas-configuracion-academica}`, `GESTION_BECAS_PRESUPUESTO_CLIENT_ID: ${GESTION_BECAS_PRESUPUESTO_CLIENT_ID:-gestion-becas-presupuesto}`, `GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID: ${GESTION_BECAS_RENOVACIONES_FUENTE_CLIENT_ID:-programas-gestion-becas}`.
- **`.env.example`:** agregar vacías únicamente `ADMINISTRACION_OTP_CLIENTES_PERMITIDOS=` y `REPORTERIA_D8_CLIENT_ID=`.
