# Tasks: HU-17 Declarar conflicto de interés antes de evaluar

Referencias:
- `design.md` (decisiones 1 a 7).
- `docs/ddd/area-2/08-agregado-evaluacion.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md` y `13-eventos-de-dominio.md`.
- Reglas RD-56 a RD-62 en `16-trazabilidad-reglas.md`.
- Decisiones D-A2-01 a D-A2-10 de `18-decisiones-y-supuestos.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Todo se ejecuta sobre la solución `src/Evaluacion/Ascenso.Evaluacion.sln`.

## 1. Dominio: declaración de conflicto en `Evaluacion`

- [x] 1.1 Escribir las pruebas de `DeclaracionDeConflicto` y de `DeclararSinConflicto`, y verificar que fallan (rojo):
  - `SinConflicto` y `ConConflicto` con sus datos;
  - CA-17.1: una evaluación Asignada sin declaración no puede ver el expediente;
  - CA-17.2: Asignada + `DeclararSinConflicto` → puede verlo y registra `DeclaracionSinConflictoRegistrada` con evaluación, programa, ciclo, postulación, evaluador y fecha;
  - RD-57: una segunda declaración conserva la fecha y no registra otro evento;
  - Anulada → `Evaluacion.Anulada`;
  - FA-5: periodo cerrado → `Evaluacion.RevisionCerrada`, sin cambios;
  - RD-62: periodo abierto con la fecha límite vencida → se registra.
- [x] 1.2 Escribir las pruebas de `DeclararConflicto` y verificar que fallan:
  - CA-17.3: Asignada + parentesco → Anulada con motivo `Conflicto`, `AnuladaEn`, sin acceso al expediente, y los eventos `ConflictoDeInteresDeclarado` (con causa, explicación y postulante) y `EvaluacionAnulada` (motivo `Conflicto`, sin la explicación, RD-61);
  - FA-2: desde En borrador con declaración sin conflicto → Anulada;
  - CA-17.4: desde Enviada → Anulada y `EsValida` = false;
  - RD-58: Anulada (por conflicto o desactivación) → `Evaluacion.Anulada` sin eventos;
  - FA-5: periodo cerrado → `Evaluacion.RevisionCerrada`.
- [x] 1.3 Implementar `CausaDeConflicto`, `DeclaracionDeConflicto`, los métodos `DeclararSinConflicto` y `DeclararConflicto`, `PuedeVerExpediente`, los eventos `DeclaracionSinConflictoRegistrada` y `ConflictoDeInteresDeclarado`, y los errores nuevos de `EvaluacionErrors`. Ampliar `Restaurar` con la declaración opcional para las pruebas. Verificar que pasan las pruebas de 1.1 y 1.2 y todas las anteriores.

## 2. Aplicación: comandos, consultas y alcance del evaluador

- [x] 2.1 Definir los puertos y DTOs y verificar con `dotnet build`:
  - `IConsultaDeExpediente` con `ExpedienteDeEvaluacion`, `DatoDelExpediente` y `DocumentoDelExpediente`;
  - `Universidad` y `Carrera` en `PostulacionEnEvaluacion`, adaptando sus usos y las pruebas de la HU-16;
  - `IEvaluacionRepository.ObtenerPorId`;
  - `ILecturaDeEvaluaciones.DelEvaluador`;
  - `MiEvaluacionDto` y `ExpedienteParaEvaluarDto`.
- [x] 2.2 Escribir con NSubstitute las pruebas de los handlers `DeclararSinConflicto` y `DeclararConflictoDeInteres`, implementar los comandos, sus validadores y los handlers, y verificar que pasan. Deben cubrir:
  - CA-17.2 y CA-17.3 con el periodo del ciclo;
  - RD-56: evaluación inexistente o de otro evaluador → `Evaluacion.NoEncontrado` sin cambios;
  - FA-3 y RD-59: explicación vacía → `Evaluacion.ExplicacionRequerida`;
  - causa inválida → `Validacion.Datos`;
  - FA-5: periodo cerrado.
- [x] 2.3 Escribir las pruebas e implementar `ObtenerMiBandeja` y `ObtenerMiEvaluacion`, y verificar que pasan:
  - RD-60: solo las no Anuladas del evaluador, de varios programas;
  - nombre, universidad y carrera desde el catálogo;
  - estado de la declaración y fecha límite;
  - RD-56.
- [x] 2.4 Escribir las pruebas e implementar `ObtenerExpedienteDeMiEvaluacion` y verificar que pasan:
  - CA-17.1: sin declaración → `Evaluacion.DeclaracionPendiente`;
  - CA-17.2: con declaración sin conflicto → expediente y rúbrica del ciclo;
  - Anulada por conflicto → `Evaluacion.Anulada`;
  - de otro evaluador → `Evaluacion.NoEncontrado`.

## 3. Infraestructura: persistencia, lectura y adaptadores

- [x] 3.1 Mapear `DeclaracionDeConflicto` como owned nullable en `evaluacion` (la bandeja reutiliza el índice de la HU-14 que empieza por `evaluador_id`). Crear la migración `Hu17DeclaracionDeConflicto`, revisar sus valores por defecto y verificar que se aplica en `BaseDeDatosFixture`.
- [x] 3.2 Implementar `EvaluacionRepository.ObtenerPorId` y `LecturaDeEvaluaciones.DelEvaluador`. Verificar con pruebas de Testcontainers:
  - la declaración, con y sin conflicto, se guarda y se recupera;
  - la bandeja excluye las Anuladas y las de otros evaluadores;
  - CA-17.5: tras una declaración de conflicto persistida, `MiembrosConConflictoCon` devuelve al miembro.
- [x] 3.3 Verificar con pruebas de integración la bitácora:
  - CA-17.2: `DeclaracionSinConflictoRegistrada` con el actor Miembro del comité, el programa y la postulación;
  - el conflicto deja `ConflictoDeInteresDeclarado` con la causa y la explicación, y `EvaluacionAnulada` sin la explicación (RD-61);
  - una declaración rechazada no deja nada;
  - CA-17.6: un `UPDATE` o `DELETE` sobre la fila de la declaración es rechazado.
- [x] 3.4 Implementar `ConsultaDeExpedienteHttp` (`AREA1_EXPEDIENTES_URL`, 404 → null) y `ConsultaDeExpedienteSimulada` (`ConsultaDeExpediente:UsarSimulada`), y agregar la universidad y la carrera en los adaptadores del catálogo de postulaciones. Registrarlos en `DependencyInjection`: sin URL ni simulado, el servicio no arranca. Verificar con pruebas con un servidor HTTP simulado.

## 4. API y autorización

- [x] 4.1 Agregar la política `EvaluadorDelComite` (rol `MiembroDelComite` + 2FA) y el rol del Miembro del comité en `ContextoDeUsuarioMiddleware`. Implementar `MisEvaluacionesController` con los cinco endpoints. En `Program.cs`, rechazar la consulta de expedientes simulada fuera de `Development`, y registrar el simulado en `ApiDePrueba`. Verificar con pruebas de API (`WebApplicationFactory` + PostgreSQL en Testcontainers):
  - CA-17.1: bandeja y detalle sin expediente → `GET /expediente` 422;
  - CA-17.2: sin conflicto → 200 y el expediente con la rúbrica;
  - CA-17.3: con conflicto → 200, sale de la bandeja y el Coordinador ve "Requiere reasignación";
  - CA-17.4: Enviada → Anulada y la bandeja del Coordinador no la cuenta como válida;
  - CA-17.5 de punta a punta: tras declarar conflicto, el miembro no aparece en los evaluadores disponibles para otra postulación del postulante;
  - FA-3 → 422;
  - FA-5 → 422.
- [x] 4.2 Verificar con pruebas de API la autorización:
  - evaluación de otro evaluador → 404 sin cambios (RD-56);
  - sin 2FA → 403;
  - Coordinador → 403 en `/mis-evaluaciones`;
  - sin token → 401.
- [x] 4.3 Agregar `AREA1_EXPEDIENTES_URL` sin valor a `.env.example`, y la consulta de expedientes simulada, la universidad y la carrera a `appsettings.Development.json`. Verificar que `/swagger` lista los cinco endpoints del evaluador con su esquema de seguridad.

## 5. Verificación de la HU

- [ ] 5.1 Recorrer los escenarios de `specs/evaluacion/spec.md` y comprobar que cada uno (CA-17.1 a CA-17.6, FA-1 a FA-5 y RD-56 a RD-62) está cubierto por al menos una prueba. Verificar con `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln` en verde.
- [ ] 5.2 Ejecutar `openspec validate hu17-declarar-conflicto-de-interes --strict` y verificar que pasa.

## Workflow follow-up

- Revisar el código; el merge de `feature/hu17-declarar-conflicto-de-interes` lo hace Sergio.
- Ejecutar `openspec archive hu17-declarar-conflicto-de-interes --yes` en la rama, antes del merge.
