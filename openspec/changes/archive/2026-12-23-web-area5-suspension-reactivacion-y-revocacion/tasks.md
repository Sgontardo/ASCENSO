## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Crear `src/Web/src/features/seguimiento/__tests__/fuentes.test.ts` siguiendo patrón AAA (Arrange, Act, Assert) y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), cubriendo `/api/seguimiento/becas/{id}/suspender`, `/suspension/posponer-revision`, `/reactivar`, `/revocar/otp` y `/revocar` (verificando campo `codigoOtp`), `Authorization`, `X-Correlation-Id` y `cache: "no-store"`.
- [x] 1.2 Crear `src/Web/src/features/seguimiento/__tests__/cicloDeVida.test.tsx` (AAA, 3 segmentos) cubriendo HU-45 (suspensión con fecha o indefinida), HU-46 FA-4 (posposición con justificación), HU-47 (reactivación por `Proveedor` y `Constancia`), HU-48 (advertencia irreversible, motivo obligatorio, OTP `codigoOtp`, 403 conflicto de interés, 409 concurrencia), máquina de estados en UI y guardia 2FA para `Coordinador`, `Direccion` y `AdministradorFinanciero`.
- [x] 1.3 Actualizar `src/Web/src/shared/auth/__tests__/navegacionPorRol.test.ts` para la entrada `Gestión de becas` (`/seguimiento/becas`), sin alterar `/seguimiento` ni usar `Auditor`.
- [x] 1.4 Ejecutar `npm test` en `src/Web` y confirmar la fase roja esperada antes de implementar código de producción.

## 2. Arquitectura base de Seguimiento y navegación

- [x] 2.1 Crear `src/Web/src/features/seguimiento/configuracion.ts`, `tipos.ts`, `errores.ts`, `fuenteDeSeguimiento.ts`, `fuenteHttp.ts`, `fuenteSimulada.ts` y `useSeguimiento.tsx`.
- [x] 2.2 Crear `src/Web/src/features/seguimiento/components/InsigniaDeEstadoBeca.tsx` y asegurar la reutilización limpia de `ConfirmacionOtp` (promoviendo a `src/Web/src/shared/ui/ConfirmacionOtp.tsx` con re-export si existe en `features/desembolsos`).
- [x] 2.3 Actualizar `src/Web/src/shared/auth/navegacionPorRol.ts` agregando `gestion-de-becas` (`/seguimiento/becas`, roles `["Coordinador", "Direccion", "AdministradorFinanciero"]`).

## 3. Pantallas de gestión de becas y ciclo de vida

- [x] 3.1 Crear `components/ListaDeBecas.tsx` y `components/DetalleDeBecaSeguimiento.tsx` (con modales/formularios de Suspender, Posponer revisión, Reactivar y Revocar con OTP) usando tokens de `globals.css` y componentes de `src/shared/ui/`.
- [x] 3.2 Crear las rutas `src/Web/src/app/(portal)/seguimiento/becas/page.tsx` y `src/Web/src/app/(portal)/seguimiento/becas/[becaId]/page.tsx` con `<GuardiaDeRuta>` y `requiereSegundoFactor`.

## 4. Verificación, trazabilidad y cierre OpenSpec

- [x] 4.1 Verificar propagación de `X-Correlation-Id` en operaciones auditadas (`BecaSuspendida`, `FechaDeRevisionModificada`, `BecaReactivada`, `CodigoDeVerificacionEnviado`, `VerificacionFallida`, `BecaRevocada`) y ausencia de persistencia OTP en navegador.
- [x] 4.2 Ejecutar `npm test`, `npm run lint` y `npm run build` en `src/Web` y confirmar 0 errores.
- [x] 4.3 Validar `openspec validate web-area5-suspension-reactivacion-y-revocacion --strict`, sincronizar el delta en `openspec/specs/web-frontend/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar checkboxes `[x]`, archivar el change y ejecutar `openspec validate --specs`.
