# 05 · Diseño táctico: resumen de agregados

**Reglas de diseño aplicadas (Clase 08, slide 34):** 1) agregados chicos · 2) otros agregados, por Id · 3) una transacción, un agregado · 4) lo demás, con eventos.

| Agregado (raíz) | Identidad | Contiene | Invariantes que protege | Por qué este límite |
|---|---|---|---|---|
| `ComiteEvaluador` | `ProgramaId` (1 comité por programa) | `MiembroDelComite` (entidad) | Una sola jefatura; la jefatura es un miembro activo; sin miembros duplicados. | Lo modifica solo el coordinador y raramente. |
| `CicloDeEvaluacion` | `CicloId` (mismo id que el ciclo de postulación) | `Rubrica` (entidad) → `Criterio` (entidad); `PeriodoDeRevision` (VO); `ExcepcionDeEvaluadorUnico` (VO) | RN-06a (pesos = 100), RN-06b (rúbrica congelada inmodificable), RD-06 (la 1.ª asignación congela), rangos válidos, periodo cerrado no se reabre. | **La rúbrica y el inicio de la evaluación deben ser consistentes a la vez:** si estuvieran en agregados distintos, el coordinador podría cambiar un peso en el mismo instante en que se registra la primera asignación. Juntos, la versión del agregado lo impide. |
| `Evaluacion` | `EvaluacionId` | `DeclaracionDeConflicto` (VO); `NotaDeCriterio` (VO, lista) | Ciclo de estados Asignada → En borrador → Enviada / Anulada; declaración antes de ver el expediente; envío solo completo y en rango; Enviada inmodificable; Anulada no se envía. | **Una por par postulación–evaluador**, para que dos evaluadores que envían a la vez no compitan por la misma versión (CA-18.6). |
| `Ranking` | `CicloId` (1 ranking por ciclo) | `PosicionEnRanking` (entidad); `CasoLimite` (entidad); `LineaDeCorte` (VO) | Preliminar → Emitido; no se emite con discrepancias o casos límite sin resolver; Emitido inmodificable; no se seleccionan más postulaciones que cupos ni más monto que presupuesto. | El orden, el corte y los casos límite se deciden juntos. |
| `ListaDeEspera` | `CicloId` | `EntradaDeListaDeEspera` (entidad); `Vigencia` (VO) | Orden del ranking; un solo propuesto pendiente por cupo liberado; cerrada no propone; cierre idempotente. | Nace del ranking emitido (inmutable), pero cambia durante semanas: separarla evita bloquear el ranking. |

## Diagrama de agregados y referencias por ID

```mermaid
flowchart TB
  CE["ComiteEvaluador · raíz identificada por ProgramaId"]
  CIC["CicloDeEvaluacion · raíz identificada por CicloId"]
  EVA["Evaluacion · raíz identificada por EvaluacionId"]
  RAN["Ranking · raíz identificada por CicloId"]
  LE["ListaDeEspera · raíz identificada por CicloId"]

  MIE["MiembroDelComite · entidad interna"]
  RUB["Rubrica · entidad interna"]
  CRIT["Criterio · entidad interna"]
  PER["PeriodoDeRevision · VO"]
  EXC["ExcepcionDeEvaluadorUnico · VO"]
  NOTA["NotaDeCriterio · VO"]
  DEC["DeclaracionDeConflicto · VO"]
  POSR["PosicionEnRanking · entidad interna"]
  CASO["CasoLimite · entidad interna"]
  ENT["EntradaDeListaDeEspera · entidad interna"]

  CE -->|"contiene"| MIE
  CIC -->|"contiene"| RUB
  RUB -->|"contiene"| CRIT
  CIC -->|"contiene"| PER
  CIC -->|"contiene"| EXC
  EVA -->|"contiene"| NOTA
  EVA -->|"contiene"| DEC
  RAN -->|"contiene"| POSR
  RAN -->|"contiene"| CASO
  LE -->|"contiene"| ENT

  CE -.->|"ProgramaId"| CIC
  CIC -.->|"CicloId"| EVA
  CIC -.->|"CicloId"| RAN
  CIC -.->|"CicloId"| LE
  CE -.->|"ProgramaId y UsuarioId de miembros"| EVA
  EVA -.->|"PostulacionId y PostulanteId consolidados"| RAN
  RAN -.->|"Ranking Emitido conforma la lista con ParaListaDeEspera"| LE
```
