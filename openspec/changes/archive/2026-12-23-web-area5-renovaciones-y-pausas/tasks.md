## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Ampliar `src/Web/src/features/seguimiento/__tests__/fuentes.test.ts` siguiendo patrón AAA y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), cubriendo endpoints de renovaciones (HU-56/57), solicitud tardía (HU-58 FA-1), pausas `FormData`/`DELETE` (HU-59) y evaluación/descarga binaria autenticada de justificante (HU-60).
- [x] 1.2 Crear `src/Web/src/features/seguimiento/__tests__/renovaciones.test.tsx` (AAA, 3 segmentos) cubriendo HU-56 (elegibilidad, ventana, solicitud válida, duplicada 409) y HU-57/HU-58 FA-1 (bandeja, `200`, `202 ReservaEnCurso`, `409 PresupuestoInsuficiente`, rechazo con motivo obligatorio, autorización tardía y guardia 2FA).
- [x] 1.3 Crear `src/Web/src/features/seguimiento/__tests__/pausas.test.tsx` (AAA, 3 segmentos) cubriendo HU-59 (límite de días, validación justificante PDF/JPEG/PNG ≤ 10 MiB, HTTP 413, retiro `DELETE`) y HU-60 (bandeja, `hayProgramados`, descarga autenticada sin token en URL, aprobación, rechazo con motivo y guardia 2FA).
- [x] 1.4 Actualizar `src/Web/src/shared/auth/__tests__/navegacionPorRol.test.ts` para `Renovaciones` (`/seguimiento/renovaciones`) y `Solicitudes de pausa` (`/seguimiento/pausas`).
- [x] 1.5 Ejecutar `npm test` en `src/Web` y confirmar la fase roja esperada antes de implementar código de producción.

## 2. Adaptadores, descarga segura y navegación

- [x] 2.1 Ampliar `tipos.ts`, `errores.ts`, `fuenteDeSeguimiento.ts`, `fuenteHttp.ts` y `fuenteSimulada.ts` en `src/Web/src/features/seguimiento/` para HU-56, HU-57, HU-58 FA-1, HU-59 y HU-60, incluyendo helper de descarga autenticada vía `Blob`.
- [x] 2.2 Actualizar `src/Web/src/shared/auth/navegacionPorRol.ts` agregando `renovaciones` (`/seguimiento/renovaciones`, rol `["Coordinador"]`) y `solicitudes-de-pausa` (`/seguimiento/pausas`, rol `["Coordinador"]`).

## 3. Pantallas de renovaciones y pausas

- [x] 3.1 Crear `components/MisRenovaciones.tsx` (HU-56), `components/BandejaDeRenovaciones.tsx` (HU-57, HU-58 FA-1), `components/MisPausas.tsx` (HU-59) y `components/BandejaDePausas.tsx` (HU-60) usando tokens de `globals.css` y componentes de `src/shared/ui/`.
- [x] 3.2 Crear las rutas `src/Web/src/app/(portal)/seguimiento/mi-beca/renovaciones/page.tsx`, `src/Web/src/app/(portal)/seguimiento/renovaciones/page.tsx`, `src/Web/src/app/(portal)/seguimiento/mi-beca/pausas/page.tsx` y `src/Web/src/app/(portal)/seguimiento/pausas/page.tsx` con sus respectivos `GuardiaDeRuta`.

## 4. Verificación, trazabilidad y cierre OpenSpec

- [x] 4.1 Verificar propagación de `X-Correlation-Id` en operaciones auditadas (`RenovacionSolicitada`, `RenovacionAprobada`, `RenovacionRechazada`, `SolicitudTardiaAutorizada`, `PausaSolicitada`, `SolicitudDePausaRetirada`, `PausaAprobada`, `PausaRechazada`) y ausencia de tokens en URLs de descarga.
- [x] 4.2 Ejecutar `npm test`, `npm run lint` y `npm run build` en `src/Web` y confirmar 0 errores.
- [x] 4.3 Validar `openspec validate web-area5-renovaciones-y-pausas --strict`, sincronizar el delta en `openspec/specs/web-frontend/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar checkboxes `[x]`, archivar el change y ejecutar `openspec validate --specs`.
