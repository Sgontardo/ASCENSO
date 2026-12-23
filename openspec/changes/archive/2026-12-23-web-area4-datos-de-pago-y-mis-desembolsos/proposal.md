## Why

El portal `src/Web` tiene actualmente un placeholder de 9 líneas en `src/app/(portal)/desembolsos/page.tsx`, mientras el microservicio `Ascenso.Desembolsos.Api` (Área 4) ya expone todos los endpoints HTTP de datos de pago y consulta de desembolsos del becario. Este cambio implementa la arquitectura base del módulo frontend `features/desembolsos`, el componente reutilizable de confirmación OTP y las pantallas de autogestión del becario y modificación financiera de datos de pago.

**Trazabilidad:**
- **RF / Restricciones:** RF-19, RF-20, restricción técnica del cliente sobre código de un solo uso (OTP) para modificar datos de pago, protección de datos personales (RNF, RD-25), RN-03, RN-11, D-12.
- **Historias de usuario:** HU-40 (Registrar los datos de pago del becario), HU-41 (Modificar los datos de pago con código de un solo uso — Becario y Administrador financiero FA-4), HU-49 (Consultar mi calendario y el estado de mis desembolsos).
- **Microservicio(s) afectado(s):** `src/Web` (consume `Ascenso.Desembolsos.Api` vía el rewrite `/api/desembolsos/:ruta*` ya configurado en `src/Web/next.config.ts`; sin cambios C# ni migraciones).

## What Changes

- Arquitectura base de `src/Web/src/features/desembolsos/`: `tipos.ts`, `configuracion.ts`, `errores.ts`, puerto `FuenteDeDesembolsos`, adaptador `fuenteHttp.ts`, `fuenteSimulada.ts`, proveedor/hooks `useDesembolsos.tsx`, `components/InsigniaDeEstado.tsx` y el componente reutilizable `components/ConfirmacionOtp.tsx`.
- Navegación en `src/Web/src/shared/auth/navegacionPorRol.ts` agregando `Mis desembolsos` (`/desembolsos/mi-beca`, rol `Becario`), sin referenciar el rol obsoleto `Auditor` y sin alterar la ruta `/desembolsos` para `Coordinador` ni `Postulante` (preserva `navegacionPorRol.test.ts`).
- Prop opcional `mensajeSinSegundoFactor?: string` en `src/Web/src/shared/auth/GuardiaDeRuta.tsx` (conservando `MENSAJE_SIN_SEGUNDO_FACTOR` como valor por defecto para no romper pruebas existentes de Evaluación).
- Nuevas pantallas y rutas Next.js:
  - `/desembolsos/mi-beca`: Mis desembolsos del becario (HU-49) con KPIs, tabla por periodo, selector de periodos, alertas de suspensión y enlaces de acción a datos de pago.
  - `/desembolsos/mi-beca/datos-de-pago`: Registro inicial (HU-40), vista enmascarada, modificación en dos pasos con OTP e historial (HU-41).
  - `/desembolsos/becarios/[becarioId]/datos-de-pago`: Modificación con OTP e historial por `AdministradorFinanciero` con 2FA (HU-41 FA-4).

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `web-frontend`: Incorpora la arquitectura base del módulo Desembolsos, el flujo reutilizable de verificación OTP y las pantallas del becario y finanzas para HU-40, HU-41 y HU-49.

## Impact

- Archivos nuevos bajo `src/Web/src/features/desembolsos/`, `src/Web/src/app/(portal)/desembolsos/mi-beca/` y `src/Web/src/app/(portal)/desembolsos/becarios/[becarioId]/datos-de-pago/`.
- Ediciones mínimas en `src/Web/src/shared/auth/navegacionPorRol.ts` y `src/Web/src/shared/auth/GuardiaDeRuta.tsx`.
- Sin cambios en backend `.NET`, `docker-compose.yml`, `.env.example`, ni secretos.
