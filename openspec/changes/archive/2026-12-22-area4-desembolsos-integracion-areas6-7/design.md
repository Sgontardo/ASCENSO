# Diseño técnico — `area4-desembolsos-integracion-areas6-7`

Referencias obligatorias:

- Acuerdo congelado: `docs/acuerdos/contratos-interareas-areas6-7.md` (§5.3, §5.4, §7.1, §7.2, §9).
- Contratos del Área 4: `src/Desembolsos/CONTRATOS-PENDIENTES.md`.

## Decisión 1 — `GET /internos/auditoria/documentos/{documentoId:guid}` (Tarea 5.3, §7.1 y §7.2)

- **Política de autorización (`Api/Seguridad/ClaimsDeAscenso.cs` y `ConfiguracionDeSeguridad.cs`):**
  - Añadir `public const string PoliticaAuditoriaInterna = "AuditoriaInterna";`.
  - Requisitos: `RequireAuthenticatedUser()`, `RequireRole(ClaimsDeAscenso.RolIntegracion)` y, cuando `configuracion["DESEMBOLSOS_AUDITORIA_CLIENT_ID"]` no sea nula ni vacía, `ctx.User.HasClaim("azp", cliente)` (comparación exacta). La audiencia `desembolsos-api` ya se valida en `AddJwtBearer`.
- **Controlador (`Api/Controllers/AuditoriaDocumentosController.cs`):**
  - `[ApiController]`, `[Route("internos/auditoria/documentos")]`, `[Authorize(Policy = ClaimsDeAscenso.PoliticaAuditoriaInterna)]`, `[ApiExplorerSettings(IgnoreApi = true)]`.
  - `GET {documentoId:guid}`:
    - Si `documentoId == Guid.Empty` → `400 Bad Request` (`ProblemDetails`, `Title = "Validacion.DocumentoId"`).
    - Invoca `ObtenerComprobanteDeAuditoria(documentoId)` vía MediatR (`ISender`).
    - Si falla → `ResultadoHttp.Problema(error)` (`404 Not Found` si no existe o no está confirmado).
    - Si tiene éxito → `File(dto.Contenido, dto.ContentType, dto.NombreArchivo)` (`application/pdf`, `Content-Disposition: attachment; filename="comprobante-desembolso-{documentoId:D}.pdf"`).
- **Aplicación (`Application/Auditoria/ObtenerComprobanteDeAuditoria.cs` o `Application/Abstracciones/`):**
  - `public sealed record ArchivoDeAuditoriaDto(byte[] Contenido, string NombreArchivo, string ContentType);`
  - `public interface IComprobanteDeAuditoriaQueries { Task<ArchivoDeAuditoriaDto?> ObtenerAsync(Guid desembolsoId, CancellationToken ct = default); }`
  - `public sealed record ObtenerComprobanteDeAuditoria(Guid DocumentoId) : IRequest<Result<ArchivoDeAuditoriaDto>>;`
  - Handler: devuelve `Result.Fallo` con código terminado en `NoEncontrado` (p. ej. `"Auditoria.DocumentoNoEncontrado"`) cuando la consulta devuelve `null`, para mapear automáticamente a `404`.
  - Respetar las reglas de `ReglasDeDependenciaTests`: `Domain` sin dependencias externas; `Application` sin dependencias de `Infrastructure` ni `Api`.
- **Infraestructura (`Infrastructure/Auditoria/ComprobanteDeAuditoriaQueries.cs` y `GeneradorComprobanteAuditoriaPdf.cs`):**
  - Consultar `DesembolsosDbContext` con `AsNoTracking()` uniendo `Desembolsos` (`DesembolsoId == documentoId`), `Calendarios` (`CalendarioId`) y opcionalmente `BecasParaPagos` (`BecaId` → `ProgramaId`).
  - Solo se considera que existe comprobante auditable cuando el desembolso fue efectivamente confirmado: `ConfirmadoEn != null && PagoFecha != null && PagoMonto != null && !string.IsNullOrWhiteSpace(PagoReferencia)` (cubre tanto `Estado == "Pagado"` como un pago confirmado que luego pasó a `Devuelto` o `Cancelado` con devolución registrada).
  - Si no existe o sigue `Programado`/`Detenido`/`Fallido`/`Cancelado` sin confirmación → devolver `null` (`404`).
  - **Prohibición estricta RD-25 / CA-72.4:** NUNCA consultar ni incluir `DatosDePago.NumeroCifrado`, `TitularIdentificacion`, códigos o huellas OTP ni datos socioeconómicos. Usar únicamente `PagoCuentaDestinoEnmascarada` (últimos 4 dígitos, o `"No registrada"` si es nula).
  - **Generador PDF (`QuestPDF`, `LicenseType.Community`, ya instalado en `Ascenso.Desembolsos.Infrastructure`):** incluir `DesembolsoId`, `BecaId`, `ProgramaId` (si consta), `Periodo`, `Estado`, `FechaDePago`, `ConfirmadoEn` (UTC), `PagoMonto` + `PagoMoneda`, `PagoMetodo`, `PagoReferencia`, `PagoDestinatarioTipo`, `PagoDestinatarioId`, `PagoCuentaDestinoEnmascarada` y, cuando `DevolucionMonto != null`, detalle de la devolución (`DevolucionFecha`, `DevolucionMonto`, `DevolucionMotivo`, `DevolucionReferencia`) y neto pagado.

## Decisión 2 — Autenticación M2M (`ManejadorTokenDeServicio`) hacia Administración y bus de eventos (§5.4)

`ManejadorTokenDeServicio` (`Infrastructure/Seguridad/AutenticacionDeServicio.cs`) ya existe y cumple el contrato:

- Solicita y cachea `client_credentials` por `client_id` con margen de renovación antes de expirar e invalida caché ante `401`.
- Cuando `clientId`/`clientSecret` no están configurados, deja pasar la solicitud sin cabecera `Authorization`, conservando compatibilidad total con los tests y entornos previos al Change `15`.

Puntos exactos de cableado:

1. **`OtpExtensions.AgregarServicioOtp` (`Infrastructure/Seguridad/OtpExtensions.cs`):**
   - Invocar `services.AgregarProveedorDeTokenDeServicio(configuracion);` **antes** de `AddHttpClient<IServicioOtp, ServicioOtpIdentidad>(...)` (indispensable para que `OtpRegistroTests.Construir()` pueda resolver `ProveedorDeTokenDeServicio`).
   - Encadenar `.AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion, "DESEMBOLSOS_IDENTIDAD_CLIENT_ID", "DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"))`.
   - **Sin reintentos** en `emitir` ni `validar`. Ante fallo de Keycloak o `401`/`403` de Administración, `ServicioOtpIdentidad` ya devuelve `OtpErrors.ServicioNoDisponible()` (nunca `Otp.Incorrecto`).
2. **`DependencyInjection.cs` (`AlcanceDeProgramasHttp`):**
   - Ya llama `services.AgregarProveedorDeTokenDeServicio(configuracion);` en línea 86 (puede moverse antes o mantenerse idempotente con `TryAddSingleton`).
   - Encadenar `.AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion, "DESEMBOLSOS_IDENTIDAD_CLIENT_ID", "DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"))` al registro de `AlcanceDeProgramasHttp`.
3. **`RevisionesExtensions.AgregarTrabajosDeRevision` (`Infrastructure/Revisiones/ConfiguracionDeRevisiones.cs`):**
   - Invocar `services.AgregarProveedorDeTokenDeServicio(config);` **antes** de registrar `AlcanceDeAlertasHttp` (evita fallos si se construye de forma aislada en pruebas).
   - Encadenar `.AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(sp.GetRequiredService<ProveedorDeTokenDeServicio>(), config, "DESEMBOLSOS_IDENTIDAD_CLIENT_ID", "DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"))`.
4. **`MensajeriaExtensions.AgregarMensajeria` (`Infrastructure/Mensajeria/MensajeriaExtensions.cs`):**
   - Invocar `services.AgregarProveedorDeTokenDeServicio(configuracion);` antes del `AddHttpClient(nameof(PublicadorDeIntegracionHttp), ...)`.
   - Encadenar `.AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(sp.GetRequiredService<ProveedorDeTokenDeServicio>(), configuracion, "DESEMBOLSOS_EVENTOS_CLIENT_ID", "DESEMBOLSOS_EVENTOS_CLIENT_SECRET"))`.
   - Con las variables vacías no envía cabecera y no altera `DespachadorDeOutboxTests` ni `SerializadorYPublicadorTests`; al configurarlas en el Change `15`, enviará JWT automáticamente hacia Comunicaciones y Reportería.

## Decisión 3 — Docker Compose y `.env.example`

- **`docker-compose.yml` (solo bloque `desembolsos`):**
  - Cambiar `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL: ${DESEMBOLSOS_PROGRAMAS_EVENTOS_URL:-}` por `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL: ${DESEMBOLSOS_PROGRAMAS_EVENTOS_URL:-http://programas:8080/internos/eventos}`.
  - Añadir `DESEMBOLSOS_IDENTIDAD_CLIENT_ID: ${DESEMBOLSOS_IDENTIDAD_CLIENT_ID:-desembolsos-identidad}`.
- **`.env.example`:**
  - **NO duplicar** `DESEMBOLSOS_IDENTIDAD_CLIENT_ID=` ni `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET=` (ya existen en líneas 366–367).
  - Añadir únicamente vacías (sin valores ni secretos) en el bloque `# Microservicio Desembolsos (Área 4)`:
    - `DESEMBOLSOS_AUDITORIA_CLIENT_ID=`
    - `DESEMBOLSOS_EVENTOS_CLIENT_ID=`
    - `DESEMBOLSOS_EVENTOS_CLIENT_SECRET=`

## Decisión 4 — Estándar de pruebas

- Framework: `xUnit + NSubstitute + FluentAssertions` (+ Testcontainers). Prohibido `Moq`.
- **Nomenclatura obligatoria:** todo método `[Fact]` o `[Theory]` nuevo MUST seguir el patrón de 3 segmentos `Metodo_Escenario_ResultadoEsperado`.
