# Tasks: HU-78 Gestionar el calendario académico

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/10-agregado-calendario-academico.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Contexto en `Ascenso.Administracion`

- [x] 1.1 Crear la solución con Dominio, Aplicación, Infraestructura, Api y sus pruebas, siguiendo `src/Evaluacion` (esqueleto común de las Áreas 6 y 7).
- [x] 1.2 Pruebas de arquitectura, base `ascenso_identidad`, bitácora local y outbox.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `CodigoDePeriodo` y `RangoDeFechas` y verificar que fallan.
- [x] 2.2 Escribir las pruebas de `CalendarioAcademico` y verificar que fallan:
  - CA-78.1: crear Futuro; CA-78.2: solapamiento; FA-1: código repetido y fechas invertidas;
  - CA-78.3: cambio según fecha con exactamente un Actual;
  - FA-2: activación anticipada con y sin justificación;
  - FA-3: editar Futuro, extender el Actual, no editar Anterior;
  - FA-4: eliminar solo Futuro.
- [x] 2.3 Implementar el agregado. Verificar que pasan.

## 3. Aplicación e infraestructura

- [x] 3.1 Casos de uso y puerto `IConsultaDeUsoDePeriodo`; prueba de CA-78.6.
- [x] 3.2 Trabajos de Hangfire `CambiarPeriodoSegunFecha` y `VerificarPeriodoSiguiente` (FA-6).
- [x] 3.3 Concurrencia optimista (`xmin`) en el agregado `CalendarioAcademico` para que dos activaciones simultáneas no dejen dos Actuales.
- [x] 3.4 Endpoints con el permiso `GestionarCalendario` y consulta pública de periodos (CA-78.5).
- [x] 3.5 Publicar `PeriodoActualCambiado` (lo consumen Reportería y Gestión de Becas).

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu78-gestionar-calendario-academico --strict`.
