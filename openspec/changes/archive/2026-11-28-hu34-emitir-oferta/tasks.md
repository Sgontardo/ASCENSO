# Tasks: HU-34 Emitir la oferta y la carta de otorgamiento

Referencias: `design.md` (decisiones 1 a 8) y `docs/ddd/area-3/09-agregado-oferta-de-beca.md` (INV-OFE-01, 02, 09). Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/09`, `13`, `14` y `17` con `Emitir`, los servicios, los eventos y la bandeja.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan: `Emitir` (estado, copia, fecha límite en Caracas, validaciones, evento); `ServicioDeNoDobleBeneficio` (reglas A y B, acumulación, sin becas); `CalculadoraDeMontoDeOferta` (total, parcial 50 % de 1.200 = 600, fijo, costo faltante).
- [x] 2.2 Implementar el agregado, los servicios, los eventos y los errores hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas del handler con dobles y verificar que fallan: emisión válida (CA-34.1), no seleccionada (CA-34.3/4), oferta repetida, doble beneficio (CA-34.5), costo faltante, reserva rechazada (CA-34.6), carta que falla (CA-34.7), Coordinador de otro programa, bandeja y bitácora.
- [x] 3.2 Implementar comando, consulta, puertos y manejadores de bitácora hasta verde.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: bandeja por eventos de integración, carta PDF guardada y legible (CA-34.2), índice único parcial, limpieza del contexto al revertir.
- [x] 4.2 Mapear `OfertaDeBeca` y la bandeja, manejadores de integración, generador PDF, lector de becas vigentes, migración `Hu34OfertasDeBeca`.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan: emisión múltiple (FA-6), CA-34.1 de extremo a extremo con la reserva, bandeja y 403.
- [x] 5.2 Implementar las rutas hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
