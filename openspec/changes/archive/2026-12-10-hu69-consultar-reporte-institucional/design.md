# Design: HU-69 Consultar el reporte consolidado institucional

> **Microservicio:** `Ascenso.Reporteria` (`src/Reporteria`, contexto Reportería). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/reporte-institucional/spec.md` (requisitos). Usa el microservicio `Ascenso.Reporteria` de la HU-67 (PR #24) y las proyecciones de la HU-68 (PR #25), todavía no mergeadas en develop.

Modelo de referencia:
- `docs/ddd/area-6/05-agregados-resumen.md` (`ProyeccionInstitucional`, `ExportacionDeReporte`).
- `15-eventos-de-dominio.md` §3 (columna Rep.), `17-consistencia-y-concurrencia.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.
- Nota de diseño de la HU: modelo de consulta separado que se actualiza por eventos (CQRS).

## Goals / Non-Goals

**Goals:**
- `ProyeccionInstitucional` por `(Periodo, Programa, Universidad, Carrera)` alimentada por eventos.
- Consulta con filtros y agrupaciones sobre la proyección, con fecha de actualización.
- Exportación CSV o PDF, en segundo plano cuando supera un umbral.

**Non-Goals:**
- Reportes por programa para Coordinadores y finanzas (ven los de sus programas en sus áreas).
- Panel en tiempo real (HU-80).

## Decisions

### 1. Proyección (CQRS)
Tabla `proyeccion_institucional` en el esquema `reporteria_lectura` con contadores por estado de postulación, becarios activos, aportes y desembolsado. Manejadores idempotentes por id de evento. `ActualizadoEn` = hora del último evento aplicado (CA-69.4).

### 2. Consulta
`ConsultarConsolidadoInstitucional(filtros, agrupacion)` lee solo la proyección (réplica de lectura si existe), así que no compite con las bases transaccionales de las Áreas 1 a 5 (CA-69.3). Sin filas → totales en cero (FA-2).

### 3. Exportación
- Si la cantidad estimada de filas supera un umbral (por ejemplo, 10.000), se crea `ExportacionDeReporte` y un trabajo de Hangfire genera el archivo; al terminar, Comunicaciones avisa a la Dirección (FA-1).
- Si no, se genera en la misma petición.
- `ReporteInstitucionalExportado` (usuario, filtros, formato) en la bitácora local.

### 4. Acceso
Permiso `VerConsolidadoInstitucional`, que por defecto solo tiene el tipo Dirección, verificado en el servidor con el servicio de autorización del Área 7 y exigiendo sesión con segundo factor (RN-12).

## Risks / Trade-offs

- [Consistencia eventual] → Mitigación: la vista muestra la fecha de actualización.

## Open Questions

- Umbral de filas para pasar la exportación a segundo plano.
