## 1. Pruebas primero (TDD — fase roja)

- [ ] 1.1 Ampliar `src/Web/src/features/seguimiento/__tests__/fuentes.test.ts` siguiendo patrón AAA y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), cubriendo `GET/POST/PUT` de reportes académicos con `FormData` (claves exactas de condiciones), `GET` de permanencia y endpoints de incumplimientos/consecuencias (verificando campo `codigo` para OTP).
- [ ] 1.2 Crear `src/Web/src/features/seguimiento/__tests__/reportesYPermanencia.test.tsx` (AAA, 3 segmentos) cubriendo HU-51 (condiciones dinámicas, precarga certificada, validación PDF/JPEG/PNG ≤ 10 MiB, acuse tardío, corrección PUT, errores 409/503) y HU-54 (resultado `Cumple`/`NoCumple`, condiciones incumplidas, `siguientePaso` y estado sin evaluación).
- [ ] 1.3 Crear `src/Web/src/features/seguimiento/__tests__/consecuencias.test.tsx` (AAA, 3 segmentos) cubriendo HU-55 (bandeja, confirmar/ajustar `LlamadoDeAtencion` o `Suspension`, OTP obligatorio con campo `codigo` para `Revocacion`, descartar con justificación obligatoria, guardia 2FA).
- [ ] 1.4 Actualizar `src/Web/src/shared/auth/__tests__/navegacionPorRol.test.ts` para la entrada `Incumplimientos` (`/seguimiento/incumplimientos`, rol `Coordinador`).
- [ ] 1.5 Ejecutar `npm test` en `src/Web` y confirmar la fase roja esperada antes de implementar código de producción.

## 2. Adaptadores multipart y navegación

- [ ] 2.1 Ampliar `tipos.ts`, `errores.ts`, `fuenteDeSeguimiento.ts`, `fuenteHttp.ts` y `fuenteSimulada.ts` en `src/Web/src/features/seguimiento/` para HU-51, HU-54 y HU-55.
- [ ] 2.2 Actualizar `src/Web/src/shared/auth/navegacionPorRol.ts` agregando `incumplimientos-permanencia` (`/seguimiento/incumplimientos`, rol `["Coordinador"]`).

## 3. Pantallas de reportes, permanencia e incumplimientos

- [ ] 3.1 Crear `components/ReporteAcademicoForm.tsx` (HU-51), `components/MiPermanencia.tsx` (HU-54) y `components/BandejaDeIncumplimientos.tsx` (HU-55) usando `ConfirmacionOtp`, tokens de `globals.css` y componentes de `src/shared/ui/`.
- [ ] 3.2 Crear las rutas `src/Web/src/app/(portal)/seguimiento/mi-beca/reportes/page.tsx`, `src/Web/src/app/(portal)/seguimiento/mi-beca/permanencia/page.tsx` y `src/Web/src/app/(portal)/seguimiento/incumplimientos/page.tsx` con sus respectivos `GuardiaDeRuta`.

## 4. Verificación, trazabilidad y cierre OpenSpec

- [ ] 4.1 Verificar propagación de `X-Correlation-Id` en operaciones auditadas (`ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ConsecuenciaConfirmada`, `ConsecuenciaAjustada`, `ConsecuenciaDescartada`) y validación de archivos en cliente.
- [ ] 4.2 Ejecutar `npm test`, `npm run lint` y `npm run build` en `src/Web` y confirmar 0 errores.
- [ ] 4.3 Validar `openspec validate web-area5-reportes-academicos-y-consecuencias --strict`, sincronizar el delta en `openspec/specs/web-frontend/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar checkboxes `[x]`, archivar el change y ejecutar `openspec validate --specs`.
