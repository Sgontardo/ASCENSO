# 05 · Agregados: resumen

| Agregado | Raíz | Entidades internas | Clave | Invariantes protegidas |
|---|---|---|---|---|
| Beca | `Beca` | `Suspension`, `Renovacion`, `SolicitudDePausa` | `BecaId` | Otorgamiento único por oferta, activación con compromiso, transiciones de estado, finales irreversibles, suspensión con revisión, reactivación con matrícula, revocación con OTP, renovación y conclusión, pausa. |

> **Nota sobre alcance:** las operaciones de `Beca` sin HU propia dentro de los 11 changes del Área 5 (`PosponerRevisionDeSuspension`, `Reactivar` y la invocación directa de `Suspender`/`Revocar` de HU-45 y HU-48) permanecen en el modelo de dominio para quien implemente el lado de `Beca` de HU-45 a HU-48 (Área 4 según la Decisión 1 de [15](15-decisiones-y-supuestos.md)).
| Seguimiento académico | `SeguimientoAcademico` | `ReporteAcademico`, `EvaluacionPermanencia`, `ConsecuenciaPropuesta` | `BecaId` + `PeriodoAcademico` | Reporte completo, universidad prevalece, evaluación de todas las condiciones, consecuencia más severa, decisiones con justificación. |

## Por qué estos límites

`Beca` nace en este contexto. Se crea con `OfertaAceptada` y se activa con `CompromisoAprobado`; por eso el otorgamiento y la activación son métodos de la raíz y no una operación del Área 3.

**`Beca` incluye `Suspension`, `Renovacion` y `SolicitudDePausa`.** Aprobar una renovación cambia a la vez la solicitud y el estado de la beca (HU-57 paso 5); aplicar una pausa es una suspensión (HU-60). Si estuvieran en agregados separados, esas operaciones no serían atómicas.

**`SeguimientoAcademico` es la raíz y no `ReporteAcademico`.** Se abre al recibir `PeriodoDeReporteAbierto` [#20]. RD-17 exige saber si existen reportes de ambos orígenes y cuál prevalece; HU-51 FA-4 y HU-54 FA-5 exigen conservar versiones. Un reporte aislado no puede garantizar esas reglas. La clave es beca + periodo porque hay un único seguimiento por beca y periodo.

**Beca y seguimiento son agregados distintos.** Evaluar la permanencia no cambia el estado de la beca (RD-19): solo propone. Cambiar la beca es una decisión humana posterior (HU-55). Mantenerlos separados evita que un reporte tardío bloquee la fila de la beca.

## Referencias entre agregados

Solo por identidad: `SeguimientoAcademico` guarda `BecaId`; `Beca` guarda `BecarioId` y `ProgramaId`. La orquestación entre ambos (confirmar una consecuencia que suspende o revoca) la hace el caso de uso en una unidad de trabajo.

## Alternativas descartadas

| Alternativa | Motivo del descarte |
|---|---|
| `ReporteAcademico` como raíz | No puede comparar orígenes (RD-17) ni conservar versiones. |
| `Renovacion` como agregado propio | Aprobar la renovación y cambiar la beca dejarían de ser atómicos. |
| `Suspension` como agregado propio | Suspender cambia el estado de la beca y debe ser una sola operación. |
| `EvaluacionPermanencia` dentro de `Beca` | Haría que cada reporte bloquee la beca y mezcla seguimiento con estado legal. |