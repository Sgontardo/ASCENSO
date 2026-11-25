# Tasks: HU-78 Gestionar el calendario académico

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/10-agregado-calendario-academico.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto de `Ascenso.Calendario`

- [ ] 1.1 Crear la solución con Dominio, Aplicación, Infraestructura, Api y sus pruebas, siguiendo `src/Evaluacion`.
- [ ] 1.2 Pruebas de arquitectura, esquema `calendario`, bitácora local y outbox.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `CodigoDePeriodo` y `RangoDeFechas` y verificar que fallan.
- [ ] 2.2 Escribir las pruebas de `CalendarioAcademico` y verificar que fallan:
  - CA-78.1: crear Futuro; CA-78.2: solapamiento; FA-1: código repetido y fechas invertidas;
  - CA-78.3: cambio según fecha con exactamente un Actual;
  - FA-2: activación anticipada con y sin justificación;
  - FA-3: editar Futuro, extender el Actual, no editar Anterior;
  - FA-4: eliminar solo Futuro.
- [ ] 2.3 Implementar el agregado. Verificar que pasan.

## 3. Aplicación e infraestructura

- [ ] 3.1 Casos de uso y puerto `IConsultaDeUsoDePeriodo`; prueba de CA-78.6.
- [ ] 3.2 Trabajos de Hangfire `CambiarPeriodoSegunFecha` y `VerificarPeriodoSiguiente` (FA-6).
- [ ] 3.3 Prueba de concurrencia: dos activaciones simultáneas no dejan dos Actuales.
- [ ] 3.4 Endpoints con el permiso `GestionarCalendario` y consulta pública de periodos (CA-78.5).
- [ ] 3.5 Contrato de `PeriodoActualCambiado` con las Áreas 1, 3, 5 y 6; prueba de CA-78.4 con el Área 5.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu78-gestionar-calendario-academico --strict`.
