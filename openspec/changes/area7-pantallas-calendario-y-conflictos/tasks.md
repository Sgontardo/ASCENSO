## 1. Pruebas primero

- [x] 1.1 APIs: rutas y cuerpos de calendario, conflictos y búsqueda.
- [x] 1.2 Calendario: lista por estado, crear con validación AAAA-N y fechas, acciones según el estado, adelantar con justificación y confirmación, aviso sin periodo siguiente.
- [x] 1.3 Conflictos: búsqueda que muestra solo nombre, cédula y programa; explicación y confirmación obligatorias; mis declaraciones.
- [x] 1.4 Reasignaciones: pendientes, alternos elegibles y asignación.

## 2. Implementación

- [x] 2.1 `calendarioApi` y `conflictosApi` con sus hooks.
- [x] 2.2 Componentes `CalendarioAcademico`, `ConflictosDeInteres` y `ReasignacionesDeConflictos`.
- [x] 2.3 Páginas con `GuardiaDeIdentidad`, tarjetas en `PanelIdentidad`, entrada de menú y ruta de búsqueda en `next.config.ts`.

## 3. Verificación

- [x] 3.1 `vitest run`, `eslint`, `tsc` y `next build` del portal.
- [x] 3.2 `openspec validate area7-pantallas-calendario-y-conflictos`.
