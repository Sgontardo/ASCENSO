# Tasks: HU-38 Revisar el compromiso firmado

Referencias: `design.md` (decisiones 1 a 5) y `docs/ddd/area-3/10` (INV-COM-02, 03, 05, 06). Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/10`, `13`, `14` y `17` con `Aprobar`, `Rechazar`, `IConflictosDeInteres` y los eventos.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan: aprobar (estado, habilita desembolsos, revisión de la versión, evento), rechazar con motivo (evento con fecha límite), sin motivo, motivo largo, Pendiente o decidido no se revisa.
- [x] 2.2 Implementar hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas con dobles y verificar que fallan: aprobar y rechazar, inexistente, otro coordinador, conflicto, beca no Otorgada, bandeja (alcance y conflicto), autorización, bitácora.
- [x] 3.2 Implementar comandos, consulta y puerto hasta verde.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: réplica de conflictos por evento, revisión persistida.
- [x] 4.2 Implementar la réplica, el manejador, la migración `Hu38RevisionDelCompromiso` y la traducción.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan: CA-38.1/38.2 de extremo a extremo, CA-38.3, CA-38.4, CA-38.5, FA-3, conflicto y bandeja.
- [x] 5.2 Implementar las rutas hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
