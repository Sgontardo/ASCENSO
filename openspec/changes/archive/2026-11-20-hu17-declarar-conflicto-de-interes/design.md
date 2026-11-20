# Design: HU-17 Declarar conflicto de interés antes de evaluar

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (requisitos). Estado actual de `src/Evaluacion`:

- **`Evaluacion`:**
  - Nace Asignada con `Evaluacion.Asignar` (HU-16).
  - Se anula por desactivación del miembro (HU-14).
  - Tiene `PostulanteId` y `MotivoDeAnulacion`.
  - No tiene declaración de conflicto.
- **Conflictos ya consumidos:** `IEvaluacionRepository.MiembrosConConflictoCon(postulante, ciclo)` lee las evaluaciones Anuladas con motivo `Conflicto` para excluir evaluadores (RD-52). Ningún flujo las produce todavía.
- **Ciclo:** `CicloDeEvaluacion.Periodo` (`PeriodoDeRevision`) indica si la revisión está abierta o cerrada. El cierre real es de la HU-19.
- **Seguridad:**
  - Solo existe la política `CoordinadorDelPrograma` (rol `Coordinador` + `amr` con `otp`).
  - `AlcanceDelProgramaBehavior` verifica los programas a cargo, pero eso solo vale para el Coordinador.
- **Catálogo:** el puerto `ICatalogoDePostulaciones` (HU-16) da el nombre del postulante, pero no la universidad ni la carrera.

Modelo de referencia:
- `docs/ddd/area-2/08-agregado-evaluacion.md`, `11-value-objects.md` (`DeclaracionDeConflicto`, `CausaDeConflicto`), `12` (`IConsultaDeExpediente`) y `13`.
- Reglas en `16-trazabilidad-reglas.md` (RD-56 a RD-62) y decisiones D-A2-01 a D-A2-10 en `18`.

## Goals / Non-Goals

**Goals:**
- Declaración de conflicto en el agregado `Evaluacion`, con su máquina de estados, probada sin base de datos.
- API del evaluador: bandeja, detalle, declaraciones y expediente protegido por la declaración.
- Política de autorización del Miembro del comité y alcance por dueño de la evaluación.

**Non-Goals:**
- Guardar el borrador y enviar la evaluación (HU-18). Aquí solo se entregan el expediente y la rúbrica para leer.
- El cierre del periodo de revisión y su bloqueo `FOR SHARE` / `FOR UPDATE` (HU-19, ver Risks).
- La confirmación "no se puede deshacer" y el cancelar (FA-4): son de la interfaz. La API registra al recibir el comando.
- El texto y el canal de la notificación al Coordinador (Área 6).

## Decisions

### 1. `DeclaracionDeConflicto` en el agregado `Evaluacion` (máquina de estados)
Value Objects (en `Domain/Evaluaciones`):
- `CausaDeConflicto` (enum): `Parentesco`, `RelacionAcademica`, `RelacionLaboral`, `RelacionPersonal`, `Otra`.
- `DeclaracionDeConflicto(bool TieneConflicto, CausaDeConflicto? Causa, Justificacion? Explicacion, DateTimeOffset DeclaradaEn)`, con dos fábricas: `SinConflicto(fecha)` y `ConConflicto(causa, explicacion, fecha)`.
- La explicación reutiliza `Justificacion` (no vacía, recortada, RD-59). El handler traduce `Justificacion.Requerida` a `Evaluacion.ExplicacionRequerida` ("Debe explicar el conflicto de interés").

Métodos de `Evaluacion` (devuelven `Result` y reciben `ahora`, D-A2-02; corrigen 08):

| Método | Reglas, en orden |
|---|---|
| `DeclararSinConflicto(PeriodoDeRevision periodo, DateTimeOffset ahora)` | Anulada → `Evaluacion.Anulada` (RD-58) · periodo cerrado → `Evaluacion.RevisionCerrada` (FA-5) · ya tiene declaración → éxito sin evento (RD-57) · si no, `Declaracion = SinConflicto(ahora)` y registra `DeclaracionSinConflictoRegistrada`. |
| `DeclararConflicto(CausaDeConflicto causa, Justificacion explicacion, PeriodoDeRevision periodo, DateTimeOffset ahora)` | Anulada → `Evaluacion.Anulada` · periodo cerrado → `Evaluacion.RevisionCerrada` · desde Asignada, En borrador o Enviada (FA-2): `Declaracion = ConConflicto(...)`, `Estado = Anulada`, `MotivoDeAnulacion = Conflicto`, `AnuladaEn = ahora`, y registra `ConflictoDeInteresDeclarado` y `EvaluacionAnulada`. |
| `bool PuedeVerExpediente` | `Declaracion is { TieneConflicto: false } && Estado != Anulada` (CA-17.1). |

`EvaluacionErrors` gana: `NoEncontrada`, `Anulada`, `RevisionCerrada`, `ExplicacionRequerida` y `DeclaracionPendiente`.

- `RevisionCerrada` lleva el mensaje de FA-5: "La revisión del ciclo está cerrada: informe al Coordinador por mensajería".
- `NoEncontrada` termina en "NoEncontrada", y `ResultadoHttp` solo traduce a 404 los códigos que terminan en "NoEncontrado". Por eso el código es `Evaluacion.NoEncontrado` y la descripción es "La evaluación no se encontró".

Transiciones (complementan la de la HU-14):

```
Asignada ─┐
EnBorrador ├─ DeclararConflicto (revisión abierta) ─► Anulada (motivo Conflicto)
Enviada  ─┘
Asignada ── DeclararSinConflicto ─► Asignada (con declaración; PuedeVerExpediente)
```

**Patrones:** State machine en el agregado, Value Object, Domain Events.

### 2. Eventos y privacidad de la alerta (RD-61)
- `DeclaracionSinConflictoRegistrada(EvaluacionId, ProgramaId, CicloId, PostulacionId, EvaluadorId, OcurridoEn)`.
- `ConflictoDeInteresDeclarado(EvaluacionId, ProgramaId, CicloId, PostulacionId, PostulanteId, EvaluadorId, Causa, Explicacion, OcurridoEn)`. Es para **auditoría**: la bitácora guarda la causa y la explicación (RN-03).
- `EvaluacionAnulada(..., Motivo = Conflicto)` ya existe y **no** lleva la explicación. El Área 6 arma con él la alerta al Coordinador ("postulación requiere reasignación por conflicto de interés"). Se corrige 13.

**Alternativa:** un evento de integración propio para la notificación. Se descarta porque `EvaluacionAnulada` ya cubre la reasignación por las dos causas (conflicto y desactivación).

### 3. Alcance por dueño de la evaluación (RD-56)
- Los comandos y consultas del evaluador **no** implementan `IRequiereProgramaACargo`, porque el evaluador no tiene programas a cargo.
- Cada handler carga la evaluación y compara `EvaluadorId` con `IUsuarioActual.Id`. Si no existe o no es suya, devuelve `Evaluacion.NoEncontrado` (404), sin revelar que existe.
- Para las consultas se sigue el mismo criterio: la lectura filtra por `evaluador_id`.

**Alternativa:** un behavior genérico `IRequiereSerElEvaluador`. Se descarta por ahora porque solo lo usan cinco requests de esta HU y la HU-18 los ampliará. Se reevalúa en la HU-18.

### 4. Casos de uso (MediatR)
- **Comandos** (`IComando`):
  - `DeclararSinConflicto(Guid EvaluacionId)`.
  - `DeclararConflictoDeInteres(Guid EvaluacionId, string? Causa, string? Explicacion)`.

  Los dos devuelven `Result<MiEvaluacionDto>`. El validador rechaza un id vacío y una causa que no esté en el enum (400). El handler sigue estos pasos:
  1. Carga la evaluación.
  2. Verifica el dueño.
  3. Carga el `CicloDeEvaluacion` para obtener el `Periodo`.
  4. Arma `Justificacion` y la traduce a `ExplicacionRequerida`.
  5. Llama al agregado.
- **Consultas** (`IConsulta`):
  - `ObtenerMiBandeja()` → `IReadOnlyList<MiEvaluacionDto>`. Solo las no Anuladas del evaluador (RD-60). Se enriquece con la postulación (`ICatalogoDePostulaciones`, por ciclo) y la fecha límite del ciclo.
  - `ObtenerMiEvaluacion(Guid EvaluacionId)` → `MiEvaluacionDto`, con `PuedeVerExpediente`.
  - `ObtenerExpedienteDeMiEvaluacion(Guid EvaluacionId)` → `ExpedienteParaEvaluarDto(Expediente, Rubrica)`.
    - Sin `PuedeVerExpediente` → `Evaluacion.DeclaracionPendiente` (422) si está Asignada, o `Evaluacion.Anulada` si está Anulada.
    - Si puede verlo, devuelve el expediente de `IConsultaDeExpediente` y la rúbrica de `ILecturaDeRubricas.ObtenerRubrica`.
- **`MiEvaluacionDto`:** `EvaluacionId`, `ProgramaId`, `CicloId`, `PostulacionId`, `NombreDelPostulante`, `Universidad`, `Carrera`, `Estado`, `Declaracion` (`Pendiente` / `SinConflicto` / `ConConflicto`), `DeclaradaEn`, `FechaLimiteDeRevision`, `RevisionCerrada` y `PuedeVerExpediente`.

### 5. Puertos hacia el Área 1 (ACL, D-A2-08)
- **Nuevo:** `IConsultaDeExpediente.Obtener(PostulacionId) → ExpedienteDeEvaluacion?`.
  - `ExpedienteDeEvaluacion(PostulacionId, IReadOnlyList<DatoDelExpediente> Datos, IReadOnlyList<DocumentoDelExpediente> Documentos)`.
  - `DatoDelExpediente(Nombre, Valor)` y `DocumentoDelExpediente(Nombre, Tipo, Enlace)`. Los enlaces apuntan a Firebase y no se descargan aquí.
  - Adaptadores: `ConsultaDeExpedienteHttp` (`AREA1_EXPEDIENTES_URL`, `GET /postulaciones/{id}/expediente`, 404 → null) y `ConsultaDeExpedienteSimulada` (`ConsultaDeExpediente:UsarSimulada`, solo en Development).
- **Ampliado:** `PostulacionEnEvaluacion` + `Universidad` + `Carrera` (DDD 03). Se actualizan el adaptador HTTP, el simulado, `PostulacionesEnMemoria` y las pruebas de la HU-16.

### 6. API y autorización
- **Nueva política `EvaluadorDelComite`:** rol `MiembroDelComite` (`ClaimsDeAscenso.RolMiembroDelComite`) + `amr` con `otp`.
- **`ContextoDeUsuarioMiddleware`:** el rol en `IUsuarioActual` se resuelve en orden, Coordinador y luego Miembro del comité. Así la bitácora registra "MiembroDelComite" como rol del actor.
- **Nuevo `MisEvaluacionesController`**, en `/api/evaluacion/mis-evaluaciones`:

| Método y ruta | Caso de uso |
|---|---|
| `GET` | `ObtenerMiBandeja` |
| `GET /{evaluacionId}` | `ObtenerMiEvaluacion` |
| `GET /{evaluacionId}/expediente` | `ObtenerExpedienteDeMiEvaluacion` |
| `POST /{evaluacionId}/declaracion-sin-conflicto` | `DeclararSinConflicto` |
| `POST /{evaluacionId}/declaracion-de-conflicto` `{ causa, explicacion }` | `DeclararConflictoDeInteres` |

- **Errores:**
  - `Evaluacion.NoEncontrado` → 404.
  - `Evaluacion.Anulada`, `RevisionCerrada`, `ExplicacionRequerida` y `DeclaracionPendiente` → 422.
  - Causa inválida → 400.
  - Concurrencia → 409; por ejemplo, declarar mientras el Coordinador desactiva al miembro (misma `Evaluacion`, `xmin`).

### 7. Persistencia
Migración `Hu17DeclaracionDeConflicto`:
- `DeclaracionDeConflicto` como owned nullable en `evaluacion`: `tiene_conflicto` (bool), `causa_conflicto` (texto null), `explicacion_conflicto` (1000, null) y `declarada_en`.
- La bandeja usa el índice (`evaluador_id`, `programa_id`, `estado`) de la HU-14, que ya empieza por `evaluador_id`; no hace falta otro.
- Las filas existentes quedan sin declaración, que es lo correcto.

`IEvaluacionRepository.ObtenerPorId(EvaluacionId)` y `ILecturaDeEvaluaciones.DelEvaluador(UsuarioId)` (`AsNoTracking`).

**Bitácora (CA-17.6):** la protege el disparador de la HU-14, que rechaza `UPDATE` y `DELETE` sobre `bitacora`. La declaración en `evaluacion` no tiene endpoint de edición, y el agregado la protege (RD-57, RD-58).

## Risks / Trade-offs

- **[Cierre del periodo concurrente con una declaración (HU-19)]** → Hoy el ciclo se lee sin bloqueo. La HU-19 debe agregar `FOR SHARE` al leer el ciclo en la declaración y `FOR UPDATE` en el cierre (`15-consistencia-y-concurrencia.md`). Queda anotado en 18.
- **[El Área 1 no expone el expediente ni la universidad y la carrera]** → Los puertos aíslan los contratos y los simulados permiten desarrollar. Hay que acordar `GET /postulaciones/{id}/expediente` y los campos nuevos del catálogo.
- **[La explicación viaja en el outbox dentro de `ConflictoDeInteresDeclarado`]** → El Área 6 la recibe para auditoría porque consolida la bitácora (D-A2-03). La regla RD-61 es que la alerta al Coordinador sale de `EvaluacionAnulada`. Se documenta en 13 para el Área 6.
- **[La bandeja consulta el catálogo del Área 1 por cada ciclo distinto]** → Un evaluador tiene pocos ciclos activos. Si crece, se cambia a la proyección local (decisión 36 de 18).

## Migration Plan

- Migración aditiva `Hu17DeclaracionDeConflicto`: columnas nullable e índice. **Rollback:** revertir la migración.
- **Configuración:** agregar `AREA1_EXPEDIENTES_URL` a `.env.example` sin valor. En `appsettings.Development.json`, la consulta de expedientes simulada con datos de ejemplo, y la universidad y la carrera en las postulaciones simuladas.

## Open Questions

- Forma exacta del expediente que expone el Área 1 (datos del perfil y documentos). Solo afecta a `ConsultaDeExpedienteHttp`.
- Nombre del rol del Miembro del comité en Keycloak (`MiembroDelComite`). Está en un solo lugar (`ClaimsDeAscenso`) y se confirma con el Área 7.
