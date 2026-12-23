## Why

Comunicaciones permite que el Coordinador del programa y la Dirección cambien cuándo se recuerdan los plazos (HU-63 FA-2), cuándo se avisa al comité (HU-64 FA-4) y cuántos días hábiles puede esperar una consulta (HU-66 FA-1). Hoy eso solo se puede hacer por la API; falta la pantalla.

## What Changes

- **Trazabilidad:** RF-30 / HU-63, RF-31 / HU-64, HU-66.
- **Puerto `FuenteDeComunicaciones`:** `programas`, `politica`, `cambiarAntelaciones`, `cambiarHorasDelComite` y `cambiarDiasSinRespuesta`, con sus adaptadores HTTP y simulado.
- **Pantalla** `/comunicaciones/recordatorios` (Coordinador y Dirección): elegir el programa; ver las antelaciones de hoy y las programadas; cambiar días de antelación (rigen desde mañana), horas de aviso al comité y días hábiles sin respuesta (de inmediato), con las mismas validaciones del servicio.
- **Navegación:** «Recordatorios y avisos».

## Capabilities

### Modified Capabilities

- `web-frontend`

## Impact

- **Portal (`src/Web`):** `features/comunicaciones/*`, `app/(portal)/comunicaciones/recordatorios`, `shared/auth/navegacionPorRol.ts`.
- **Backend y otras áreas:** sin cambios.
