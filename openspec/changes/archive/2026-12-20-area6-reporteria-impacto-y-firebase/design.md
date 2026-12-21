## Context

`Ascenso.Reporteria` cierra el Bloque A implementando la regla obligatoria de normalización académica con `escalaMaxima` definida en `docs/acuerdos/contratos-interareas-areas6-7.md` (§2.5 y §2.6), el diseño institucional con logotipo vectorial del PDF de impacto (HU-68), y la migración de sus **3** almacenes binarios `bytea` a Firebase Storage (`Google.Cloud.Storage.V1` `4.10.0`), replicando el patrón de `src/Desembolsos` y `src/Comunicaciones` (`compose.firebase.yml`, `IAlmacenDeArchivos` y bloqueo de modo simulado fuera de `Development`).

## Goals / Non-Goals

**Goals:**
- Normalizar todos los promedios académicos a escala común `0–20` validando `escalaMaxima`, conservando el valor original y su escala para trazabilidad y protegiendo la ordenación cronológica.
- Entregar un PDF institucional de impacto con logotipo vectorial, secciones claras, escala `0–20` y paginación automática sin dependencias externas y manteniendo flujos de texto `Latin1` sin compresión.
- Eliminar las **3** tablas `bytea` de PostgreSQL (`archivo_de_reporte_institucional` [C7], `pdf_de_reporte_de_impacto` y `paquete_de_auditoria`) usando `IAlmacenDeArchivos` con comportamiento fail-closed HTTP `503`.
- Mantener compatibilidad total con las pruebas existentes de Reportería (en particular `PanelDeIndicadoresTests` y `ReporteDeImpactoTests`).

**Non-Goals:**
- No modificar `src/Comunicaciones`, `src/Administracion` ni servicios de las Áreas 1–5.
- No introducir librerías PDF de terceros ni compresión FlateDecode que rompa la inspección textual actual de pruebas.
- No introducir secretos ni nuevas referencias a `Moq`.

## Decisions

### D1 — Proyección real del Área 5, normalización `escalaMaxima` y trazabilidad (Tarea `3.4`, contrato §2.5 y §2.6)

1. **Modelo `PromedioProyectado` (`Infrastructure/Impacto/ProyeccionesDeImpacto.cs`):**
   - Conservar `BecaId`, `Periodo`, `RegistradoEn`.
   - `public decimal Promedio { get; set; }` → promedio normalizado a escala `0–20` (`HasPrecision(8, 4)` para no introducir deriva antes de agregar; el redondeo a 2 decimales se aplica solo al presentar).
   - `public decimal PromedioOriginal { get; set; }` → valor original recibido (`HasPrecision(8, 4)`).
   - `public decimal EscalaMaxima { get; set; } = 20m;` → escala máxima original (`HasPrecision(8, 4)`).

2. **Eventos atendidos en `ProyeccionesDeImpacto`:**
   - `EventosDePromedio`: incluir `"ReporteAcademicoRecibido"`, `"ReporteAcademicoTardio"`, `"ReporteAcademicoCertificadoPorUniversidad"` (manteniendo compatibilidad con `"RendimientoAcademicoRegistrado"` y `"ReporteAcademicoValidado"`).

3. **Reglas de lectura/validación en `ProyeccionesDeImpacto.Promedio(string tipo, JsonElement c, DateTimeOffset cuando, CancellationToken ct)`:**
   - `becaId` obligatorio (UUID no vacío). Si falta → `Incompleto("promedio académico")` (`Validacion.EventoIncompleto`).
   - Si `tipo == "ReporteAcademicoCertificadoPorUniversidad"` y el campo `promedio` falta o es `null` (evento universitario con `pendientes` sin nota definitiva según §2.3.2), retornar `Result.Exito()` sin modificar `promedio_proyectado`.
   - Si hay `promedio`: leer `escalaMaxima`. Determinar si aplica la regla fija universitaria de §2.6.3: **únicamente** cuando `tipo == "ReporteAcademicoCertificadoPorUniversidad"`, o cuando `tipo == "ReporteAcademicoRecibido"` tiene `origen == "Universidad"` y **no** trae `escalaMaxima` ni `reporteId` (compatibilidad con el reetiquetado `ProyeccionAcademicaCertificada → ReporteAcademicoRecibido` con `HechoUniversitario` descrito en §2.3.2 y §11.4). En esos dos casos explícitos, si falta `escalaMaxima`, asumir `20m`. En cualquier otro caso, si falta `escalaMaxima` → `Validacion.EventoIncompleto` (NO asumir `20`).
   - Validar `escalaMaxima > 0m` y `promedio >= 0m && promedio <= escalaMaxima`. Si falla → `Validacion.EventoIncompleto`.
   - **Compatibilidad crítica con `PanelDeIndicadoresTests` línea 78:** en esa prueba se publica `ReporteAcademicoRecibido` solo con `{ becaId }` para apagar `ReporteVencido`. `ProcesadorDeEventosRecibidos` ya registra `LogError` y descarta `Validacion.*` solo para `ProyeccionesDeImpacto` sin bloquear `ProyeccionesDeRiesgo`, por lo que `PanelDeIndicadoresTests` seguirá en verde.
   - Normalizar: `normalizado = Math.Round(promedio * 20m / escalaMaxima, 4, MidpointRounding.AwayFromZero)`.
   - Idempotencia y orden cronológico: si la fila `(BecaId, Periodo)` ya existe y `cuando < fila.RegistradoEn`, retornar `Result.Exito()` sin sobrescribir la versión más reciente.

4. **Presentación y riesgo:**
   - En `ReporteDeImpacto.Perfil` (`Domain/Impacto/ReporteDeImpacto.cs`): redondear el promedio del perfil individual a 2 decimales (`beca.Promedio is { } pr ? Math.Round(pr, 2, MidpointRounding.AwayFromZero) : null`) al presentar, manteniendo sin redondear el cálculo de `PoliticaDeAnonimizacion.PromedioAgregado` (que ya redondea a 2 decimales al final).
   - En `ProyeccionesDeRiesgo` (`Infrastructure/Indicadores/AdaptadoresDelPanel.cs`): agregar `["ReporteAcademicoTardio"] = r => r.ReporteVencido = false` y `["ReporteAcademicoCertificadoPorUniversidad"] = r => r.ReporteVencido = false`, respetando la guarda `if (cuando < fila.ActualizadoEn) return Result.Exito();`.

### D2 — Diseño institucional y logotipo del PDF de reporte de impacto (Tarea `3.4` · HU-68)

- Actualizar `GeneradorDePdfDeImpacto` (`Infrastructure/Impacto/AdaptadoresDeImpacto.cs` o clase dedicada `PdfInstitucionalDeImpacto` en `Infrastructure/Impacto/`) para generar un PDF 1.4 válido A4 vertical (`595 x 842`) sin dependencias externas, usando `/Helvetica` (`/F1`) y `/Helvetica-Bold` (`/F2`) con `WinAnsiEncoding` y flujos **sin compresión** (CRÍTICO: preserva la compatibilidad con `ReporteDeImpactoTests.CA_68_4_YCA_68_2_GruposPequenosEnOtrasYSinDatosSensiblesEnElPdf`, que inspecciona el PDF como texto `Latin1` buscando `%PDF` y ausencia de grupos pequeños/datos sensibles):
  - **Logotipo vectorial de la Fundación ASCENSO** con operadores vectoriales PDF (`rg`, `RG`, `re`, `f`, `m`, `l`, `S`): banda superior azul institucional (`#0F3D6E`), emblema geométrico de barras ascendentes/escudo en dorado (`#D49B2A`) y blanco, título `FUNDACIÓN ASCENSO` y subtítulo `REPORTE DE IMPACTO PARA DONANTES`.
  - **Resumen ejecutivo:** donante, periodo académico y rango de fechas, fecha de corte en hora de Venezuela, total de becarios, aporte total del donante y nota de escala académica normalizada (`escala 0–20`).
  - **Secciones por programa:** encabezado destacado, métricas financieras (Aporte, Comprometido, Desembolsado), promedio académico agregado (`X,XX / 20` o `sin datos suficientes`), tasas (Renovación, Conclusión, Revocación) y distribuciones anonimizadas por universidad y carrera.
  - **Perfiles individuales autorizados** (con aviso `SinPerfiles` cuando está vacío) y **pie de página institucional** con aviso de umbral de anonimización, privacidad (RD-25) y numeración `Página X de Y`, con salto de página automático.

### D3 — `IAlmacenDeArchivos` con Firebase Storage y eliminación de las 3 tablas `bytea` (Tareas `5.1` y `5.2` + C7)

- **Dependencia:** agregar `Google.Cloud.Storage.V1` versión `4.10.0` en `Ascenso.Reporteria.Infrastructure.csproj` (misma versión exacta de `src/Desembolsos` y `src/Comunicaciones`).
- **Puerto `IAlmacenDeArchivos` (`Application/Abstracciones/AlmacenDeArchivos.cs`):**
  - `Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default);`
  - `Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default);`
  - `Task<Result> EliminarAsync(string ruta, CancellationToken ct = default);`
  - Error estándar: `AlmacenDeArchivosErrors.NoDisponible = new("Integracion.AlmacenDeArchivosNoDisponible", ...)` (`ResultadoHttp.cs` ya traduce `Integracion.*` a HTTP `503 Service Unavailable`).
- **Implementaciones (`Infrastructure/Almacenamiento/AlmacenDeArchivos.cs`):**
  - `AlmacenDeArchivosFirebase`: inicialización perezosa reintentable con `GoogleCredential.FromFile` + `StorageClient.Create`, leyendo `FIREBASE_STORAGE_BUCKET` y `FIREBASE_CREDENTIALS_PATH`; `404` → `null` en `LeerAsync` y éxito en `EliminarAsync`; cualquier otro fallo → `Integracion.AlmacenDeArchivosNoDisponible` (fail-closed, sin degradar a disco ni BD).
  - `AlmacenDeArchivosEnMemoria`: `ConcurrentDictionary<string, byte[]>`, activo únicamente cuando `AlmacenDeArchivos:UsarSimulado` es `true`.
  - `AlmacenDeArchivosNoDisponible`: cuando no está en modo simulado y falta configuración de Firebase, retorna siempre `Integracion.AlmacenDeArchivosNoDisponible`.
- **Seguridad en arranque:** añadir `"AlmacenDeArchivos:UsarSimulado"` a `clavesSimuladas` en `Program.cs`; configurar `"AlmacenDeArchivos": { "UsarSimulado": true }` en `appsettings.Development.json` y `builder.UseSetting("AlmacenDeArchivos:UsarSimulado", "true");` en `ApiDePrueba.cs`.
- **Adaptación de los 3 puertos:**
  1. `IArchivosDeImpacto` (`CasosDeImpacto.cs`): `Task<Result> GuardarAsync(Guid reporteId, byte[] pdf, CancellationToken ct = default)` y `Task<Result<byte[]?>> LeerAsync(Guid reporteId, CancellationToken ct = default)` (mantiene `CrearEnlace` y `ReporteDelEnlaceAsync` sobre `enlace_de_reporte_de_impacto`). Implementación `ArchivosDeImpactoEnAlmacen` con clave `$"reporteria/impacto/{reporteId:D}.pdf"` (`application/pdf`). En `CasosDeImpacto.Generar`: llamar `await _archivos.GuardarAsync(...)` **antes** de `_reportes.Agregar(...)`; si falla, retornar el error (`503`) sin confirmar. En `DescargarReporteDeImpacto` y `DescargarReporteDeImpactoPorEnlace`: si `EsFallo` propagar `503`; si `null` retornar `ImpactoErrors.NoEncontrado` (`404`) / `ImpactoErrors.EnlaceVencido` (`410`).
  2. `IArchivosInstitucionales` (`CasosInstitucionales.cs`, **C7**): `Task<Result> GuardarAsync(Guid exportacionId, byte[] contenido, string tipoDeContenido, CancellationToken ct = default)` y `Task<Result<byte[]?>> LeerAsync(Guid exportacionId, CancellationToken ct = default)`. Implementación `ArchivosInstitucionalesEnAlmacen` con clave `$"reporteria/institucional/{exportacionId:D}"`. En `CasosInstitucionales.Armar`: llamar `await _archivos.GuardarAsync(exportacion.Id, contenido, tipoDeContenido, ct)` antes de `exportacion.Completar(...)`; si falla, retornar error (`503` síncrono sin confirmar; en segundo plano `TrabajoExportacionesInstitucionales` llama `FallarExportacionDeReporte`). En `DescargarExportacionDeReporte`: si `EsFallo` propagar `503`; si `null` retornar `InstitucionalErrors.NoEncontrada` (`404`).
  3. `IAlmacenDePaquetes` (`PuertosDeExportacion.cs`): `Task<Result> GuardarAsync(Guid exportacionId, byte[] contenido, CancellationToken ct = default)`, `Task<Result<byte[]?>> ObtenerAsync(Guid exportacionId, CancellationToken ct = default)` y `Task<Result> EliminarAsync(Guid exportacionId, CancellationToken ct = default)`. Implementación `AlmacenDePaquetesEnAlmacen` con clave `$"reporteria/auditoria/{exportacionId:D}.zip"` (`application/zip`). En `GeneracionDePaquetes.Handle(CompletarExportacionParaAuditoria)`: guardar en almacén **antes** de `exportacion.Completar(...)`. En `CasosDeExportacion.Handle(DescargarPaqueteDeAuditoria)`: si `EsFallo` propagar `503`; si `null` retornar `ExportacionErrors.EnlaceVencido` (`410`).
  4. **Pitfall crítico en `TrabajoGenerarPaquetesDeAuditoria.PurgarVencidos` (`AdaptadoresDeExportacion.cs`):** reemplazar `db.Paquetes.Where(...).ExecuteDeleteAsync(ct)` (la tabla `paquete_de_auditoria` ya no existe) por lectura de ids en `db.Exportaciones` con estado `Generada` y `VenceEn < limite`, eliminando cada objeto de forma idempotente vía `IAlmacenDePaquetes.EliminarAsync(id, ct)` (registrando advertencia si una falla sin abortar el resto).
- Eliminar `PdfDeReporte`, `ArchivoInstitucionalGuardado`, `PaqueteGuardado` (`DbSet<PaqueteGuardado> Paquetes`) y sus 3 mapeos de `ReporteriaDbContext.cs`.

### D4 — Migración EF Core única, overlay `src/Reporteria/compose.firebase.yml` y `.env.example`

- **Migración única `Hu68Hu69Hu72ImpactoYFirebase`** en `Infrastructure/Persistencia/Migraciones/`:
  - `DropTable(name: "archivo_de_reporte_institucional", schema: "reporteria")` (**C7**)
  - `DropTable(name: "pdf_de_reporte_de_impacto", schema: "reporteria")`
  - `DropTable(name: "paquete_de_auditoria", schema: "reporteria")`
  - En `reporteria.promedio_proyectado`: `AlterColumn` `promedio` a `numeric(8,4)`, `AddColumn` `promedio_original` (`numeric(8,4)`, default `0m`), `AddColumn` `escala_maxima` (`numeric(8,4)`, default `20m`).
- **Overlay `src/Reporteria/compose.firebase.yml`** siguiendo el patrón exacto de `src/Comunicaciones/compose.firebase.yml`:
  - Servicio `reporteria`.
  - `AlmacenDeArchivos__UsarSimulado: "false"`.
  - `FIREBASE_CREDENTIALS_PATH: /run/secrets/firebase-reporteria.json`.
  - `FIREBASE_STORAGE_BUCKET: ${FIREBASE_STORAGE_BUCKET:?Define FIREBASE_STORAGE_BUCKET en .env}`.
  - Volumen `${REPORTERIA_FIREBASE_ARCHIVO:?Define REPORTERIA_FIREBASE_ARCHIVO en .env}:/run/secrets/firebase-reporteria.json:ro` con `bind: { create_host_path: false }`.
- **`.env.example`**: añadir vacía `REPORTERIA_FIREBASE_ARCHIVO=` (0 secretos).

## Risks / Trade-offs

- **Regresión en `PanelDeIndicadoresTests.CA_80_4_...` (línea 78)** → Mitigado porque `ProcesadorDeEventosRecibidos` aísla el error `Validacion.*` en `ProyeccionesDeImpacto` sin impedir que `ProyeccionesDeRiesgo` procese `{ becaId }`.
- **Compresión en PDF que rompa la inspección textual `Latin1` de `ReporteDeImpactoTests`** → Mitigado generando flujos PDF 1.4 sin compresión y con `WinAnsiEncoding`.
- **Fallo al compilar `PurgarVencidos` tras eliminar `db.Paquetes`** → Mitigado actualizándolo para iterar exportaciones vencidas y llamar `IAlmacenDePaquetes.EliminarAsync`.
- **Objetos huérfanos si falla el commit posterior en PostgreSQL** → Mitigación aceptable en esta etapa; `IAlmacenDeArchivos.EliminarAsync` queda disponible para limpieza compensatoria futura.
