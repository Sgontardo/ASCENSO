# Tasks: HU-18 Registrar la evaluación de una postulación

Referencias:
- `design.md` (decisiones 1 a 7).
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md`, `08-agregado-evaluacion.md`, `11-value-objects.md`, `13-eventos-de-dominio.md` y `15-consistencia-y-concurrencia.md`.
- Reglas RD-63 a RD-70 en `16-trazabilidad-reglas.md`.
- Decisiones D-A2-01 a D-A2-10 de `18-decisiones-y-supuestos.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Todo se ejecuta sobre la solución `src/Evaluacion/Ascenso.Evaluacion.sln`.

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar el DDD del Área 2 y verificar que no queden contradicciones con `design.md`:
  - 02: Nota, Comentario, Borrador, Envío y Puntaje de evaluador;
  - 16: RD-63 a RD-70 y las filas CA-18.x;
  - 18: RD-63 a RD-70, `FOR UPDATE` de la evaluación, `FOR SHARE` adelantado (cierra la 48), reloj en microsegundos y `PoliticaDeVisibilidad` diferida;
  - correcciones de 08 (firmas), 11 (`NotaDeCriterio`, `Comentario`), 13 (`EvaluacionEnviada`) y 15 (doble envío y bloqueos).

## 2. Dominio: notas, puntaje y envío

- [x] 2.1 Escribir las pruebas de los Value Objects y verificar que fallan (rojo):
  - `Comentario`: vacío o solo espacios → `Comentario.Requerido`; se recorta;
  - `NotaDeCriterio.EstaCompleta`;
  - `Puntaje`: redondeo a 2 decimales con `AwayFromZero` y rango de 0 a 100.
- [x] 2.2 Escribir las pruebas de `Rubrica.VerificarNotas` y `CalcularPuntaje` y verificar que fallan:
  - CA-18.1: 8, 6 y 10 sobre 0–10 con pesos 40, 40 y 20 → 76,00;
  - un rango distinto de 0 (p. ej. 1–5) se normaliza;
  - CA-18.3: 12 en 0–10 → `PuntuacionFueraDeRango` con el criterio y el rango;
  - criterio ajeno → `CriterioDesconocido`;
  - FA-2: faltan una puntuación o un comentario con `exigirCompletas` → `NotasIncompletas` con los nombres;
  - sin `exigirCompletas`, las notas parciales son válidas (RD-64).
- [x] 2.3 Escribir las pruebas de `Evaluacion.GuardarBorrador` y `Enviar` y verificar que fallan:
  - FA-1: Asignada → En borrador con `BorradorGuardadoEn`, sin eventos (RD-65);
  - guardar otra vez reemplaza las notas;
  - CA-18.1: `Enviar` → Enviada, `Puntaje` 76,00, `EnviadaEn` y `EvaluacionEnviada` sin notas;
  - enviar desde Asignada (RD-66);
  - CA-18.2: un envío incompleto no cambia el estado ni el borrador;
  - CA-18.5 y FA-5: Enviada + guardar o enviar → `YaEnviada`;
  - FA-6: Anulada → `Anulada`;
  - RD-63: sin declaración → `DeclaracionPendiente`;
  - FA-4: periodo cerrado → `RevisionCerrada` con el mensaje de la HU;
  - RD-68: fecha límite vencida con el periodo abierto → se envía.
- [x] 2.4 Implementar `Comentario`, `NotaDeCriterio`, `Puntaje`, `Rubrica.VerificarNotas` y `CalcularPuntaje`, `Evaluacion.GuardarBorrador` y `Enviar` con sus propiedades, el evento `EvaluacionEnviada` y los errores nuevos. Ampliar `Restaurar` con las notas para las pruebas. Verificar que pasan las pruebas de 2.1 a 2.3 y todas las anteriores.

## 3. Aplicación: comandos, bloqueos y notas propias

- [x] 3.1 Definir los puertos y DTOs y verificar con `dotnet build`:
  - `IEvaluacionRepository.ObtenerParaModificar`;
  - `ICicloDeEvaluacionRepository.ObtenerConPeriodoBloqueado`;
  - `ILecturaDeEvaluaciones.NotasDe`;
  - `NotaSolicitada`, `NotasDeMiEvaluacionDto`, `EvaluacionEnviadaDto`, y `MiEvaluacion` en `ExpedienteParaEvaluarDto`.
- [x] 3.2 Mover `EvaluacionDelUsuario` a su archivo, con los métodos con bloqueo y el ciclo completo. Adaptar los handlers de la HU-17 y sus pruebas, y verificar que siguen verdes.
- [x] 3.3 Escribir con NSubstitute las pruebas de `GuardarBorradorDeEvaluacion` y `EnviarEvaluacion`, implementar los comandos, el validador y los handlers, y verificar que pasan. Deben cubrir:
  - FA-1 y CA-18.1 con la rúbrica y el periodo del ciclo;
  - el comentario en blanco se trata como ausente;
  - RD-56: evaluación ajena o inexistente → `Evaluacion.NoEncontrado`;
  - 400 por criterio repetido, más de 2 decimales, puntuación negativa y comentario de más de 2000 caracteres (RD-67);
  - los errores del agregado se propagan.
- [x] 3.4 Escribir las pruebas y ampliar `ObtenerExpedienteDeMiEvaluacion` con las notas propias, y verificar que pasan:
  - el borrador guardado se devuelve;
  - una Enviada devuelve su puntaje;
  - la lectura se pide solo con el evaluador del token (RD-69).

## 4. Infraestructura: persistencia, bloqueos y reloj

- [x] 4.1 Mapear `Notas` (`OwnsMany`, tabla `nota_de_criterio`), `Puntaje`, `EnviadaEn` y `BorradorGuardadoEn`. Crear la migración `Hu18RegistrarEvaluacion`, revisar sus valores por defecto y verificar que se aplica en `BaseDeDatosFixture`.
- [x] 4.2 Implementar `ObtenerParaModificar` (`FOR UPDATE`), `ObtenerConPeriodoBloqueado` (`FOR SHARE`) y `LecturaDeEvaluaciones.NotasDe`. Verificar con pruebas de Testcontainers:
  - las notas, el puntaje y las fechas se guardan y se recuperan, y un guardado nuevo reemplaza las notas;
  - con la evaluación tomada, otra conexión con `FOR UPDATE NOWAIT` falla con `55P03`;
  - con el ciclo tomado, otra conexión con `FOR UPDATE NOWAIT` falla y con `FOR SHARE NOWAIT` pasa;
  - `NotasDe` no devuelve las notas de otro evaluador.
- [x] 4.3 Recortar `RelojDelSistema.Ahora` a microsegundos. Verificar con una prueba que el valor no tiene fracción de microsegundo y que una fecha guardada y releída es idéntica.
- [x] 4.4 Verificar con pruebas de integración la bitácora (RN-03):
  - el envío deja `EvaluacionEnviada` con el actor Miembro del comité, el programa, la postulación y el puntaje, y sin notas ni comentarios en `datos`;
  - el borrador no deja filas;
  - un envío rechazado no deja nada.

## 5. API y autorización

- [x] 5.1 Agregar `PUT /{evaluacionId}/borrador` y `POST /{evaluacionId}/envio` a `MisEvaluacionesController`. Verificar con pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers):
  - FA-1: borrador → 200 y el expediente lo devuelve;
  - CA-18.1: envío → 200 con puntaje 76,00 y la bandeja la muestra Enviada;
  - CA-18.2 y FA-2 → 422 con los criterios y la evaluación sin cambios;
  - CA-18.3 y FA-3 → 422 con el rango, también en el borrador;
  - CA-18.5 → 422;
  - FA-4 → 422;
  - FA-6 → 422;
  - RD-63 → 422.
- [x] 5.2 Verificar con pruebas de API la concurrencia y la ceguera:
  - FA-5: dos `POST /envio` en paralelo → uno 200 y otro 422 `YaEnviada`, y un solo `EvaluacionEnviada`;
  - CA-18.6: dos evaluadores de la misma postulación envían en paralelo → los dos 200, con sus notas y puntajes;
  - CA-18.4: con una Enviada, el otro evaluador recorre la bandeja, el detalle y el expediente y no ve las notas, los comentarios ni el puntaje ajenos.
- [x] 5.3 Verificar con pruebas de API la autorización:
  - evaluación ajena → 404 sin cambios (RD-56);
  - sin 2FA → 403;
  - Coordinador → 403;
  - sin token → 401.
  
  Verificar también que `/swagger` lista los dos endpoints nuevos con su esquema de seguridad.

## 6. Verificación de la HU

- [ ] 6.1 Recorrer los escenarios de `specs/evaluacion/spec.md` y comprobar que cada uno (CA-18.1 a CA-18.6, FA-1 a FA-6 y RD-63 a RD-70) está cubierto por al menos una prueba. Verificar con `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` en verde.
- [ ] 6.2 Ejecutar `openspec validate hu18-registrar-evaluacion-postulacion --strict` y verificar que pasa.

## Workflow follow-up

- Revisar el código; el merge de `feature/hu18-registrar-evaluacion-postulacion` lo hace Sergio.
- Ejecutar `openspec archive hu18-registrar-evaluacion-postulacion --yes` en la rama, antes del merge.
