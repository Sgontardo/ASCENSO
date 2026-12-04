# Tasks: HU-32 Consultar el presupuesto y el cupo disponibles del programa

Referencias: `design.md` (decisiones 1 a 6) y `docs/ddd/area-3/06-agregado-programa-de-beca.md` (cálculos). Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/06`, `14` y `17` con `ComprometidoPor`, la vista de presupuesto y `PresupuestoDelProgramaActualizado`.

## 2. Dominio
- [x] 2.1 Escribir las pruebas CA-32.1, CA-32.2 y CA-32.3 y verificar que fallan.
- [x] 2.2 Implementar `ComprometidoPor` y el evento `PresupuestoDelProgramaActualizado` hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas y verificar que fallan: lista por rol (CA-32.5, FA-1, FA-2), detalle con aportes por donante, proyector (proyecta y publica) y autorización.
- [x] 3.2 Implementar consultas, puerto `IVistaDePresupuesto` y proyector hasta verde.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: la vista se proyecta con el programa recién registrado y tras una reserva; la carga inicial.
- [x] 4.2 Mapear la vista, crear la migración `Hu32VistaDePresupuesto` (con carga inicial) e implementar el adaptador.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan: lista por rol, detalle, 403 de otro Coordinador, CA-32.4 (outbox y vista tras una reserva).
- [x] 5.2 Implementar las rutas hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
