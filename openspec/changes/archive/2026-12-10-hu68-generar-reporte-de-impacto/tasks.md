# Tasks: HU-68 Generar y compartir el reporte de impacto para un donante

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-6/10-agregado-reporte-de-impacto.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de la HU-67.

## 1. Proyecciones

- [x] 1.1 Escribir las pruebas de los manejadores de eventos (idempotencia por id de evento) y verificar que fallan.
- [x] 1.2 Implementar las proyecciones de lectura (tablas `*_proyectado` en la base del servicio) y los manejadores. Verificar que pasan.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `ReporteDeImpacto` y verificar que fallan:
  - CA-68.1: 30 becarios en 2 programas, distribución, promedio y ejecución;
  - CA-68.2: sin campos sensibles;
  - CA-68.3: 4 consentimientos de 30;
  - CA-68.4: carrera con 2 becarios en "Otras"; umbral configurable;
  - FA-2: sin consentimientos; FA-3: sin datos.
- [x] 2.2 Implementar el agregado y la agrupación. Verificar que pasan.

## 3. Aplicación e infraestructura

- [x] 3.1 Casos de uso `GenerarReporteDeImpacto`, `EnviarReporteDeImpacto` y `ProgramarReporteDeImpacto`; pruebas de CA-68.5 y FA-4.
- [x] 3.2 Adaptadores de PDF y notificador (Comunicaciones); manejador de `PeriodoActualCambiado` (FA-5). El PDF se guarda en la base del servicio.
- [x] 3.3 Prueba de rendimiento de CA-68.6.
- [x] 3.4 Endpoints con el permiso `GenerarReporteDeImpacto`; prueba con un Coordinador sin permiso.

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu68-generar-reporte-de-impacto --strict`.
