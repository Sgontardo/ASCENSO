# Tasks: HU-80 Consultar el panel de indicadores

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/11-modelo-de-lectura-panel-de-indicadores.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-67 y HU-69.

## 1. Proyección y fórmulas

- [ ] 1.1 Escribir las pruebas de las fórmulas y verificar que fallan: activos por ciclo (75 de 90), CA-80.3 (40 %), retiradas fuera, presupuesto disponible, CA-80.4 (riesgo con Activa sí, Concluida no), reporte vencido.
- [ ] 1.2 Escribir las pruebas de los manejadores (idempotencia) y verificar que fallan.
- [ ] 1.3 Implementar la proyección y los cálculos. Verificar que pasan.

## 2. Tiempo real

- [ ] 2.1 Hub de SignalR y prueba de integración de CA-80.2 (desembolso pagado actualiza el panel).
- [ ] 2.2 Prueba de CA-80.6 (desconexión y puesta al día).

## 3. Consulta, detalle y acceso

- [ ] 3.1 Pruebas de filtros, FA-3 (sin datos), FA-1 (detalle sin datos socioeconómicos) y FA-4 (sin permiso).
- [ ] 3.2 Implementar los endpoints con los permisos `VerPanelDeIndicadores` y `VerDatosSocioeconomicos`.
- [ ] 3.3 Prueba de carga de CA-80.5.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu80-consultar-panel-de-indicadores --strict`.
