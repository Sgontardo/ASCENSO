## Why

Para completar la operación académica y administrativa del Área 5 en `src/Web`, faltan las pantallas de renovaciones de beca (solicitud del becario, evaluación con reserva presupuestaria y autorización tardía) y de pausas temporales (solicitud con justificante, retiro y evaluación por el Coordinador), cuyos endpoints ya existen en `Ascenso.GestionDeBecas.Api`.

**Trazabilidad:**
- **RF / Reglas:** RF-26 (renovación de beca y evaluación), RF-27 (solicitud y evaluación de pausa temporal); RN-02, RN-03, RN-04, RN-12, RN-22, RN-23, RN-24, RN-25; carga segura de justificante PDF/JPEG/PNG ≤ 10 MiB (RNF).
- **Historias de usuario:** HU-56 (Solicitar la renovación de la beca), HU-57 (Evaluar la solicitud de renovación), HU-58 FA-1 (Autorizar solicitud tardía de renovación), HU-59 (Solicitar una pausa de la beca), HU-60 (Evaluar la solicitud de pausa).
- **Dependencia:** Construye sobre `src/Web/src/features/seguimiento/`.
- **Microservicio(s) afectado(s):** `src/Web` (consume `Ascenso.GestionDeBecas.Api` vía `/api/seguimiento/:ruta*`; sin cambios C# ni migraciones).

## What Changes

- Ampliación de `FuenteDeSeguimiento`, `fuenteHttp.ts` (incluyendo envío `multipart/form-data` para justificante de pausa y descarga binaria autenticada de justificante vía `Blob`) y `fuenteSimulada.ts`.
- Nuevas rutas Next.js:
  - `/seguimiento/mi-beca/renovaciones` (`Becario`): elegibilidad, ventana de renovación, periodos restantes, monto estimado, historial y envío de solicitud (HU-56).
  - `/seguimiento/renovaciones` (`Coordinador` + 2FA): bandeja de renovaciones por evaluar con dictamen, promedio vs mínimo, presupuesto disponible, aprobación (`200`, `202 ReservaEnCurso`, `409 PresupuestoInsuficiente`), rechazo con motivo y autorización de solicitud tardía (HU-57, HU-58 FA-1).
  - `/seguimiento/mi-beca/pausas` (`Becario`): duración máxima permitida, solicitud con motivo, fechas y justificante único ≤ 10 MiB, y retiro de solicitud `Pendiente` (HU-59).
  - `/seguimiento/pausas` (`Coordinador` + 2FA): bandeja de pausas por evaluar con indicador de desembolsos programados (`hayProgramados`), descarga autenticada del justificante, aprobación y rechazo con motivo obligatorio (HU-60).
- Entradas en `src/Web/src/shared/auth/navegacionPorRol.ts`: `Renovaciones` (`/seguimiento/renovaciones`, rol `Coordinador`) y `Solicitudes de pausa` (`/seguimiento/pausas`, rol `Coordinador`).

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `web-frontend`: Incorpora las pantallas de renovaciones de beca (HU-56, HU-57, HU-58 FA-1) y pausas temporales con descarga segura de justificantes (HU-59, HU-60).

## Impact

- Ampliación de `src/Web/src/features/seguimiento/` y nuevas rutas bajo `src/Web/src/app/(portal)/seguimiento/`.
- Actualización de `src/Web/src/shared/auth/navegacionPorRol.ts`.
- Sin cambios en backend `.NET`, `docker-compose.yml`, `.env.example`, ni secretos.
