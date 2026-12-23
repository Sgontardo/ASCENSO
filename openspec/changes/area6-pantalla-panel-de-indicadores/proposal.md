## Why

La Auditoría al 100 % marca sin interfaz el panel de indicadores en tiempo real (RF-40 poderoso, HU-80). Reportería ya calcula el panel y avisa los cambios por `/hubs/indicadores`; falta la pantalla de la Dirección.

## What Changes

- **Trazabilidad:** HU-80.
- **Extiende `features/reporteria`:** el puerto suma `panel` y `detalleDeIndicador`; el proveedor acepta un canal en vivo y el hook `useEventoDeIndicadores` reusa el adaptador SignalR de `features/comunicaciones`.
- **Panel** (`/reporteria/indicadores`, Dirección): filtros por periodo y programa; postulantes activos, tasa de aprobación, presupuesto disponible con lo ejecutado y becarios en riesgo; barra de ejecutado por programa; detalle de cada indicador; aviso «Sin datos para este filtro»; recálculo automático cuando llega `indicadoresActualizados`.
- **Navegación:** «Panel de indicadores» para la Dirección.

## Capabilities

### Modified Capabilities

- `web-frontend`

## Impact

- **Portal (`src/Web`):** `features/reporteria/*`, `app/(portal)/reporteria/indicadores`, `shared/auth/navegacionPorRol.ts`.
- **Dependencias:** se fusiona después de los changes `area6-pantallas-notificaciones-y-consultas` (PR #251, trae el canal SignalR), `area6-pantallas-consentimiento-e-impacto` (PR #252) y `area6-pantallas-consolidado-bitacora-y-exportacion` (PR #254).
- **Backend y otras áreas:** sin cambios.
