# Tasks: HU-36 Expirar la oferta no respondida

Referencias: `design.md` (decisiones 1 a 4) y `docs/ddd/area-3/09` (INV-OFE-04, INV-OFE-08). Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/09`, `14`, `15` y `17` con `Expirar`, el proceso y `OfertaExpirada`.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan: expira vencida (CA-36.1, CA-36.5), no expira en plazo, no expira respondida, no expira dos veces, `EstaVencida`.
- [x] 2.2 Implementar `Expirar`, `EstaVencida` y el evento hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas del servicio con dobles y verificar que fallan: expira y libera con actor Sistema, omite las respondidas, un conflicto de concurrencia no detiene a las demás, bitácora.
- [x] 3.2 Implementar `ExpiracionDeOfertas` y la bitácora hasta verde.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: expiración de extremo a extremo (comprometido baja), respuesta a tiempo no expira (CA-36.3), dos corridas liberan una vez (CA-36.4).
- [x] 4.2 Implementar la consulta de vencidas, el trabajo Hangfire y la traducción de integración.

## 5. Verificación
- [x] 5.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 5.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 5.3 Revisión manual de la estructura del change.
