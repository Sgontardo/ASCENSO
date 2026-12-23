## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Ampliar `src/Web/src/features/desembolsos/__tests__/fuentes.test.ts` siguiendo patrón AAA (Arrange, Act, Assert) y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), cubriendo endpoints de calendario (HU-42), programados y confirmación OTP (HU-43), falla/devolución/reprogramación/por resolver (HU-44), alertas de revisión (HU-46) y reportes financieros (HU-50).
- [x] 1.2 Crear `src/Web/src/features/desembolsos/__tests__/calendarioYConfirmacion.test.tsx` (AAA, 3 segmentos) cubriendo HU-42 (bandeja, propuesta, edición, tope excedido, sin datos de pago, agregar desembolso) y HU-43 (filtros, flujo OTP 2 pasos, pago parcial con checkbox explícito, beca no habilitada y fail-closed 503).
- [x] 1.3 Crear `src/Web/src/features/desembolsos/__tests__/resolucionYAlertas.test.tsx` (AAA, 3 segmentos) cubriendo HU-44 (falla con motivo obligatorio, devolución, bandeja por resolver, reprogramación en `Programado`/`Detenido`/`Cancelado`, sin volver atrás) y HU-46 (alertas del coordinador con 2FA, estado vacío y 403).
- [x] 1.4 Crear `src/Web/src/features/desembolsos/__tests__/reportesFinancieros.test.tsx` (AAA, 3 segmentos) cubriendo HU-50 (reporte síncrono sin datos personales, segundo plano 202 con polling y limpieza al desmontar, descarga CSV/PDF vía `/archivo`, estado `Sin datos` conservando filtros, vista ejecutiva de `Direccion` en `/desembolsos` sin llamadas 403).
- [x] 1.5 Actualizar `src/Web/src/shared/auth/__tests__/navegacionPorRol.test.ts` para las entradas `/desembolsos/reportes` y `/desembolsos/alertas-suspension`, manteniendo `/desembolsos` intacto.
- [x] 1.6 Ejecutar la prueba focalizada de la fuente antes de implementar el adaptador y confirmar la fase roja esperada.

## 2. Adaptadores, navegación y utilidades operativas

- [x] 2.1 Ampliar `src/Web/src/features/desembolsos/tipos.ts`, `configuracion.ts`, `errores.ts`, `fuenteDeDesembolsos.ts`, `fuenteHttp.ts` y `fuenteSimulada.ts` con los DTOs, catálogos de programas/periodos/donantes y endpoints de HU-42, HU-43, HU-44, HU-46 y HU-50.
- [x] 2.2 Actualizar `src/Web/src/shared/auth/navegacionPorRol.ts` agregando `Reportes financieros` (`/desembolsos/reportes`) y `Revisiones de suspensión` (`/desembolsos/alertas-suspension`).

## 3. Pantallas operativas, alertas y reportes

- [x] 3.1 Crear `components/BecasPorProgramar.tsx` (HU-42), `components/DesembolsosProgramados.tsx` (HU-43 + acciones falla/devolución) y `components/DesembolsosPorResolver.tsx` (HU-44) usando `ConfirmacionOtp`, `InsigniaDeEstado`, tokens de `globals.css` y componentes de `src/shared/ui/`.
- [x] 3.2 Crear `components/PanelDeDesembolsos.tsx` (hub `/desembolsos` diferenciando `AdministradorFinanciero` vs `Direccion`), `components/AlertasDeSuspension.tsx` (HU-46) y `components/ReportesFinancieros.tsx` (HU-50 con polling acotado y limpieza al desmontar).
- [x] 3.3 Reemplazar `src/Web/src/app/(portal)/desembolsos/page.tsx` y crear `src/Web/src/app/(portal)/desembolsos/reportes/page.tsx` y `src/Web/src/app/(portal)/desembolsos/alertas-suspension/page.tsx` con sus respectivos `GuardiaDeRuta`.

## 4. Verificación, trazabilidad y cierre OpenSpec

- [x] 4.1 Verificar propagación de `X-Correlation-Id` en operaciones auditadas (`CalendarioDeDesembolsosProgramado`, `DesembolsoProgramado`, `DesembolsoPagado`, `DesembolsoFallido`, `DesembolsoDevuelto`, `DesembolsoReprogramado`, `DesembolsoCancelado`, `ReporteFinancieroExportado`) y ausencia de datos personales individuales en HU-50.
- [x] 4.2 Ejecutar `npm test`, `npm run lint` y `npm run build` en `src/Web` y confirmar 0 errores.
- [x] 4.3 Validar `openspec validate web-area4-calendario-confirmacion-y-reporte --strict`, sincronizar el delta en `openspec/specs/web-frontend/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar checkboxes `[x]`, archivar el change y ejecutar `openspec validate --specs`.
