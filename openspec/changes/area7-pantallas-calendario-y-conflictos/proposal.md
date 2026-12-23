## Why

La Auditoría al 100 % marca RF-38 (calendario académico, HU-78) y RF-39 (conflictos de interés, HU-79) como servicios terminados sin interfaz: la Dirección no puede crear ni administrar periodos desde el portal, y el personal no puede declarar un conflicto ni la Dirección asignar al responsable alterno. Este change agrega esas pantallas al módulo de Identidad y acceso del Área 7.

## What Changes

- **Trazabilidad:** RF-38 / HU-78 (calendario académico), RF-39 / HU-79 (conflictos de interés).
- **Calendario académico** (`/identidad/calendario`, Dirección con 2FA): lista de periodos con su estado (Futuro, Actual, Anterior); crear un periodo (código AAAA-N, inicio y fin); editar fechas (Futuro libremente, Actual solo el fin); eliminar un Futuro; adelantar un Futuro a Actual con justificación y confirmación; aviso si faltan 30 días o menos para el fin del Actual y no hay un periodo Futuro.
- **Conflictos de interés** (`/identidad/conflictos`, Coordinador y Dirección con 2FA): buscar al postulante por nombre o cédula viendo solo nombre, cédula y programa; declarar con causa, explicación y confirmación de que es irreversible; lista de mis declaraciones.
- **Reasignaciones** (`/identidad/reasignaciones`, Dirección con 2FA): bandeja de reasignaciones pendientes y asignadas, sin la explicación del conflicto, y asignación del responsable alterno entre los usuarios activos de Coordinación o Dirección.
- **Navegación:** tarjetas nuevas en el panel de Identidad y una entrada «Conflictos de interés» para el Coordinador, que hoy no ve Identidad.

## Capabilities

### Modified Capabilities

- `web-frontend`

## Impact

- **Portal (`src/Web`):** `features/identidad/api/{calendarioApi,conflictosApi}.ts`, `features/identidad/components/{CalendarioAcademico,ConflictosDeInteres,ReasignacionesDeConflictos}.tsx`, páginas bajo `app/(portal)/identidad/`, `PanelIdentidad` y `navegacionPorRol`.
- **Proxy del portal:** `next.config.ts` agrega `/internos/postulantes/buscar` a la lista de rutas de Postulaciones. El endpoint ya existe y ya admite al personal con 2FA; solo faltaba la ruta en el proxy.
- **Backend:** sin cambios.
