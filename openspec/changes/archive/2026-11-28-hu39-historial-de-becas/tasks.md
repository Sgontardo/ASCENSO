# Tasks: HU-39 Consultar el historial de becas

Referencias: `design.md` (decisiones 1 a 7) y `docs/ddd/area-3/13` y `15`. Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/13`, `15` y `17` con el modelo de lectura, la política de visibilidad y los eventos consumidos.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan: `PoliticaDeVisibilidadDelHistorial` (roles y programas propios) y `EstadosDeBeca.EsVigente`.
- [x] 2.2 Implementar hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas con dobles y verificar que fallan: consulta por persona con beca vigente (CA-39.1, CA-39.3), por programa y periodo (CA-39.2), alcance del Coordinador (CA-39.4), sin resultados, validador, autorización (CA-39.5), proyector de los eventos propios.
- [x] 3.2 Implementar consulta, puerto y proyector hasta verde.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: proyección por eventos de las Áreas 1, 4 y 5, total desembolsado con devolución, receptor con varios manejadores, becas vigentes del historial.
- [x] 4.2 Implementar tablas, adaptador, manejadores, receptor y migración `Hu39HistorialDeBecas`.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan: CA-39.1 a CA-39.5 de extremo a extremo.
- [x] 5.2 Implementar la ruta y la política hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
