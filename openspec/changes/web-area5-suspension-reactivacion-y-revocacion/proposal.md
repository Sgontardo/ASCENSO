## Why

El portal `src/Web` tiene actualmente un placeholder de 9 líneas en `src/app/(portal)/seguimiento/page.tsx` y carece de las pantallas de ciclo de vida de la beca que ya soporta `Ascenso.GestionDeBecas.Api` (Área 5). Este cambio crea la base modular `features/seguimiento` y las pantallas de suspensión, posposición de revisión, reactivación con verificación académica y revocación irreversible con OTP.

**Trazabilidad:**
- **RF / Reglas:** RF-21 (suspensión y reactivación), RF-22 (revocación con OTP), RF-27 (verificación de estatus académico al reactivar tras pausa); RN-02 (conflicto de interés), RN-03 (bitácora), RN-11 (OTP), RN-12 (2FA), RN-19, RN-26, RD-15, RD-16; consistencia bajo concurrencia (RNF).
- **Historias de usuario:** HU-45 (Suspender una beca), HU-46 FA-4 (Posponer la fecha de revisión de una suspensión), HU-47 (Reactivar una beca suspendida), HU-48 (Revocar una beca con código de un solo uso).
- **Microservicio(s) afectado(s):** `src/Web` (consume `Ascenso.GestionDeBecas.Api` vía el rewrite `/api/seguimiento/:ruta*` de `src/Web/next.config.ts`; sin cambios C# ni migraciones).

## What Changes

- Base del módulo `src/Web/src/features/seguimiento/`: `configuracion.ts`, `tipos.ts`, `errores.ts`, puerto `FuenteDeSeguimiento`, adaptador `fuenteHttp.ts`, `fuenteSimulada.ts`, proveedor/hooks `useSeguimiento.tsx` y `components/InsigniaDeEstadoBeca.tsx`.
- Reutilización del componente `ConfirmacionOtp` (de Área 4, o promovido a `src/Web/src/shared/ui/ConfirmacionOtp.tsx` con re-export para evitar acoplamiento entre features).
- Nuevas rutas Next.js:
  - `/seguimiento/becas`: Panel operativo de gestión de becas para `Coordinador` y acceso ejecutivo para `Direccion` / `AdministradorFinanciero` (con 2FA).
  - `/seguimiento/becas/[becaId]`: Detalle y acciones de ciclo de vida de la beca: **Suspender** (HU-45), **Posponer revisión** (HU-46 FA-4), **Reactivar** con verificación académica (HU-47) y **Revocar** con OTP irreversible (HU-48).
- Entrada en `src/Web/src/shared/auth/navegacionPorRol.ts`: `clave: "gestion-de-becas"`, `etiqueta: "Gestión de becas"`, `ruta: "/seguimiento/becas"`, `area: "seguimiento"`, `roles: ["Coordinador", "Direccion", "AdministradorFinanciero"]` (preserva `navegacionPorRol.test.ts` y nunca usa el rol obsoleto `Auditor`).

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `web-frontend`: Incorpora la arquitectura base del módulo Seguimiento y las pantallas de suspensión, posposición de revisión, reactivación y revocación con OTP (HU-45, HU-46 FA-4, HU-47, HU-48).

## Impact

- Archivos nuevos bajo `src/Web/src/features/seguimiento/` y `src/Web/src/app/(portal)/seguimiento/becas/`.
- Actualización mínima en `src/Web/src/shared/auth/navegacionPorRol.ts` (y promoción opcional de `ConfirmacionOtp.tsx` a `shared/ui/` con re-export).
- Sin cambios en backend `.NET`, `docker-compose.yml`, `.env.example`, ni secretos.
