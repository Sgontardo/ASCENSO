# Tasks: HU-54 Evaluar el cumplimiento de las condiciones de permanencia

Referencias: `design.md` y `docs/ddd/area-5/07`, `08`, `09`, `10`, `13`. Pruebas antes que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `Consecuencia.MasSevera` y `CondicionDePermanencia` (mínimo, máximo, obligatorio, por tipo); implementar y verificar
- [x] 1.2 Escribir las pruebas de `EvaluadorDePermanencia`: CA-54.1, CA-54.2, CA-54.3, archivo y texto presentes o ausentes; implementar y verificar
- [x] 1.3 Escribir las pruebas de `SeguimientoAcademico.Evaluar`: cumple, llamado automático (CA-54.4), propuesta sin cambio de la beca (CA-54.5), discrepancia (FA-4), reevaluación con historial (FA-5); implementar y verificar

## 2. Aplicación

- [x] 2.1 Escribir las pruebas e implementar el manejador de `ReporteAcademicoRecibido` y de `ReporteAcademicoCertificadoPorUniversidad` (solo con reporte completo); verificar con NSubstitute
- [x] 2.2 Implementar las notificaciones al Becario (resultado, condición, siguiente paso) y al Coordinador (propuestas, discrepancia)
- [x] 2.3 Escribir las pruebas e implementar la consulta `ObtenerMiPermanencia` (CA-54.6; acceso a beca ajena denegado)

## 3. Infraestructura

- [x] 3.1 Crear la migración (`evaluaciones_permanencia`, historial, propuesta) y los mapeos; verificar con pruebas de integración (Testcontainers) que la evaluación y su bitácora se guardan en la misma transacción
- [x] 3.2 Extender `ConfiguracionDelProgramaHttp` con las condiciones de permanencia y sus consecuencias; verificar con servidor HTTP simulado
- [x] 3.3 Implementar el endpoint de la decisión 5 con autorización `Becario`; verificar de punta a punta CA-54.1 a CA-54.6

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate hu54-evaluacion-de-permanencia --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar el contrato autenticado de condiciones de permanencia y la reevaluación con el reporte vigente.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu54-evaluacion-de-permanencia`.
- `openspec archive hu54-evaluacion-de-permanencia`.
