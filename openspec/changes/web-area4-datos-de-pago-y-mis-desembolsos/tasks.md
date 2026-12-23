## 1. Pruebas primero (TDD — fase roja)

- [ ] 1.1 Crear `src/Web/src/features/desembolsos/__tests__/fuentes.test.ts` siguiendo patrón AAA (Arrange, Act, Assert) y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), cubriendo rutas exactas `/api/desembolsos/*`, cabeceras `Authorization` y `X-Correlation-Id`, `cache: "no-store"` y traducción de errores `DatosDePago.*` y `Otp.*`.
- [ ] 1.2 Crear `src/Web/src/features/desembolsos/__tests__/datosDePago.test.tsx` (AAA, 3 segmentos) cubriendo HU-40 (registro válido enmascarado, formato inválido, confirmación de titular tercero, ocultación del alta cuando ya hay datos) y HU-41 (flujo OTP becario y finanzas, código incorrecto/vencido, 429/503, historial enmascarado, guardia 403 sin rol o sin 2FA, no persistencia del OTP en `localStorage`/`sessionStorage`).
- [ ] 1.3 Crear `src/Web/src/features/desembolsos/__tests__/misDesembolsos.test.tsx` (AAA, 3 segmentos) cubriendo HU-49 (KPIs, estados oficiales, selector de periodo, desembolso `Fallido`/`Devuelto` resaltado con enlace a datos de pago, alerta de beca `Suspendida` y estado sin calendario con acciones pendientes).
- [ ] 1.4 Actualizar `src/Web/src/shared/auth/__tests__/navegacionPorRol.test.ts` y `src/Web/src/shared/auth/__tests__/guardiaDeRuta.test.tsx` para la entrada `Mis desembolsos` (`/desembolsos/mi-beca`, rol `Becario`) sin afectar `Postulante`/`Coordinador` y la prop opcional `mensajeSinSegundoFactor`.
- [ ] 1.5 Ejecutar `npm test` en `src/Web` y confirmar la fase roja esperada antes de implementar código de producción.

## 2. Arquitectura base, navegación y componente OTP

- [ ] 2.1 Crear `src/Web/src/features/desembolsos/configuracion.ts`, `tipos.ts` y `errores.ts` con constantes de rutas `/api/desembolsos/*`, DTOs alineados a `Ascenso.Desembolsos.Api` y traductor de códigos de error.
- [ ] 2.2 Crear `src/Web/src/features/desembolsos/fuenteDeDesembolsos.ts`, `fuenteHttp.ts`, `fuenteSimulada.ts` y `useDesembolsos.tsx` (`ProveedorDeDesembolsos`, `useFuenteDeDesembolsos`, `useCarga`).
- [ ] 2.3 Crear `src/Web/src/features/desembolsos/components/InsigniaDeEstado.tsx` y `ConfirmacionOtp.tsx` usando tokens de `globals.css` y componentes de `src/shared/ui/` (`Modal`, `PasoAPaso`, `Campo`, `Alerta`, `Boton`, `Insignia`).
- [ ] 2.4 Actualizar `src/Web/src/shared/auth/navegacionPorRol.ts` (entrada `mis-desembolsos` para `Becario`, sin usar `Auditor`) y añadir la prop opcional `mensajeSinSegundoFactor` en `src/Web/src/shared/auth/GuardiaDeRuta.tsx` conservando el mensaje por defecto.

## 3. Pantallas HU-40, HU-41 y HU-49

- [ ] 3.1 Crear `src/Web/src/features/desembolsos/components/DatosDePagoDelBecario.tsx` (HU-40 + HU-41 Becario) y `ModificacionDatosDePagoFinanzas.tsx` (HU-41 FA-4), limpiando `numeroDeCuenta` y `codigo` OTP del estado React tras completar o cancelar.
- [ ] 3.2 Crear `src/Web/src/features/desembolsos/components/MisDesembolsos.tsx` (HU-49) con `TarjetaKpi`, `Tabla`, `Alerta`, `EstadoVacio` e `InsigniaDeEstado`.
- [ ] 3.3 Crear las rutas `src/Web/src/app/(portal)/desembolsos/mi-beca/page.tsx`, `src/Web/src/app/(portal)/desembolsos/mi-beca/datos-de-pago/page.tsx` y `src/Web/src/app/(portal)/desembolsos/becarios/[becarioId]/datos-de-pago/page.tsx` con sus respectivos `GuardiaDeRuta`.

## 4. Verificación, trazabilidad y cierre OpenSpec

- [ ] 4.1 Verificar que todas las operaciones auditables (`DatosDePagoRegistrados`, `CodigoDeVerificacionEnviado`, `VerificacionFallida`, `DatosDePagoModificados`) viajan con `X-Correlation-Id` hacia `Ascenso.Desembolsos.Api` y que nunca se muestra el número de cuenta completo tras el envío.
- [ ] 4.2 Ejecutar `npm test`, `npm run lint` y `npm run build` en `src/Web` y confirmar 0 errores.
- [ ] 4.3 Validar `openspec validate web-area4-datos-de-pago-y-mis-desembolsos --strict`, sincronizar el delta en `openspec/specs/web-frontend/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar checkboxes `[x]`, archivar el change y ejecutar `openspec validate --specs`.
