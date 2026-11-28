# Tasks: HU-31 Actualizar el costo de matrícula de referencia por periodo

Referencias: `design.md` (decisiones 1 a 6) y `docs/ddd/area-3/08-agregado-universidad-aliada.md` (INV-UNI-04 a INV-UNI-06). Pruebas antes que el código (TDD). Todo sobre `src/Programas/Ascenso.Programas.*`.

## 1. Modelo documentado
- [x] 1.1 Actualizar `docs/ddd/area-3/08`, `14` y `17` con `RegistrarCostos`, `CorregirCosto`, las reglas RI-31.1 a RI-31.3, `IUsoDeCostosDeMatricula` y los eventos.

## 2. Dominio
- [x] 2.1 Escribir las pruebas y verificar que fallan:
  - CA-31.1 registrar 2027-1 con 2026-2 existente;
  - FA-2 monto inválido señalando la carrera;
  - costo ya registrado; todo o nada;
  - sin convenio Vigente; carrera retirada o ajena; carrera repetida en la solicitud;
  - FA-1 corregir con historial; CA-31.4 costo usado; sin justificación o al mismo monto; costo inexistente;
  - CA-31.2 `ObtenerCosto` por periodo;
  - `Version` sube.
- [x] 2.2 Implementar `RegistrarCostos`, `CorregirCosto`, `ObtenerCosto`, `CorreccionDeCosto`, los eventos y los errores hasta verde.

## 3. Aplicación
- [x] 3.1 Escribir las pruebas de los handlers con dobles y verificar que fallan: periodo inexistente, universidad inexistente, el uso consultado en `IUsoDeCostosDeMatricula`, historial y autorización.
- [x] 3.2 Implementar comandos, consulta, validadores y el puerto hasta verde.
- [x] 3.3 Escribir las pruebas de la bitácora y la traducción de integración de los dos eventos, y luego implementarlas.

## 4. Infraestructura
- [x] 4.1 Escribir las pruebas de integración y verificar que fallan: costos y correcciones persistidos, índice único de costo por carrera y periodo, y `IUsoDeCostosDeMatricula` sobre `usos_de_costos`.
- [x] 4.2 Mapear `CorreccionDeCosto` y `UsoDeCosto`, crear la migración `Hu31CostosDeMatricula` e implementar el lector de usos.

## 5. API
- [x] 5.1 Escribir las pruebas de API y verificar que fallan:
  - registrar → 201; FA-2 → 400 con la carrera; ya registrado → 422;
  - corregir → 204; usado → 409;
  - historial → 200;
  - Coordinador → 403 al registrar.
- [x] 5.2 Implementar las rutas en `UniversidadesAliadasController` y el mapeo de errores hasta verde.

## 6. Verificación
- [x] 6.1 Recorrer los escenarios del spec: cada uno con su prueba; todas las suites en verde y sin advertencias.
- [x] 6.2 Cobertura de Dominio y Aplicación de la HU ≥ 90 % de líneas y ramas.
- [x] 6.3 Revisión manual de la estructura del change.
