# Design: HU-50 Generar el reporte de estado financiero por programa

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Es una consulta con exportación; no cambia agregados. Combina datos locales (desembolsos, réplica de becas) con datos del Área 3 (presupuesto total, aportes, comprometido). Referencias: `docs/ddd/area-4/11-casos-de-uso.md`, `12-consistencia-y-concurrencia.md` (reportes).

## Goals / Non-Goals

**Goals:**
- Consulta `GenerarReporteFinanciero` con las fórmulas de la spec.
- Exportación CSV y PDF sin datos personales, en segundo plano si es grande.

**Non-Goals:**
- El portal de donantes (fuera de alcance): el equipo de la Fundación envía el archivo.
- El reporte de impacto con becarios y resultados académicos (RF-33, Área 6).

## Decisions

### 1. Fuentes de las cifras
- **Área 3** (`IPresupuestoProgramaPort.ObtenerResumen(programaId, periodo)`): presupuesto total, aportes por donante, comprometido por categoría (ofertas emitidas, becas, renovaciones pendientes) y montos liberados. Adaptador HTTP y simulado (solo `Development` y pruebas). *(Nota: el contrato actualmente publicado en `docs/ddd/area-3/03-bounded-context-y-context-map.md` aún no incluye `ObtenerResumen`; queda por acordar con el Área 3).*
- **Este servicio**: desembolsado (Pagados menos Devueltos), desembolsos Fallidos o Devueltos sin resolver, becas por estado (réplica `becas_para_pagos`).
La fecha de corte es el instante de la consulta; el reporte la muestra siempre, porque el presupuesto del Área 3 es eventualmente consistente.

### 2. Modelo de lectura
`ReporteFinancieroDto` por programa: `total`, `aportesPorDonante[]`, `comprometido` (con desglose), `desembolsado`, `disponible`, `becasPorEstado`, `liberadoPorRevocacion`, `pendientesDeResolver`, `fechaDeCorte`. Las consultas usan el `DbContext` de solo lectura y no bloquean escrituras.

### 3. Exportación (Strategy)
`IExportadorDeReporte { FormatoDeExportacion Formato; Generar(ReporteFinancieroDto) }` con `ExportadorCsv` y `ExportadorPdf` (por ejemplo, QuestPDF). Ningún DTO contiene nombres, identificaciones ni datos socioeconómicos, así que el archivo no puede filtrarlos por construcción. Los archivos se guardan en Firebase (`IAlmacenDeArchivos`, la misma cuenta de la Fundación) y se entrega una URL de descarga con vigencia limitada.

### 4. Segundo plano
Un reporte de todos los programas o de varios periodos se encola en Hangfire; el endpoint responde `202` con un id de seguimiento, y al terminar se publica `ReporteFinancieroListo` por outbox para que Comunicaciones notifique al usuario (evento pendiente de agregar al catálogo del Área 6). Los reportes pequeños se generan en la misma solicitud.

### 5. API y autorización
| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `POST /reportes/financiero` `{ programas?, periodo(s), donante?, formato? }` | `GenerarReporteFinanciero` | `AdministradorFinanciero`, `Direccion` o `Coordinador` (con 2FA) |
| `GET /reportes/financiero/{id}` | `ObtenerEstadoDelReporte` | mismo |
| `GET /reportes/financiero/{id}/archivo` | descarga | mismo |

Para `Coordinador`, un `AlcanceDelProgramaBehavior` verifica que cada programa solicitado esté en sus programas a cargo (provisionalmente desde claim del JWT hasta integrar la consulta de contexto de autorización del Área 7, D-A7-06). La bitácora registra `ReporteFinancieroExportado` solo cuando se genera el archivo.

## Risks / Trade-offs

- [Las cifras del Área 3 y de este servicio pueden diferir unos segundos] → se muestra la fecha de corte y se calcula todo en la misma consulta.
- [Reportes muy grandes] → segundo plano, paginación de la consulta y tiempo máximo del trabajo.
- [Archivos exportados con vigencia limitada en Firebase] → se borran por una política de retención (Open Questions).
- [El contrato de `ObtenerResumen` con el Área 3 no existe aún] → el puerto y el adaptador simulado permiten avanzar.

## Migration Plan

Migración que agrega la tabla `reportes_financieros` (id, solicitante, criterios, estado, ruta del archivo, fecha de corte). Rollback: revertir la migración.

## Open Questions

- Ampliación de contrato del Área 3 con `ObtenerResumen(programaId, periodo)` (hoy `IPresupuestoProgramaPort` en `docs/ddd/area-3/03-bounded-context-y-context-map.md` solo expone reservas y movimientos de desembolso) y datos del donante.
- Incorporación de `ReporteFinancieroListo` en el catálogo de Comunicaciones (`docs/ddd/area-6/15-eventos-de-dominio.md`).
- Transición del alcance por programa del Coordinador hacia `GET /autorizacion/contexto/{usuarioId}` del Área 7 (D-A7-06).
- Retención de los archivos exportados en Firebase.
- Si el reporte por donante necesita los datos del donante del Área 3 (nombre) o solo su id.