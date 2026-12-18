# Design: HU-52 Recibir el reporte académico desde la universidad aliada

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Usa los agregados de HU-51 en Gestión de la Beca. Patrón ACL: el dominio define el puerto y cada universidad tiene un adaptador (`docs/ddd/area-5/03`, `09`).

## Goals / Non-Goals

**Goals:** puerto `IProveedorEstatusAcademico`, `FabricaDeProveedoresAcademicos`, un adaptador simulado por universidad, `RecibirReporteCertificado`, resolución de reporte vigente y proceso programado idempotente.
**Non-Goals:** integración real en tiempo real con sistemas académicos; la evaluación de permanencia (HU-54); la reactivación que usa la consulta puntual de matrícula (HU-47, fuera de esta área, que reutilizará `ObtenerMatriculaVigente`).

## Decisions

Programas conserva la configuración de universidades y convenios. Gestión de la Beca ejecuta la consulta y la certificación académica. Comunicaciones entrega los avisos.

### 1. Puerto y adaptadores
`IProveedorEstatusAcademico.ObtenerReporte(universidadId, identificacion, periodo)` y `ObtenerMatriculaVigente(...)` devuelven `EstatusAcademicoNormalizado` (promedio en escala común, aprobadas, reprobadas, matrícula). Un adaptador por universidad en `Infrastructure`; `FabricaDeProveedoresAcademicos` elige según la universidad de la beca. La conversión de escala vive en `Promedio.NormalizarA20()`, no en el adaptador. Credenciales y URL por universidad desde variables de entorno (CA-52.5). El dominio no referencia adaptadores (prueba de arquitectura).

### Recepción para el dictamen de renovación

`PUT /internos/becas/{becaId}/periodos/{periodoId}/reporte-certificado` recibe un reporte versionado con la referencia de certificación, el promedio y su escala, las materias, la matrícula y los valores de condiciones. El JWT debe tener rol de integración y el cliente `azp` asociado a la universidad en `GESTION_BECAS_REPORTES_CLIENTES__<uuid>`. La universidad y el periodo deben coincidir con la beca vigente. La aprobación consulta ese reporte por separado del contexto de renovación y usa el promedio normalizado a 20.

`publicar-certificacion.py` recibe por entrada estándar un JSON con `becaId`, `periodoAcademicoId`, `identificacion` y `periodo`. Consulta por POST el contrato académico de la universidad con `identificacion` y `periodo`. La respuesta incluye el reporte certificado, `identificacion`, `universidadId` y `periodoAcademicoId`. El adaptador comprueba esas referencias antes de autenticarse en Keycloak y entregar el reporte a Gestión.

La configuración usa `REPORTE_UNIVERSIDAD_ID`, `REPORTE_UNIVERSIDAD_URL`, `REPORTE_UNIVERSIDAD_TOKEN`, `REPORTE_KEYCLOAK_TOKEN_URL`, `REPORTE_GESTION_URL`, `REPORTE_GESTION_CLIENT_ID` y `REPORTE_GESTION_CLIENT_SECRET`. Se verificó la entrega en Compose con una universidad simulada, Keycloak y Gestión de Becas. Quedan pendientes un endpoint universitario real, el historial académico y la consulta programada de HU-52.

### 2. Agregado
`SeguimientoAcademico.RecibirReporteCertificado(EstatusAcademicoNormalizado)` registra el reporte con origen `Universidad`, publica `ReporteAcademicoCertificadoPorUniversidad` y, si ya había reporte del becario con valores distintos, `DiscrepanciaDeReporteDetectada` (INV-SEG-03). `ResolutorDeReporteVigente` decide el vigente. `RegistrarRetiroInformado` registra el retiro y alerta (INV-SEG-10); la beca no cambia.

### 3. Proceso programado
Hangfire. Por cada seguimiento abierto sin reporte certificado de una universidad con intercambio, consulta la API. Idempotente: un reporte por beca y periodo; registra `(beca, periodo, día)`. Reintentos: 3 espaciados (configurable) con `ConsultaAUniversidadFallida`; tras el tercero alerta al Coordinador y la Dirección y no bloquea al resto. Los fallos por becario (no reconocido, datos inválidos) se guardan para revisión y el proceso sigue.

### 4. Cuándo el reporte está completo
Si el programa tiene condiciones que la universidad no informa, el reporte certificado queda a la espera de que el becario las complete (HU-51 FA-3) antes de evaluar. Se notifica al becario.

### 5. Eventos
`ReporteAcademicoCertificadoPorUniversidad`, `DiscrepanciaDeReporteDetectada`, `ConsultaAUniversidadFallida`: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodoAcademicoId`, `periodo`, `instante`. Gestión de la Beca proyecta la certificación por `becaId` y `periodoAcademicoId` en el historial local.

## Risks / Trade-offs

- [La API de cada universidad es simulada] → los adaptadores quedan aislados; cambiar a una real solo toca `Infrastructure`.
- [Una respuesta inválida podría exponer datos del becario en logs] → solo se guarda la respuesta para revisión, sin registrarla en el log técnico.

## Migration Plan

Migración que agrega la tabla de respuestas guardadas para revisión y la marca de discrepancia. Rollback: revertirla.

## Open Questions

- Cómo se determina "al terminar el periodo" (se asume la apertura del seguimiento; confirmar con el Área 7).
- Qué identificación del becario espera cada universidad.
- Si el reporte certificado con condiciones propias pendientes cuenta como "completo" para evaluar (decisión 4).
