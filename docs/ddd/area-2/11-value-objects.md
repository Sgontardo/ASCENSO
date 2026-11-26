# 11 · Value Objects

*Sin identidad · iguales si sus valores son iguales · inmutables · se validan al nacer · tienen comportamiento.* Implementados como `sealed record`.

| Value Object | Datos | Se valida al nacer | Comportamiento |
|---|---|---|---|
| `Peso` | `decimal Valor` | `0 < Valor ≤ 100` | — |
| `RangoDePuntuacion` | `decimal Minimo`, `decimal Maximo` | `Minimo ≥ 0`, `Maximo > Minimo` (CA-15.3) | `Contiene(decimal)`, `Normalizar(decimal) → 0..1` |
| `UmbralDeDiscrepancia` | `decimal Puntos` | `0 ≤ Puntos ≤ 100` | `EsSuperadoPor(Discrepancia)` (estrictamente mayor, CA-21.2) |
| `PuntajeMinimoDeAprobacion` | `decimal Valor` | `0 ≤ Valor ≤ 100` | `Aprueba(Puntaje)` |
| `Puntaje` | `decimal Valor` | `0 ≤ Valor ≤ 100`; redondeo a 2 decimales `MidpointRounding.AwayFromZero` | `static Promedio(IEnumerable<Puntaje>)`, comparación |
| `Discrepancia` | `decimal Diferencia`, `bool Resuelta`, `string? FormaDeResolucion` (`DecisionJustificada` / `EvaluacionAdicional`), `string? Justificacion` | `Diferencia ≥ 0` a 2 decimales (`AwayFromZero`) | `static Entre(IReadOnlyCollection<Puntaje>)` = máx − mín (`null` con 1 evaluación, HU-21 FA-2); `EsDecisionJustificada` (RD-87), `FormaEvaluacionAdicional` (RD-92) |
| `NotaDeCriterio` | `CriterioId`, `decimal? Puntuacion`, `Comentario? Comentario` | admite datos parciales para el borrador (HU-18 FA-1); la completitud y el rango los verifica `Rubrica.VerificarNotas` (RD-64) | `EstaCompleta` (puntuación y comentario) |
| `Comentario` / `Justificacion` | `string Texto` | no nulo, no vacío, no solo espacios, recortado (HU-16 FA-2, HU-18 FA-2, HU-22 FA-2, HU-23 FA-3); el comentario admite hasta 2000 caracteres (RD-67, lo controla el validador) | — |
| `DeclaracionDeConflicto` | `bool TieneConflicto`, `CausaDeConflicto?`, `Justificacion? Explicacion`, `DateTimeOffset DeclaradaEn` | con conflicto exige causa y explicación no vacía para cualquier causa (HU-17 FA-3, RD-59) | `static SinConflicto(fecha)`, `static ConConflicto(causa, explicacion, fecha)` |
| `CausaDeConflicto` (enum) | `Parentesco`, `RelacionAcademica`, `RelacionLaboral`, `RelacionPersonal`, `Otra` | — | — |
| `PeriodoDeRevision` | `EstadoPeriodo`, `FechaLimite?`, `DateTimeOffset? FechaDeCierre` | — | `EstaAbierto`, `Abrir(fechaLimite)`, `Cerrar(fecha)` |
| `FechaLimite` | `DateTimeOffset` | futura al crearse | `NoVencida(IReloj)`, `EstaVigente(DateTimeOffset ahora)` (`Valor > ahora`) |
| `ExcepcionDeEvaluadorUnico` | `PostulacionId`, `Justificacion`, `UsuarioId`, fecha | — | — |
| `Dinero` | `decimal Valor` | `Valor ≥ 0`, máximo 2 decimales (`MidpointRounding.AwayFromZero`); **moneda única de la Fundación** (alineado con `D-A3-11` del Área 3, RD-80). | `Cero`, `Sumar`, `Restar`, `CabeEn(Dinero)`. |
| `CondicionesDeOtorgamiento` | `int CupoDelCiclo`, `Dinero PresupuestoDisponible` | cupo ≥ 0 | — |
| `LineaDeCorte` | `int UltimaPosicionDentro` (0 = nadie), `int CupoUsado`, `Dinero PresupuestoUsado` | — | — |
| `Decisor` | `UsuarioId`, `RolDecisor` (`Coordinador` / `JefaturaDelComite`; HU-22 autoriza solo `Coordinador`; HU-23 habilita ambos, RD-99) | — | `EsCoordinador` |
| `ConflictosDelDecisor` | `IReadOnlySet<PostulanteId>` (permanente Área 7 para Coordinador; del ciclo para Jefatura, RD-100) | — | `TieneConflictoCon(PostulanteId)` |
| `SeleccionJustificada` | `PostulacionId`, `Justificacion` | justificación no vacía (`"Es obligatorio justificar la decisión final"`, HU-23 FA-3) | — |
| `ResolucionDeCasoLimite` | `UsuarioId DecisorId`, `RolDecisor Rol`, `IReadOnlyList<PostulacionId> Seleccionadas`, `IReadOnlyDictionary<PostulacionId, string> JustificacionesPorPostulacion`, `string? JustificacionGeneral`, `DateTimeOffset ResueltoEn` | al menos justificación general si no hay seleccionadas (FA-1) o por cada seleccionada (RD-96, RD-97) | — |
| `VigenciaDeListaDeEspera` | `DateOnly Hasta` | futura al emitir | `Vencio(IReloj)` |
| `AvanceDeRevision` | por postulación (`AvanceDePostulacion`): nombre, Asignadas, En borrador, Enviadas, Anuladas, evaluadores pendientes (nombres) y evaluadores con Enviada (HU-19) | — | `Pendientes`; por postulación `Pendientes`, `SinEvaluaciones`, `Validas` |

**Identificadores tipados** (para que el compilador no deje mezclar un `PostulacionId` con un `EvaluacionId`): `CicloId`, `ProgramaId`, `PostulacionId`, `PostulanteId`, `EvaluacionId`, `CriterioId`, `UsuarioId`, `CasoLimiteId` — todos `readonly record struct` sobre `Guid`.
