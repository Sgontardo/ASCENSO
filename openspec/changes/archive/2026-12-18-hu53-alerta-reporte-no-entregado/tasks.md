# Tasks: HU-53 Alertar el reporte académico no entregado

Referencias: `design.md` y `docs/ddd/area-5/07`, `10`, `11`, `12`. Pruebas antes que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de la entidad `ConsecuenciaPropuesta` (origen `ReporteNoEntregado`, estado `Pendiente`, sin cambio de la beca); implementar y verificar
- [x] 1.2 Escribir las pruebas del registro de aviso en `SeguimientoAcademico` (número de aviso, fin al llegar el reporte); implementar y verificar

## 2. Aplicación

- [x] 2.1 Definir en `IBecasQueries` la consulta de becas sin reporte con fecha límite vencida; verificar con `dotnet build`
- [x] 2.2 Escribir las pruebas e implementar el proceso diario: alerta (CA-53.1), con reporte no alerta (CA-53.2), repetición cada 7 días y propuesta al tercero (CA-53.3), pausa (CA-53.4), fin al llegar el reporte, reanudación sin duplicados; verificar con NSubstitute e `IReloj`
- [x] 2.3 Implementar el resumen al Coordinador (becarios, días de atraso, enlace) vía `INotificador`

## 3. Infraestructura

- [x] 3.1 Crear la migración (`avisos_de_reporte`, `consecuencias_propuestas`) y registrar el proceso diario en Hangfire; verificar con pruebas de integración la idempotencia por `(beca, periodo, día)` y la bitácora en la misma transacción

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate hu53-alerta-reporte-no-entregado --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar la producción de un aviso por vencimiento, su consumo por Comunicaciones y el cese de avisos al recibir el reporte.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu53-alerta-reporte-no-entregado`.
- `openspec archive hu53-alerta-reporte-no-entregado`.
