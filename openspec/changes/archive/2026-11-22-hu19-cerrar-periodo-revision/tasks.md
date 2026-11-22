# Tasks: HU-19 Cerrar el periodo de revisión del ciclo

Referencias:
- `design.md` (decisiones 1 a 7).
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md` y `15-consistencia-y-concurrencia.md`.
- Reglas RD-71 a RD-79 en `16-trazabilidad-reglas.md`.
- Decisiones D-A2-01 a D-A2-10 de `18-decisiones-y-supuestos.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Todo se ejecuta sobre la solución `src/Evaluacion/Ascenso.Evaluacion.sln`.

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar el DDD del Área 2 y verificar que no queden contradicciones con `design.md`:
  - 02: Avance de revisión, Cierre del periodo de revisión, Visibilidad cruzada, Sin evaluaciones asignadas y Alerta de vencimiento;
  - 07: firma de `CerrarPeriodoDeRevision` y `RegistrarVencimientoDeLaRevision`;
  - 11: `AvanceDeRevision`;
  - 12: `PoliticaDeVisibilidad`;
  - 13: `PeriodoDeRevisionCerrado` y `FechaLimiteDeRevisionVencida`;
  - 15: cierre y asignación con `FOR UPDATE`;
  - 16: RD-71 a RD-79 y las filas CA-19.x;
  - 18: RD-71 a RD-79 y decisiones; cierra la 48 y la 61.

## 2. Dominio: cierre, vencimiento y visibilidad

- [x] 2.1 Escribir las pruebas de `AvanceDeRevision` y de `CerrarPeriodoDeRevision` y verificar que fallan (rojo):
  - CA-19.1: todas con dos Enviadas → Cerrado con `FechaDeCierre` y `PeriodoDeRevisionCerrado`, con el coordinador y los evaluadores sin repetir;
  - con excepción de evaluador único, una Enviada alcanza;
  - una Anulada no impide el cierre;
  - CA-19.2 y FA-1: una En borrador → `Ciclo.EvaluacionesPendientes` con "Existen 1 evaluaciones pendientes de envío", la postulación y el evaluador, y el periodo sigue Abierto;
  - FA-2: Enviada + Anulada sin excepción → `Ciclo.PostulacionesBajoMinimo` con "Requiere reasignación";
  - RD-73: postulación sin evaluaciones → "Sin evaluaciones asignadas";
  - las pendientes se informan antes que los mínimos (RD-72);
  - RD-74: ya cerrado → `Ciclo.PeriodoDeRevisionCerrado`; no iniciado → `Ciclo.RevisionNoIniciada`;
  - un cierre rechazado no registra eventos.
- [x] 2.2 Escribir las pruebas de `RegistrarVencimientoDeLaRevision` y verificar que fallan:
  - FA-3: abierto, vencido y con 2 pendientes → `FechaLimiteDeRevisionVencida` con 2 y `VencimientoNotificadoEn`, y el periodo sigue Abierto;
  - RD-78: una segunda vez no registra nada;
  - sin pendientes, no vencido o cerrado → éxito sin evento.
- [x] 2.3 Escribir las pruebas de `PoliticaDeVisibilidad` y verificar que fallan:
  - abierto → `Evaluacion.RevisionAbierta`;
  - cerrado y propia Enviada → éxito;
  - cerrado y propia Anulada → `Evaluacion.PuntuacionesAccesoDenegado`;
  - el Coordinador ve puntuaciones solo con el periodo cerrado (CA-19.6).
- [x] 2.4 Implementar:
  - `AvanceDeRevision` y `AvanceDePostulacion`;
  - `CerrarPeriodoDeRevision` y `RegistrarVencimientoDeLaRevision` (con `VencimientoNotificadoEn`);
  - los eventos `PeriodoDeRevisionCerrado` y `FechaLimiteDeRevisionVencida`;
  - los errores nuevos de `CicloErrors` y `EvaluacionErrors`;
  - `PoliticaDeVisibilidad`.

  Eliminar `CerrarPeriodo` internal y adaptar sus usos en las pruebas. Verificar que pasan las pruebas de 2.1 a 2.3 y todas las anteriores.

## 3. Aplicación: avance, cierre, puntuaciones cruzadas y alerta

- [x] 3.1 Definir los puertos y DTOs y verificar con `dotnet build`:
  - `ICicloDeEvaluacionRepository.ObtenerParaModificar` y `ConRevisionVencidaSinAlerta`;
  - `ILecturaDeRevision.EvaluacionesDelCiclo` con `EvaluacionEnRevision`;
  - `AvanceDeRevisionDto`, `AvanceDePostulacionDto`, `EvaluacionDelComiteDto`, `PeriodoCerradoDto` y `PuntuacionesDelComiteDto`.
- [x] 3.2 Escribir con NSubstitute las pruebas de `CerrarPeriodoDeRevision`, implementar el comando, su validador y el handler, y verificar que pasan:
  - CA-19.1 con el catálogo, los conteos y los nombres del comité;
  - FA-1 y FA-2 propagados;
  - RD-71: las evaluaciones de postulaciones fuera del catálogo no cuentan;
  - RD-46: ciclo de otro programa → `Ciclo.NoEncontrado`;
  - sin ciclo de evaluación → `Ciclo.RevisionNoIniciada`;
  - el ciclo se toma con `ObtenerParaModificar` y el catálogo se consulta antes (RD-77).
- [x] 3.3 Escribir las pruebas e implementar `ObtenerAvanceDeRevision`, y verificar que pasan:
  - CA-19.6: abierto, con conteos por estado y evaluadores pendientes, sin `Evaluaciones`;
  - `PuedeCerrarse` coherente con el agregado;
  - `RequiereReasignacion` y `SinEvaluaciones`;
  - RD-76: cerrado → evaluaciones Enviadas con evaluador, notas con el nombre del criterio, comentarios y puntaje.
- [x] 3.4 Escribir las pruebas e implementar `ObtenerPuntuacionesDelComite`, y verificar que pasan:
  - CA-19.3: cerrado → las Enviadas de la postulación, con el nombre y `EsPropia`;
  - las Anuladas no aparecen;
  - abierto → `Evaluacion.RevisionAbierta`;
  - propia Anulada → `Evaluacion.PuntuacionesAccesoDenegado`;
  - ajena → `Evaluacion.NoEncontrado` (CA-19.4, RD-56).
- [x] 3.5 Escribir las pruebas e implementar `AlertarRevisionesVencidas`, y cambiar `AsignarEvaluadores` a `ObtenerParaModificar` (RD-77). Verificar que pasan:
  - FA-3: una alerta por ciclo vencido con pendientes;
  - sin pendientes, ninguna;
  - las pruebas de la HU-16 siguen verdes.

## 4. Infraestructura: persistencia, bloqueo, lectura y proceso programado

- [x] 4.1 Mapear `VencimientoNotificadoEn` y crear la migración `Hu19CierreDeRevision`. Revisar sus valores por defecto y verificar que se aplica en `BaseDeDatosFixture`.
- [x] 4.2 Implementar `ObtenerParaModificar` (`FOR UPDATE`), `ConRevisionVencidaSinAlerta` y `LecturaDeRevision`. Verificar con pruebas de Testcontainers:
  - con el ciclo tomado para modificar, otra conexión con `FOR SHARE NOWAIT` falla con `55P03`;
  - con el ciclo tomado por un evaluador (`FOR SHARE`), otra conexión con `FOR UPDATE NOWAIT` falla;
  - la consulta de vencidos excluye los cerrados, los no vencidos y los ya alertados;
  - la lectura devuelve los estados, los puntajes y las notas del ciclo.
- [x] 4.3 Implementar `TrabajoAlertarRevisionesVencidas` (`Cron.Hourly()`, Sistema) y registrarlo en `RegistroDeTrabajosRecurrentes`. Verificar con una prueba de integración que su ejecución registra `FechaLimiteDeRevisionVencida` con el actor Sistema.
- [x] 4.4 Verificar con pruebas de integración la bitácora (RN-03):
  - el cierre deja `PeriodoDeRevisionCerrado` con el actor Coordinador, el programa y los evaluadores;
  - un cierre rechazado no deja nada;
  - el cierre persiste el estado Cerrado y la fecha.

## 5. API y autorización

- [x] 5.1 Implementar `RevisionController` (`GET` y `POST /cierre`) y `GET /mis-evaluaciones/{evaluacionId}/puntuaciones-del-comite`. Verificar con pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers):
  - CA-19.6: avance abierto sin puntajes;
  - CA-19.2 y FA-1 → 422 con la cantidad, la postulación y el evaluador;
  - FA-2 → 422 y "Requiere reasignación" en el avance;
  - RD-73;
  - CA-19.1 → 200 y `PeriodoDeRevisionCerrado` con los evaluadores;
  - RD-74 → 422 al cerrar dos veces;
  - CA-19.5 → envío 422 y asignación 422 tras el cierre;
  - CA-19.3: cruzadas con nombre;
  - CA-19.4: ajena → 404, propia Anulada → 403;
  - RD-76: avance cerrado con puntajes;
  - FA-3: invocando el comando de alerta.
- [x] 5.2 Verificar con pruebas de API la concurrencia y la autorización:
  - cierre y envío de la única pendiente en paralelo → nunca queda cerrado con pendientes;
  - Coordinador de otro programa → 403;
  - Miembro del comité en el avance → 403;
  - sin 2FA → 403;
  - sin token → 401.

  Verificar también que `/swagger` lista los endpoints nuevos con su esquema de seguridad.

## 6. Verificación de la HU

- [x] 6.1 Recorrer los escenarios de `specs/evaluacion/spec.md` y comprobar que cada uno (CA-19.1 a CA-19.6, FA-1 a FA-3 y RD-71 a RD-79) está cubierto por al menos una prueba. Verificar con `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` en verde.
- [x] 6.2 Ejecutar `openspec validate hu19-cerrar-periodo-revision --strict` y verificar que pasa.
- [x] 6.3 Probar la API real con Keycloak y PostgreSQL locales (`recorrido_hu19.py`) y verificar:
  - avance sin puntajes, FA-1, FA-2 y el cierre;
  - visibilidad cruzada con nombre, 403 y 404;
  - el envío rechazado tras el cierre;
  - la alerta y la bitácora.

## Workflow follow-up

- Traer `origin/develop` a la rama (DDD del Área 3) antes del PR; el merge y el PR los hace Sergio.
- Ejecutar `openspec archive hu19-cerrar-periodo-revision --yes` en la rama, antes del merge.
