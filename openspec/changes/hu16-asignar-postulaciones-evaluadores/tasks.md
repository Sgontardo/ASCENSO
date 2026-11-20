# Tasks: HU-16 Asignar postulaciones a evaluadores

Referencias:
- `design.md` (decisiones 1 a 8).
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md`, `08-agregado-evaluacion.md` y `12-servicios-fabricas-y-repositorios.md`.
- Reglas RD-47 a RD-55 en `16-trazabilidad-reglas.md`.
- Las decisiones transversales D-A2-01 a D-A2-10 de `18-decisiones-y-supuestos.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Todo se ejecuta sobre la solución `src/Evaluacion/Ascenso.Evaluacion.sln`.

## 1. Dominio: periodo de revisión y excepción en `CicloDeEvaluacion`

- [x] 1.1 Escribir las pruebas de los Value Objects nuevos y verificar que fallan (rojo):
  - `FechaLimite.Crear`: igual o anterior a `ahora` → `Ciclo.FechaLimiteNoFutura`; posterior → éxito;
  - `Justificacion.Crear`: null, "" y "   " → `Justificacion.Requerida` (error genérico, porque la reusan las HU-22 y HU-23; `ServicioDeAsignacion` lo traduce a `Asignacion.JustificacionRequerida`); " Comité reducido " → éxito, guardada recortada;
  - `PeriodoDeRevision`: `NoIniciado()` no está abierto; `Abrir(fecha)` queda abierto con esa fecha; `Cerrar(fecha)` (interno hasta la HU-19) queda cerrado;
  - igualdad del id tipado `PostulanteId`.
- [x] 1.2 Implementar `PostulanteId` (en `Comun/Identificadores.cs`), `Justificacion` (en `Comun`), `FechaLimite`, `EstadoPeriodo`, `PeriodoDeRevision` y `ExcepcionDeEvaluadorUnico` (en `Ciclos`), y los errores nuevos de `CicloErrors` y `AsignacionErrors`. Verificar que las pruebas de 1.1 pasan.
- [x] 1.3 Escribir las pruebas de `RegistrarAsignacion(FechaLimite?, ahora)` y verificar que fallan:
  - CA-16.5: Vigente con fecha → Congelada, `RubricaCongelada` y periodo Abierto con la fecha;
  - primera asignación sin fecha → `Ciclo.FechaLimiteRequerida`, rúbrica Vigente y periodo NoIniciado;
  - Borrador → `Ciclo.RubricaNoVigente` (RD-41, FA-5);
  - segunda asignación con otra fecha → éxito sin evento y la fecha no cambia (RD-47);
  - periodo Cerrado → `Ciclo.PeriodoDeRevisionCerrado` (RD-55), preparado con un helper de prueba interno.

  Adaptar `CongelarRubricaTests` de la HU-15 a la firma nueva.
- [x] 1.4 Escribir las pruebas de `AutorizarEvaluadorUnico` y `MinimoDeEvaluacionesPara` y verificar que fallan:
  - sin excepción → mínimo 2;
  - al autorizar → `ExcepcionDeEvaluadorUnicoAutorizada` con `CicloId`, `ProgramaId`, postulación, justificación y coordinador, y mínimo 1;
  - una segunda autorización de la misma postulación → éxito sin evento ni duplicado (RD-53);
  - otra postulación del ciclo sigue con mínimo 2.
- [x] 1.5 Ampliar `CicloDeEvaluacion` con `Periodo`, `Excepciones`, `RegistrarAsignacion` (decisión 1), `AutorizarEvaluadorUnico`, `MinimoDeEvaluacionesPara`, `EsPrimeraAsignacion` y `RevisionAbierta`, y el evento `ExcepcionDeEvaluadorUnicoAutorizada`. Verificar que pasan las pruebas de 1.3 y 1.4 y todas las de la HU-15.

## 2. Dominio: `Evaluacion.Asignar` y `ServicioDeAsignacion`

- [x] 2.1 Escribir las pruebas de `Evaluacion.Asignar` y verificar que fallan:
  - nace Asignada, válida, con `PostulanteId` y `AsignadaEn`;
  - registra `EvaluadorAsignado` con evaluación, programa, ciclo, postulación, evaluador y fecha límite.

  Implementar la fábrica, el evento y las propiedades nuevas, y ampliar `Restaurar` con `PostulanteId` y `MotivoDeAnulacion?`. Verificar que pasan las pruebas nuevas y las de la HU-14.
- [x] 2.2 Escribir las pruebas de `ServicioDeAsignacion.EvaluadoresDisponibles` y verificar que fallan:
  - CA-16.4: excluye al miembro con conflicto;
  - excluye a los inactivos;
  - excluye a quien ya tuvo una evaluación de la postulación, aunque esté Anulada (RD-50);
  - FA-4: todos con conflicto o asignados → lista vacía.
- [x] 2.3 Escribir las pruebas de `ServicioDeAsignacion.Asignar` y verificar que fallan:
  - CA-16.1: dos evaluadores sin conflicto → dos evaluaciones con `EvaluadorAsignado`;
  - CA-16.2: un evaluador sin justificación → `Asignacion.JustificacionRequerida` y ninguna evaluación;
  - CA-16.3: un evaluador con justificación → una evaluación más `ExcepcionDeEvaluadorUnicoAutorizada` en el ciclo;
  - FA-2: justificación "   " → rechazo;
  - una válida existente más un evaluador nuevo → sin justificación;
  - Anuladas que no cuentan (RD-07);
  - FA-6: un evaluador repetido en la selección o ya asignado se omite;
  - evaluador ya asignado sin otro elegido → se omite y se valida el mínimo con las existentes: con una sola válida pide justificación; con el mínimo cubierto, éxito sin evaluaciones nuevas;
  - todos omitidos y la postulación sin válidas → `Asignacion.SinEvaluadores`;
  - lista vacía → `Asignacion.SinEvaluadores`;
  - evaluador inactivo, que no es miembro o que tiene conflicto → `Asignacion.EvaluadorNoDisponible` (RD-51);
  - excepción ya autorizada → no se pide justificación (RD-53);
  - justificación con dos evaluadores → sin excepción;
  - ciclo con el periodo sin abrir → `Ciclo.RubricaNoVigente`.
- [x] 2.4 Implementar `ServicioDeAsignacion` y `SolicitudDeAsignacion` en `Domain/Evaluaciones`, siguiendo el orden de reglas de la decisión 3. Verificar que pasan las pruebas de 2.2 y 2.3 y las de arquitectura (el dominio sigue sin dependencias externas).

## 3. Aplicación: comando `AsignarEvaluadores` y consultas

- [x] 3.1 Definir los puertos y DTOs y verificar con `dotnet build`:
  - `ICatalogoDePostulaciones` con `PostulacionEnEvaluacion`;
  - métodos nuevos de `IEvaluacionRepository`: `ObtenerDeLasPostulaciones`, `MiembrosConConflictoCon` y `Agregar`;
  - `ILecturaDeAsignaciones`, con los conteos por postulación y las excepciones del ciclo;
  - los DTOs `AsignacionRealizadaDto`, `EvaluacionAsignadaDto`, `BandejaDeAsignacionDto`, `PostulacionEnBandejaDto` y `EvaluadoresDisponiblesDto`.
- [x] 3.2 Escribir con NSubstitute las pruebas de `AsignarEvaluadoresHandler` y verificar que fallan:
  - CA-16.1: agrega dos evaluaciones y devuelve la fecha límite;
  - CA-16.5: la primera asignación congela y abre el periodo con la fecha del comando;
  - asignación posterior que ignora la fecha;
  - ciclo de otro programa → `Ciclo.NoEncontrado` (RD-46);
  - ciclo sin `CicloDeEvaluacion` → `Ciclo.RubricaNoVigente` (FA-5);
  - postulación que no está En evaluación → `Asignacion.PostulacionNoEnEvaluacion` (RD-48);
  - lote con una postulación inválida → error que la nombra y ningún `Agregar` (RD-49);
  - conflictos leídos por postulante y ciclo (RD-52).
- [x] 3.3 Implementar el comando `AsignarEvaluadores` (`IComando`, `IRequiereProgramaACargo`), su validador y el handler (decisión 4).
  - El validador rechaza ids vacíos, la lista vacía, postulaciones repetidas en el lote y justificaciones de más de 1000 caracteres → `Validacion.Datos`.
  - Verificar que pasan las pruebas de 3.2 y las del validador.
- [x] 3.4 Escribir las pruebas e implementar la consulta `ObtenerBandejaDeAsignacion` y verificar que pasan:
  - conteos de válidas y Anuladas;
  - mínimo 1 con excepción;
  - CA-16.6: una Anulada y una válida → `RequiereReasignacion`;
  - una Anulada y dos válidas → no la requiere (RD-54);
  - "Requiere reasignación" primero en el orden;
  - estado de la rúbrica y fecha límite;
  - RD-46.
- [x] 3.5 Escribir las pruebas e implementar la consulta `ObtenerEvaluadoresDisponibles` (con el nombre y el tipo del miembro, el mensaje de FA-4 si la lista queda vacía, y postulación ajena al ciclo → `Asignacion.PostulacionNoEnEvaluacion`) y verificar que pasan.

## 4. Infraestructura: persistencia, lectura y catálogo de postulaciones

- [x] 4.1 Mapear en `EvaluacionDbContext`:
  - `PeriodoDeRevision` en `ciclo_de_evaluacion`;
  - `excepcion_evaluador_unico` owned 1:N;
  - `postulante_id` y `asignada_en` en `evaluacion`;
  - el índice único (`postulacion_id`, `evaluador_id`) y el índice (`ciclo_id`, `postulante_id`);
  - el conversor de `PostulanteId`.

  Crear la migración `Hu16AsignacionDeEvaluadores` y verificar que se aplica en `BaseDeDatosFixture`.
- [x] 4.2 Implementar `ObtenerDeLasPostulaciones`, `MiembrosConConflictoCon` y `Agregar` en `EvaluacionRepository`, y `LecturaDeAsignaciones`. Ajustar `LecturaDeEvaluaciones.QueRequierenReasignacion` según RD-54. Verificar con pruebas de Testcontainers:
  - guarda y recupera el ciclo con su periodo y sus excepciones;
  - los conflictos solo cuentan las Anuladas por `Conflicto` del postulante en el mismo ciclo;
  - los conteos de la bandeja son correctos;
  - la alerta de la HU-14 desaparece al reasignar.
- [x] 4.3 Traducir en `UnidadDeTrabajo` la violación única de PostgreSQL (`23505`) a `ConflictoDeConcurrenciaException`. Verificar con una prueba de integración que dos asignaciones simultáneas del mismo par terminan en una evaluación y un `Concurrencia.Conflicto`.
- [x] 4.4 Verificar con una prueba de integración la bitácora y el outbox de la asignación:
  - una asignación deja `EvaluadorAsignado` en `bitacora`, con actor, `programa_id`, postulación, evaluador y fecha límite, y en `outbox`;
  - CA-16.3: la excepción deja `ExcepcionDeEvaluadorUnicoAutorizada` con la justificación;
  - una asignación rechazada no deja ninguna fila.
- [x] 4.5 Implementar `CatalogoDePostulacionesHttp` (`AREA1_POSTULACIONES_URL`, `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion`) y `CatalogoDePostulacionesSimulado` (`CatalogoDePostulaciones:UsarSimulado` y postulaciones desde la configuración), y registrarlos en `DependencyInjection`. Sin URL ni simulado, el servicio no arranca. Verificar con una prueba con un servidor HTTP simulado que se traduce la respuesta y se descartan las postulaciones de otro ciclo.

## 5. API y autorización

- [x] 5.1 Implementar `AsignacionController` (`GET`, `GET /postulaciones/{id}/evaluadores-disponibles` y `POST`) con la política `CoordinadorDelPrograma`. En `Program.cs`, rechazar `CatalogoDePostulaciones:UsarSimulado` fuera de `Development`, y registrar el catálogo simulado en `ApiDePrueba`. Verificar con pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers):
  - CA-16.1 de punta a punta (`POST` → 200 con dos evaluaciones; `GET` las cuenta);
  - CA-16.2 → 422 con "Debe justificar la excepción de evaluador único";
  - CA-16.3 → 200;
  - CA-16.4: el miembro con conflicto no aparece en evaluadores disponibles y, enviado directo, da 422;
  - CA-16.5: la rúbrica queda Congelada (`GET /rubrica`);
  - CA-16.6 en la bandeja;
  - primera asignación sin fecha → 422;
  - ciclo de otro programa → 404.
- [x] 5.2 Verificar con pruebas de API la autorización: Coordinador de otro programa, Miembro del comité y sesión sin 2FA → 403, sin crear evaluaciones.
- [x] 5.3 Agregar `AREA1_POSTULACIONES_URL` sin valor a `.env.example` y el catálogo simulado a `appsettings.Development.json`. Verificar que `/swagger` lista los tres endpoints de asignación con su esquema de seguridad.

## 6. Verificación de la HU

- [ ] 6.1 Recorrer los escenarios de `specs/evaluacion/spec.md` y comprobar que cada uno (CA-16.1 a CA-16.6, FA-1 a FA-6, RD-47 a RD-55, bitácora y requisitos MODIFIED) está cubierto por al menos una prueba. Verificar con `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` en verde.
- [ ] 6.2 Ejecutar `openspec validate hu16-asignar-postulaciones-evaluadores --strict` y verificar que pasa.

## Workflow follow-up

- Revisar el código; el merge de `feature/hu16-asignar-postulaciones-evaluadores` lo hace Sergio.
- Ejecutar `openspec archive hu16-asignar-postulaciones-evaluadores --yes` en la rama, antes del merge, para fusionar los requisitos en `openspec/specs/evaluacion/spec.md`.
