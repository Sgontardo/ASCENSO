# Tasks: HU-69 Consultar el reporte consolidado institucional

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-6/05-agregados-resumen.md` y `15-eventos-de-dominio.md` §3.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-67 y HU-68.

## 1. Proyección

- [ ] 1.1 Escribir las pruebas de los manejadores (postulaciones por estado, becarios activos, aportes, desembolsos; idempotencia) y verificar que fallan.
- [ ] 1.2 Implementar `ProyeccionInstitucional`. Verificar que pasan.

## 2. Consulta

- [ ] 2.1 Escribir las pruebas y verificar que fallan: CA-69.1 (12 programas), CA-69.2 (filtro por carrera), periodo anterior, agrupar por universidad, CA-69.4 (fecha de actualización), FA-2 (totales en cero).
- [ ] 2.2 Implementar `ConsultarConsolidadoInstitucional`. Verificar que pasan.

## 3. Exportación

- [ ] 3.1 Escribir las pruebas de exportación directa y en segundo plano (FA-1) y del registro `ReporteInstitucionalExportado`, y verificar que fallan.
- [ ] 3.2 Implementar `ExportacionDeReporte`, el trabajo de Hangfire y los formatos CSV y PDF. Verificar que pasan.

## 4. API y rendimiento

- [ ] 4.1 Endpoints con el permiso `VerConsolidadoInstitucional`; pruebas con Coordinador y Administrador financiero (CA-69.5, FA-3).
- [ ] 4.2 Prueba de carga de CA-69.3: consulta grande mientras se envían postulaciones.

## 5. Cierre

- [ ] 5.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 5.2 Ejecutar `openspec validate hu69-consultar-reporte-institucional --strict`.
