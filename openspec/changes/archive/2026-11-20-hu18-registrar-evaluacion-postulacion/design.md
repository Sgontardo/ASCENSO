# Design: HU-18 Registrar la evaluación de una postulación

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (requisitos). Estado actual de `src/Evaluacion`:

- **`Evaluacion`:**
  - Nace Asignada (HU-16) y tiene la `DeclaracionDeConflicto` y `PuedeVerExpediente` (HU-17).
  - Se anula por conflicto o por desactivación del miembro.
  - No tiene notas, puntaje ni envío.
- **`CicloDeEvaluacion`:**
  - Tiene la `Rubrica` (criterios con `Peso` y `RangoDePuntuacion.Contiene`) y el `PeriodoDeRevision` (`EstaAbierto`, `EstaCerrado`).
  - La rúbrica está Congelada desde la primera asignación.
- **Evaluador:**
  - `EvaluacionDelUsuario` (en `Declaraciones.cs`) carga la evaluación propia (RD-56) y el periodo del ciclo, sin bloqueo (decisión 48 de 18).
  - El expediente devuelve la rúbrica, pero no las notas propias.
- **Concurrencia:**
  - Hay `xmin` en cada raíz. Un conflicto termina en 409 sin reintento (`TransaccionBehavior`).
  - `RelojDelSistema` devuelve `DateTimeOffset.UtcNow` (100 ns), pero PostgreSQL guarda microsegundos.

Modelo de referencia:
- `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md` (`Rubrica.CalcularPuntaje`), `08-agregado-evaluacion.md` (`GuardarBorrador`, `Enviar`), `11-value-objects.md` (`NotaDeCriterio`, `Puntaje`, `Comentario`), `13` (`EvaluacionEnviada`) y `15`.
- Reglas en `16-trazabilidad-reglas.md` (RD-63 a RD-70) y decisiones D-A2-01 a D-A2-10 en `18`.

## Goals / Non-Goals

**Goals:**
- Borrador y envío en el agregado `Evaluacion` (máquina de estados), con la verificación de notas y el puntaje en la `Rubrica`, probados sin base de datos.
- API del evaluador para guardar y enviar, y el expediente con las notas propias.
- Doble envío determinista y lectura del periodo coordinada con el futuro cierre (HU-19).

**Non-Goals:**
- Cerrar el periodo de revisión y mostrar los puntajes tras el cierre (HU-19 y HU-20). Por eso `PoliticaDeVisibilidad` (12) todavía no se crea; ver decisión 5.
- Evaluaciones adicionales con fecha límite propia (HU-22). `PuedeRecibirEnvio` de 08 queda para esa HU.
- La confirmación "una vez enviada no se puede modificar" (pasos 6 y 7): es de la interfaz. La API registra al recibir el comando, igual que en la HU-17.
- La alerta por fecha límite (RF-26, Hangfire).

## Decisions

### 1. Notas, puntaje y envío en `Evaluacion` (máquina de estados)
Value Objects:
- **`Comentario`** (Comun): texto recortado, no vacío (`Comentario.Requerido`). El largo máximo, 2000, lo controla el validador (RD-67).
- **`NotaDeCriterio(CriterioId, decimal? Puntuacion, Comentario? Comentario)`** (Evaluaciones):
  - Admite datos parciales para el borrador (FA-1) y tiene `EstaCompleta`.
  - **Corrige 11**, que exigía comentario y valor.
- **`Puntaje`** (Comun): `Crear(decimal)` redondea a 2 decimales con `AwayFromZero` (decisión 13) y exige un valor entre 0 y 100. Lo reutilizarán el ranking y las discrepancias.

`Rubrica` (Ciclos), solo lectura sobre sus criterios:
- **`Result VerificarNotas(IReadOnlyCollection<NotaDeCriterio> notas, bool exigirCompletas)`**, que comprueba en este orden:
  1. Una nota de un criterio ajeno → `Evaluacion.CriterioDesconocido`.
  2. Una puntuación fuera del rango → `Evaluacion.PuntuacionFueraDeRango`, con el mensaje "La puntuación de «{criterio}» debe estar entre {min} y {max}" (FA-3).
  3. Solo si `exigirCompletas`: un criterio sin nota completa → `Evaluacion.NotasIncompletas`, con el mensaje "Debe puntuar y comentar todos los criterios antes de enviar. Criterios incompletos: A, B." (FA-2).
- **`Puntaje CalcularPuntaje(IReadOnlyCollection<NotaDeCriterio> notas)`** = Σ (nota − min) / (max − min) · peso. Solo redondea el total: 8, 6 y 10 sobre 0–10 con pesos 40, 40 y 20 dan 76,00 (CA-18.1).

`Evaluacion` (los métodos devuelven `Result` y reciben `ahora`, D-A2-02; **corrige 08**):

| Miembro | Reglas, en orden |
|---|---|
| `Result GuardarBorrador(notas, Rubrica, PeriodoDeRevision, ahora)` | Anulada → `Anulada` (FA-6) · Enviada → `YaEnviada` (CA-18.5) · sin declaración sin conflicto → `DeclaracionPendiente` (RD-63) · periodo no abierto → `RevisionCerrada` (FA-4) · `VerificarNotas(exigirCompletas: false)` (RD-64) · reemplaza `Notas`, `Estado = EnBorrador`, `BorradorGuardadoEn = ahora`. **No registra evento** (RD-65). |
| `Result Enviar(notas, Rubrica, PeriodoDeRevision, ahora)` | Las mismas comprobaciones de estado, declaración y periodo · `VerificarNotas(exigirCompletas: true)` · `Notas = notas`, `Puntaje = CalcularPuntaje`, `Estado = Enviada`, `EnviadaEn = ahora`, y registra `EvaluacionEnviada`. Si falla, no cambia nada (RD-66). |
| `Notas`, `Puntaje?`, `EnviadaEn?`, `BorradorGuardadoEn?` | Propiedades nuevas. `BorradorGuardadoEn` cambia la fila raíz en cada guardado, así que también cambia `xmin`, aunque solo cambien notas. |

`EvaluacionErrors` gana:
- `YaEnviada`: "La evaluación ya fue enviada y no se puede modificar".
- `NotasIncompletas(criterios)`, `PuntuacionFueraDeRango(criterio, rango)` y `CriterioDesconocido(id)`. Son fábricas con un código fijo y un mensaje con los datos.
- `DeclaracionPendienteParaEvaluar`: mismo código `Evaluacion.DeclaracionPendiente`, con el mensaje "Debe declarar si tiene conflicto de interés con el postulante antes de evaluar la postulación" (RD-63).
- `RevisionCerradaParaEvaluar`: mismo código `Evaluacion.RevisionCerrada`, con el mensaje de FA-4, "La revisión del ciclo terminó: ya no se puede guardar ni enviar la evaluación".

La rúbrica la recibe la evaluación como parámetro de solo lectura. La regla "todos los criterios, en rango, con comentario" es de la rúbrica; la transición de estado es de la evaluación. Así cada agregado protege lo suyo.

Transiciones (completan las de las HU-14 y HU-17):

```
Asignada ──GuardarBorrador──► EnBorrador ──GuardarBorrador──► EnBorrador
   │                              │
   └────────────Enviar────────────┴──► Enviada (puntaje, inmodificable)
```

**Patrones:** State machine en el agregado, Value Object, Domain Events, Specification (verificación de notas en la rúbrica).

### 2. Evento y privacidad (RN-08, RD-69)
- `EvaluacionEnviada(EvaluacionId, ProgramaId, CicloId, PostulacionId, EvaluadorId, decimal Puntaje, OcurridoEn)`. **No** lleva las notas: la bitácora y el outbox guardan el evento serializado, y el Área 6 los consolida.
- El borrador no tiene evento. Queda en el log técnico (`RegistroTecnicoBehavior`), que no forma parte de la bitácora del negocio (RD-65).

### 3. Doble envío y bloqueos (FA-5, CA-18.6, RD-70)
- **`FOR UPDATE` de la evaluación:** los cuatro comandos del evaluador (borrador, envío y las dos declaraciones de la HU-17) cargan su evaluación con `IEvaluacionRepository.ObtenerParaModificar(id)`.
  - Primero se ejecuta `SELECT 1 FROM evaluacion.evaluacion WHERE id = @id FOR UPDATE` y después la carga normal, dentro de la transacción de `TransaccionBehavior`.
  - Un segundo envío simultáneo espera al primero. En READ COMMITTED, la carga posterior ve Enviada → `YaEnviada` (422), no 409.
  - **Corrige 15**, que proponía reintentar.
- **`FOR SHARE` del ciclo:** los mismos cuatro comandos leen el ciclo con `ICicloDeEvaluacionRepository.ObtenerConPeriodoBloqueado(id)`. El cierre de la HU-19 tomará el ciclo con `FOR UPDATE` y esperará a los envíos en curso, o ellos lo esperarán y verán el periodo cerrado. **Cierra la decisión 48 de 18** del lado de la lectura.
- **Orden de bloqueo:** siempre evaluación → ciclo. El cierre bloqueará solo el ciclo y leerá las evaluaciones sin bloqueo, así que no hay ciclo de espera.
- **Evaluaciones de distintos evaluadores (CA-18.6):** son agregados distintos con bloqueos de fila distintos, y el `FOR SHARE` es compatible entre ellas. Los dos envíos avanzan en paralelo.
- `xmin` sigue en la raíz como red de seguridad, por ejemplo ante la anulación por desactivación (manejador del outbox).

**Alternativa descartada:** reintento único en `TransaccionBehavior`. Afecta a todos los comandos y obliga a limpiar el `ChangeTracker`. El bloqueo pesimista solo afecta al recurso en disputa y da el mismo resultado de forma determinista.

### 4. Casos de uso (MediatR, CQRS)
- `EvaluacionDelUsuario` pasa a su propio archivo (`MisEvaluaciones/EvaluacionDelUsuario.cs`):
  - carga con bloqueo, verifica que la evaluación sea del usuario (RD-56) y devuelve `(Evaluacion, CicloDeEvaluacion)`;
  - si no hay ciclo, devuelve `Evaluacion.NoEncontrado`, porque una evaluación siempre nace con su ciclo.
- **Comandos** (`IComando`), con el cuerpo `NotaSolicitada(Guid CriterioId, decimal? Puntuacion, string? Comentario)`:
  - `GuardarBorradorDeEvaluacion(Guid EvaluacionId, IReadOnlyList<NotaSolicitada>? Notas)` → `NotasDeMiEvaluacionDto`.
  - `EnviarEvaluacion(Guid EvaluacionId, IReadOnlyList<NotaSolicitada>? Notas)` → `EvaluacionEnviadaDto(EvaluacionId, Estado, Puntaje, EnviadaEn)`.
  - **Validador común (400):** id vacío, notas nulas, criterio vacío o repetido, puntuación negativa o con más de 2 decimales, comentario de más de 2000 caracteres (RD-67).
  - El handler convierte el comentario en blanco en null y llama al agregado.
- **Consulta:** `ObtenerExpedienteDeMiEvaluacion` suma `MiEvaluacion: NotasDeMiEvaluacionDto(Estado, Notas, Puntaje, BorradorGuardadoEn, EnviadaEn)`.
  - Sale de `ILecturaDeEvaluaciones.NotasDe(evaluadorId, evaluacionId)`, que filtra por dueño (`AsNoTracking`).
  - Ninguna consulta del evaluador lee evaluaciones ajenas: la ceguera se cumple por construcción (RD-69).
- **`MiEvaluacionDto`** (bandeja) no cambia: el `Estado` Enviada indica que la postulación está evaluada (paso 9).

### 5. Ceguera sin `PoliticaDeVisibilidad` todavía
Mientras el periodo esté abierto, la regla es "nadie ve notas ajenas". Hoy ningún endpoint devuelve notas ni puntajes de otros evaluadores: tampoco el Coordinador, cuya bandeja de asignación solo cuenta evaluaciones. La política de 12 hace falta cuando algo se revela tras el cierre (HU-19 y HU-20); se crea entonces. Se anota en 18. La prueba de CA-18.4 recorre todos los endpoints del evaluador.

### 6. API y autorización
`MisEvaluacionesController` (política `EvaluadorDelComite`: rol `MiembroDelComite` + `amr` con `otp`, D-A2-06):

| Método y ruta | Caso de uso |
|---|---|
| `PUT /api/evaluacion/mis-evaluaciones/{evaluacionId}/borrador` `{ notas: [{ criterioId, puntuacion?, comentario? }] }` | `GuardarBorradorDeEvaluacion` |
| `POST /api/evaluacion/mis-evaluaciones/{evaluacionId}/envio` (mismo cuerpo) | `EnviarEvaluacion` |
| `GET …/{evaluacionId}/expediente` | Ahora incluye `miEvaluacion` |

**Errores:**
- 422: `YaEnviada`, `NotasIncompletas`, `PuntuacionFueraDeRango`, `CriterioDesconocido`, `Anulada`, `RevisionCerrada` y `DeclaracionPendiente`.
- 404: `Evaluacion.NoEncontrado`, la evaluación es ajena o no existe (RD-56).
- 400: formato.
- 409: solo queda como red de seguridad (`xmin`).

### 7. Persistencia
Migración `Hu18RegistrarEvaluacion`:
- **`Notas`:** `OwnsMany` en la tabla `nota_de_criterio`, con:
  - PK (`evaluacion_id`, `criterio_id`) y FK a `evaluacion` con borrado en cascada;
  - `puntuacion numeric(5,2) null`;
  - `comentario varchar(2000) null`.
- **En `evaluacion`:** `puntaje numeric(5,2) null`, `enviada_en` y `borrador_guardado_en` (timestamptz null).
- No hace falta índice nuevo: las notas se leen por la PK.

**Reloj:** `RelojDelSistema.Ahora` recorta a microsegundos (`ticks - ticks % 10`). La fecha que devuelve un comando (`EnviadaEn`, `DeclaradaEn`) es idéntica a la que se lee después de PostgreSQL.

## Risks / Trade-offs

- **[Un bloqueo `FOR UPDATE` largo]** → La transacción solo incluye la carga, la validación en memoria y el guardado. No hay llamadas a otras áreas dentro de los comandos del evaluador.
- **[El `FOR SHARE` del ciclo bloquea un `UPDATE` del ciclo]** → Una asignación que modifica el ciclo (solo la primera, que abre el periodo) espera milisegundos. No puede haber envíos antes de la primera asignación, así que en la práctica no compiten.
- **[El borrador queda sin rastro en la bitácora del negocio]** → Es un dato de trabajo del evaluador. El envío es la decisión auditada (RN-03). Si el grupo pide auditar borradores, basta con agregar un evento sin notas.
- **[Comentario de hasta 2000 caracteres]** → Límite del equipo (RD-67). Si hace falta más, solo cambian el validador y la columna.

## Migration Plan

- Migración aditiva `Hu18RegistrarEvaluacion`: tabla nueva y columnas nullable. Las evaluaciones existentes quedan sin notas, que es lo correcto. **Rollback:** revertir la migración.
- Sin configuración nueva ni cambios en `.env.example`.

## Open Questions

- Si el grupo quiere auditar los borradores en la bitácora (RD-65). Hoy no se hace.
