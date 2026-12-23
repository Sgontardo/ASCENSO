## Why

La Auditoría al 100 % marca sin interfaz el consolidado institucional (RF-35, HU-69), la consulta de la bitácora (RF-36, HU-71) y la exportación para auditoría externa (RF-37, HU-72). Reportería ya expone los tres; falta que la Dirección, la Coordinación y la Administración financiera puedan usarlos desde el portal.

## What Changes

- **Trazabilidad:** RF-35 / HU-69, RF-36 / HU-71, RF-37 / HU-72.
- **Extiende `features/reporteria`** (change `area6-pantallas-consentimiento-e-impacto`): el puerto `FuenteDeReporteria` suma consolidado, bitácora y exportación para auditoría, con sus adaptadores HTTP y simulado.
- **Consolidado institucional** (`/reporteria/consolidado`, Dirección): filtros por periodo (o todos) y programa, agrupación por periodo, programa, universidad o carrera; totales (postulaciones por estado, becarios activos, presupuesto gestionado y desembolsado) y filas por grupo; aviso cuando no hay datos o el gestionado no aplica; exportar en CSV o PDF, con descarga inmediata o aviso de que se prepara en segundo plano.
- **Bitácora** (`/reporteria/bitacora`, Dirección y Coordinación): búsqueda por entidad, persona, actor, acción, programa y rango de fechas; resultados paginados; detalle de un registro con estado anterior, nuevo, justificación y datos; exportación en CSV o PDF. Sin ninguna acción de edición o borrado.
- **Exportación para auditoría** (`/reporteria/auditoria`, Administración financiera y Dirección): programa y periodo o rango; vista previa con secciones y documentos estimados; confirmar; lista de mis exportaciones con estado, faltantes, descarga del ZIP mientras el enlace esté vigente y regeneración cuando venció.
- **Navegación:** «Consolidado institucional», «Bitácora» y «Exportación para auditoría» por rol.

## Capabilities

### Modified Capabilities

- `web-frontend`

## Impact

- **Portal (`src/Web`):** `features/reporteria/*`, `app/(portal)/reporteria/{consolidado,bitacora,auditoria}`, `shared/auth/navegacionPorRol.ts`.
- **Dependencia:** se fusiona después del change `area6-pantallas-consentimiento-e-impacto` (PR #252), porque extiende su módulo.
- **Backend y otras áreas:** sin cambios.
