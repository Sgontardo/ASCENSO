## Why

Una vez establecida la base de `features/desembolsos` y el componente reutilizable `ConfirmacionOtp` (change `web-area4-datos-de-pago-y-mis-desembolsos`), el portal necesita las vistas operativas financieras y de supervisión del Área 4 para reemplazar el placeholder de `/desembolsos` y habilitar la programación de calendarios, confirmación de pagos con OTP, resolución de fallas/devoluciones, alertas de revisión de suspensión y reportes financieros exportables.

**Trazabilidad:**
- **RF / Reglas:** RF-19, RF-20, RF-21 (alertas de revisión de suspensión), RF-23; RN-03, RN-04, RN-05, RN-11, RN-12, RN-17, RN-18, RN-19, RN-22, RD-13, RD-14; procesamiento en segundo plano sin afectar lo transaccional (RNF).
- **Historias de usuario:** HU-42 (Programar el calendario de desembolsos), HU-43 (Confirmar un desembolso pagado con código de un solo uso), HU-44 (Registrar un desembolso fallido o devuelto y reprogramarlo), HU-46 (Alertar la fecha de revisión de una suspensión — bandeja del Coordinador), HU-50 (Generar el reporte de estado financiero por programa).
- **Dependencia:** Construye sobre `src/Web/src/features/desembolsos/` y `ConfirmacionOtp.tsx` introducidos por `web-area4-datos-de-pago-y-mis-desembolsos`.
- **Microservicio(s) afectado(s):** `src/Web` (consume `Ascenso.Desembolsos.Api` vía `/api/desembolsos/:ruta*`; sin cambios C# ni migraciones).

## What Changes

- Ampliación de `FuenteDeDesembolsos`, `fuenteHttp.ts` y `fuenteSimulada.ts` con los endpoints de `CalendarioController`, `DesembolsosController`, `AlertasDeRevisionController` y `ReportesFinancierosController`, además de catálogos de programas/periodos/donantes de solo lectura (mismo patrón de `features/reporteria/fuenteHttp.ts`).
- Reemplazo del placeholder `src/Web/src/app/(portal)/desembolsos/page.tsx` por el panel operativo financiero con secciones **Becas por programar (HU-42)**, **Desembolsos programados (HU-43)** y **Desembolsos por resolver (HU-44)**, más enlace a **Modificar datos de pago (HU-41 FA-4)** y vista ejecutiva con acceso a **Reportes financieros (HU-50)** para `Direccion`.
- Nuevas rutas Next.js:
  - `/desembolsos/reportes`: Reporte de estado financiero por programa con polling en segundo plano y descarga privada CSV/PDF (HU-50, roles `AdministradorFinanciero`, `Direccion`, `Coordinador` con 2FA).
  - `/desembolsos/alertas-suspension`: Bandeja de alertas vigentes de revisión de suspensión para `Coordinador` con 2FA (HU-46).
- Entradas en `src/Web/src/shared/auth/navegacionPorRol.ts`: `Reportes financieros` (`/desembolsos/reportes`, roles `["AdministradorFinanciero", "Direccion", "Coordinador"]`) y `Revisiones de suspensión` (`/desembolsos/alertas-suspension`, rol `["Coordinador"]`), manteniendo `/desembolsos` intacto para `["AdministradorFinanciero", "Direccion"]` (preserva `navegacionPorRol.test.ts`).

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `web-frontend`: Incorpora las pantallas operativas de Desembolsos (HU-42, HU-43, HU-44), alertas de revisión de suspensión (HU-46) y reportes financieros exportables (HU-50).

## Impact

- Ampliación de `src/Web/src/features/desembolsos/` y reemplazo/creación de rutas bajo `src/Web/src/app/(portal)/desembolsos/`.
- Actualización de `src/Web/src/shared/auth/navegacionPorRol.ts`.
- Sin cambios en backend `.NET`, `docker-compose.yml`, `.env.example`, ni secretos.
