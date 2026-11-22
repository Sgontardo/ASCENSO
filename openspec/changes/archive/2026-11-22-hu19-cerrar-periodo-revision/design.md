# Design: HU-19 Cerrar el periodo de revisión del ciclo

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (requisitos). Estado actual de `src/Evaluacion`:

- **`CicloDeEvaluacion`:**
  - Tiene `Periodo` (`PeriodoDeRevision`: NoIniciado → Abierto → Cerrado), `MinimoDeEvaluacionesPara` y `Excepciones`.
  - El cierre solo existe como `CerrarPeriodo(ahora)` internal, sin reglas.
- **Evaluaciones (HU-18):**
  - Guardar, enviar y declarar ya rechazan el periodo cerrado.
  - Leen el ciclo con `FOR SHARE` y toman la evaluación con `FOR UPDATE` (decisiones 58 y 59 de 18).
- **Asignación (HU-16):** `AsignarEvaluadores` lee el ciclo con `Obtener`, sin bloqueo, y rechaza el periodo cerrado (RD-55).
- **Coordinador:**
  - La bandeja de asignación cuenta válidas y Anuladas y calcula "Requiere reasignación" con `SituacionDeLaPostulacion` (RD-54).
  - No hay avance por estado ni ninguna vista de puntajes.
- **Evaluador:** solo ve sus propias notas (RD-69). `PoliticaDeVisibilidad` quedó diferida a esta HU (decisión 61 de 18).
- **Procesos en segundo plano:**
  - Hangfire ejecuta el despacho del outbox cada minuto (`RegistroDeTrabajosRecurrentes`).
  - El despachador actúa como Sistema (`ContextoDeEjecucion.EstablecerSistema`).

Modelo de referencia:
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md` (`CerrarPeriodoDeRevision`), `11-value-objects.md` (`AvanceDeRevision`), `12` (`PoliticaDeVisibilidad`), `13` (`PeriodoDeRevisionCerrado`) y `15` (cierre con `FOR UPDATE`).
- Reglas RD-71 a RD-79 en `16`, y decisiones D-A2-01 a D-A2-10 en `18`.

## Goals / Non-Goals

**Goals:**
- Cierre con reglas en el agregado `CicloDeEvaluacion` (máquina de estados del periodo), probado sin base de datos.
- Avance de revisión y visibilidad cruzada filtrados por `PoliticaDeVisibilidad`.
- Cierre serializado con envíos, declaraciones y asignaciones.
- Alerta programada de vencimiento.

**Non-Goals:**
- La consolidación y el ranking (HU-20). Aquí solo queda habilitada, con el periodo Cerrado.
- La evaluación adicional con fecha propia (HU-22), que sí se acepta con el periodo cerrado.
- El texto, el canal y el destinatario concreto de las notificaciones (Área 6): este servicio publica los eventos.
- La confirmación previa al cierre y el cancelar (pasos 5 y 6, FA-4): son de la interfaz. La API cierra al recibir el comando.

## Decisions

### 1. Cierre en `CicloDeEvaluacion` (máquina de estados del periodo)
**Value Object `AvanceDeRevision`** (Ciclos): lo arma la aplicación con los conteos de las evaluaciones y el catálogo, y lo recibe el agregado.

```
AvanceDeRevision(IReadOnlyList<AvanceDePostulacion> Postulaciones)
  Pendientes, Postulacion(...)
AvanceDePostulacion(PostulacionId, string Nombre, int Asignadas, int EnBorrador, int Enviadas, int Anuladas,
                    IReadOnlyList<string> EvaluadoresPendientes, IReadOnlyList<UsuarioId> EvaluadoresConEnviada)
  Pendientes = Asignadas + EnBorrador · SinEvaluaciones = todo 0 · Validas = Pendientes + Enviadas
```

**`Result CerrarPeriodoDeRevision(AvanceDeRevision avance, UsuarioId coordinadorId, DateTimeOffset ahora)`** (corrige 07: `Result` y `ahora`, D-A2-02). Comprobaciones en orden:

| # | Condición | Error |
|---|---|---|
| 1 | Periodo NoIniciado | `Ciclo.RevisionNoIniciada` (RD-74) |
| 2 | Periodo Cerrado | `Ciclo.PeriodoDeRevisionCerrado`, el error existente (RD-74) |
| 3 | `avance.Pendientes > 0` | `Ciclo.EvaluacionesPendientes`: "Existen {N} evaluaciones pendientes de envío: {postulación} ({evaluadores}); …" (FA-1, RD-72) |
| 4 | Alguna postulación con `Enviadas < MinimoDeEvaluacionesPara(id)` | `Ciclo.PostulacionesBajoMinimo`: "No todas las postulaciones tienen el mínimo de evaluaciones enviadas: {postulación} (Requiere reasignación / Sin evaluaciones asignadas); …" (FA-2, RD-73) |
| 5 | Ninguna de las anteriores | `Periodo = Periodo.Cerrar(ahora)` y `PeriodoDeRevisionCerrado` |

El evento es `PeriodoDeRevisionCerrado(CicloId, ProgramaId, UsuarioId CoordinadorId, IReadOnlyList<UsuarioId> Evaluadores, OcurridoEn)`, y `Evaluadores` es la unión sin repetir de `EvaluadoresConEnviada` (RD-79). Se elimina `CerrarPeriodo` internal, y las pruebas que lo usaban pasan por el método público.

**`Result RegistrarVencimientoDeLaRevision(int pendientes, DateTimeOffset ahora)`** (FA-3, RD-78):
- Si el periodo está abierto, `FechaLimite <= ahora`, `pendientes > 0` y `VencimientoNotificadoEn` es null: guarda `VencimientoNotificadoEn = ahora` y registra `FechaLimiteDeRevisionVencida(CicloId, ProgramaId, DateTimeOffset FechaLimite, int Pendientes, OcurridoEn)`.
- En cualquier otro caso, éxito sin cambios. Así el proceso programado es idempotente.

**Transiciones del periodo** (completan las de las HU-15 y HU-16):

```
NoIniciado ──RegistrarAsignacion (1.ª)──► Abierto ──CerrarPeriodoDeRevision (sin pendientes, mínimos)──► Cerrado (definitivo)
                                            └── RegistrarVencimientoDeLaRevision: marca la alerta, no cambia el estado
```

**Patrones:** State machine, Value Object, Domain Events y Specification (las reglas de cierre sobre el avance).

### 2. `PoliticaDeVisibilidad` (servicio de dominio, `Domain/Visibilidad`)
Es un servicio puro, sin repositorios, y cierra la decisión 61 de 18:

| Método | Regla |
|---|---|
| `Result PuedeVerPuntuacionesCruzadas(PeriodoDeRevision periodo, Evaluacion propia)` | Periodo no cerrado → `Evaluacion.RevisionAbierta` (422): "Las puntuaciones de los demás evaluadores se muestran al cerrar la revisión". Propia no Enviada (Anulada) → `Evaluacion.PuntuacionesAccesoDenegado` (403). Si no, éxito (RD-75). |
| `bool CoordinadorPuedeVerPuntuaciones(PeriodoDeRevision periodo)` | `periodo.EstaCerrado` (RD-76, CA-19.6). |

El código `Evaluacion.PuntuacionesAccesoDenegado` termina en "AccesoDenegado", así que `ResultadoHttp` lo traduce a 403. **Patrón:** Policy / Strategy de visibilidad, el punto único que consultan las lecturas (D-A2-07).

### 3. Concurrencia (RD-77; completa 15)
- **El cierre:**
  - pide primero el catálogo de postulaciones al Área 1, fuera del bloqueo, para no retenerlo durante una llamada HTTP;
  - después toma el ciclo con `ICicloDeEvaluacionRepository.ObtenerParaModificar` (`SELECT … FOR UPDATE`);
  - recién entonces cuenta las evaluaciones, dentro de la misma transacción.
- **Lo que esto garantiza:**
  - Un envío, un borrador o una declaración en curso tienen el ciclo con `FOR SHARE` (HU-18), así que el cierre espera a que confirmen. En READ COMMITTED, el conteo posterior ve lo confirmado.
  - Lo que llega después del cierre espera al cierre y encuentra el periodo Cerrado.
- **La asignación** (`AsignarEvaluadores`) pasa a `ObtenerParaModificar` (corrige 15):
  - no puede insertar una evaluación Asignada en medio de un cierre;
  - dos primeras asignaciones simultáneas ya no dan 409: la segunda ve el periodo Abierto.
- **Orden de bloqueo:**
  - El cierre bloquea solo el ciclo y lee las evaluaciones sin bloqueo.
  - Los comandos del evaluador bloquean evaluación → ciclo.
  - Así no hay ciclo de espera.

### 4. Casos de uso (MediatR, CQRS)
- **`ObtenerAvanceDeRevision(Guid ProgramaId, Guid CicloId)`** (`IConsulta`, `IRequiereProgramaACargo`; RD-46 con `ICatalogoDeCiclos`) → `AvanceDeRevisionDto`:
  - `CicloId`, `EstadoPeriodo`, `FechaLimiteDeRevision`, `RevisionCerrada`, `Pendientes`, `PuedeCerrarse`, `Postulaciones`;
  - por postulación, `AvanceDePostulacionDto`: `PostulacionId`, `NombreDelPostulante`, `Asignadas`, `EnBorrador`, `Enviadas`, `Anuladas`, `Minimo`, `RequiereReasignacion`, `SinEvaluaciones`, `EvaluadoresPendientes` y `Evaluaciones?`;
  - `Evaluaciones` (`EvaluacionDelComiteDto`: `Evaluador`, `Puntaje`, `Notas[{ Criterio, Puntuacion, Comentario }]`) es null mientras `CoordinadorPuedeVerPuntuaciones` sea falso;
  - `PuedeCerrarse` usa la misma especificación que el agregado: sin pendientes y con todos los mínimos.
- **`CerrarPeriodoDeRevision(Guid ProgramaId, Guid CicloId)`** (`IComando`, `IRequiereProgramaACargo`) → `PeriodoCerradoDto(CicloId, CerradoEn, EvaluadoresNotificados)`. Pasos del handler:
  1. ciclo del programa (RD-46);
  2. catálogo;
  3. ciclo de evaluación con bloqueo (sin él → `Ciclo.RevisionNoIniciada`);
  4. `ILecturaDeRevision.EvaluacionesDelCiclo` y comité, para los nombres;
  5. `AvanceDeRevision`;
  6. `ciclo.CerrarPeriodoDeRevision(avance, usuario.Id, reloj.Ahora)`.
- **`ObtenerPuntuacionesDelComite(Guid EvaluacionId)`** (`IConsulta`, evaluador; RD-56 por dueño) → `PuntuacionesDelComiteDto(EvaluacionId, PostulacionId, Evaluaciones[{ Evaluador, EsPropia, Puntaje, Notas }])`:
  - carga la evaluación propia y el ciclo, y pasa por `PuedeVerPuntuacionesCruzadas`;
  - devuelve solo las Enviadas de la postulación (RD-75), con el nombre de cada evaluador sacado del comité del programa.
- **`AlertarRevisionesVencidas`** (`IComando`, sin programa; lo invoca el proceso programado como Sistema):
  - `ICicloDeEvaluacionRepository.ConRevisionVencidaSinAlerta(ahora)`, con los ciclos tomados para modificar;
  - por cada ciclo, cuenta las pendientes de sus postulaciones En evaluación (catálogo) y llama a `RegistrarVencimientoDeLaRevision`;
  - devuelve la cantidad de alertas.
- **Puertos:**
  - `ICicloDeEvaluacionRepository.ObtenerParaModificar(CicloId)` y `ConRevisionVencidaSinAlerta(DateTimeOffset)`;
  - `ILecturaDeRevision.EvaluacionesDelCiclo(CicloId)` → filas `EvaluacionEnRevision(EvaluacionId, PostulacionId, EvaluadorId, Estado, Puntaje?, Notas)`. La usan el cierre, el avance, la alerta y las puntuaciones del comité. Son pocas filas por ciclo, con `AsNoTracking`.
  - Los nombres de criterio salen de la rúbrica del ciclo, y los de los evaluadores, de `IComiteEvaluadorRepository`. Si un miembro ya no figura: "Evaluador sin nombre".

### 5. Proceso programado (FA-3, RF-26)
- `TrabajoAlertarRevisionesVencidas` (Infrastructure) se registra en `RegistroDeTrabajosRecurrentes` con `Cron.Hourly()`.
- Crea un alcance, establece el usuario Sistema (`EstablecerSistema`) y envía `AlertarRevisionesVencidas` con `ISender`, así pasa por los behaviors (log técnico y transacción).
- Lleva `[DisableConcurrentExecution]` y `[AutomaticRetry(Attempts = 0)]`, como el despacho del outbox.

### 6. API y autorización
**`RevisionController`**, en `/api/evaluacion/programas/{programaId}/ciclos/{cicloId}/revision`. Política `CoordinadorDelPrograma` (rol `Coordinador` + `amr` `otp`) y alcance por programa (`AlcanceDelProgramaBehavior`):

| Método y ruta | Caso de uso |
|---|---|
| `GET` | `ObtenerAvanceDeRevision` |
| `POST /cierre` | `CerrarPeriodoDeRevision` |

**Errores:**
- 422: `Ciclo.EvaluacionesPendientes`, `Ciclo.PostulacionesBajoMinimo`, `Ciclo.PeriodoDeRevisionCerrado` y `Ciclo.RevisionNoIniciada`.
- 404: `Ciclo.NoEncontrado`.
- 403: un programa que no tiene a cargo.
- 409: concurrencia (red de seguridad).

**`MisEvaluacionesController`** (política `EvaluadorDelComite`): `GET /{evaluacionId}/puntuaciones-del-comite`.
- 422: `Evaluacion.RevisionAbierta`.
- 403: `Evaluacion.PuntuacionesAccesoDenegado`.
- 404: ajena.

### 7. Persistencia
- Migración `Hu19CierreDeRevision`: columna `vencimiento_notificado_en` (timestamptz, null) en `ciclo_de_evaluacion`. No hacen falta tablas nuevas: el estado y la fecha de cierre del periodo ya existen desde la HU-16.
- `ObtenerParaModificar`: `SELECT 1 FROM evaluacion.ciclo_de_evaluacion WHERE ciclo_id = @id FOR UPDATE` y luego la carga normal.
- `ConRevisionVencidaSinAlerta`: periodo `Abierto`, `fecha_limite_revision <= ahora` y `vencimiento_notificado_en IS NULL`.

## Risks / Trade-offs

- **[El cierre llama al catálogo del Área 1 dentro de la transacción del comando]** → La llamada se hace **antes** de tomar el bloqueo, así que no retiene el ciclo. Si el Área 1 falla, el cierre falla sin efectos.
- **[La asignación ahora serializa por ciclo]** → La hace un único Coordinador por programa y es poco frecuente. Elimina el 409 de dos primeras asignaciones simultáneas.
- **[Una alerta por ciclo (RD-78)]** → Si el Coordinador ignora el aviso, no se repite. Se acordó así para no saturarlo. Cambiarlo a diario solo cambia la condición de `VencimientoNotificadoEn`.
- **[Nombres de evaluadores desde el comité]** → Un miembro desactivado sigue en el comité (RD-37), así que su nombre se conserva.
- **[El avance cerrado puede ser grande]** → Un ciclo tiene decenas de postulaciones. Si crece, se pagina en la HU-20.

## Migration Plan

- Migración aditiva `Hu19CierreDeRevision` (columna nullable). **Rollback:** revertir la migración.
- Sin configuración nueva: el trabajo recurrente se registra si Hangfire está habilitado, como el despacho del outbox.

## Open Questions

(ninguna: la identidad visible y la periodicidad de la alerta se acordaron con Sergio el 2026-11-21)
