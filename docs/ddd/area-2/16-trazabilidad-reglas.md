# 16 · Trazabilidad: reglas → dónde se protegen

| Regla | Enunciado | Dónde vive |
|---|---|---|
| RN-02 | Quien tiene conflicto no evalúa ni decide; la declaración es previa | `Evaluacion.PuedeVerExpediente`, `ServicioDeAsignacion`, `Ranking.ResolverCasoLimite` / `ResolverDiscrepanciaPorDecision` con `ConflictosDelDecisor` |
| RN-03 | Toda decisión queda en bitácora con actor, fecha, justificación; no se edita | Cada método registra su evento; la unidad de trabajo escribe la bitácora del servicio (solo inserción) en la misma transacción, y el Área 6 la consolida (D-A2-03). `Justificacion` obligatoria en excepciones, discrepancias y casos límite |
| RN-06a | Pesos suman exactamente 100 | `Rubrica.Validar` + `Peso` |
| RN-06b | Rúbrica no se modifica iniciada la evaluación | `CicloDeEvaluacion.DefinirCriterios` falla si `Congelada` |
| RN-07 | Al menos dos evaluaciones independientes, salvo excepción | `ServicioDeAsignacion`, `CicloDeEvaluacion.MinimoDeEvaluacionesPara`, `CerrarPeriodoDeRevision` |
| RN-08 | Ceguera entre evaluadores hasta el cierre | `PoliticaDeVisibilidad` (+ el evento `EvaluacionEnviada` no lleva notas) |
| RN-09 | Ranking por puntaje consolidado respetando cupo y presupuesto | `ServicioDeConsolidacion`, `PoliticaDeLineaDeCorte`, `Ranking.ResolverCasoLimite` |
| RN-10 | Elegibles no otorgados por cupo quedan en lista de espera | `ListaDeEspera.Conformar` |
| RN-26 | Un solo estado a la vez, sin saltar etapas | Contexto de Postulación (A1); este contexto nunca cambia el estado directamente |
| RD-06 | La 1.ª asignación inicia la evaluación y congela la rúbrica | `CicloDeEvaluacion.RegistrarAsignacion` |
| RD-07 | Anulada no cuenta para el mínimo ni para el consolidado | `Evaluacion.EsValida`, `ServicioDeConsolidacion` |
| RD-08 | Bajo el puntaje mínimo no entra a la lista de espera | `PoliticaDeLineaDeCorte`, `Ranking.Emitir` |
| RD-37 | Agregar a un miembro ya activo no lo duplica; agregar a un miembro inactivo lo reactiva conservando su historial (HU-14) | `ComiteEvaluador.AgregarMiembro` |
| RD-38 | Desactivar al miembro que es la jefatura deja el comité sin jefatura (HU-14) | `ComiteEvaluador.DesactivarMiembro` |
| RD-39 | Desactivar a un miembro solo anula sus evaluaciones Asignadas o En borrador del programa de ese comité; las de otros programas y las Enviadas no cambian (HU-14) | manejador `AnularEvaluacionesDelMiembroDesactivado` |
| D-06 | El sistema propone, el coordinador emite | `ListaDeEspera.ProponerSiguiente` no crea ofertas |

**Prueba de aceptación ↔ prueba unitaria:** cada CA con números del `spec.md` se convierte en una prueba de dominio sin base de datos. Mínimo:

| CA | Prueba |
|---|---|
| CA-14.1 | Comité nuevo + 1 miembro interno y 1 externo → 2 activos y 2 `MiembroAgregadoAlComite` |
| CA-14.2 | 1 miembro activo → `CumpleMinimoDeMiembros` = false (advertencia, no bloquea) |
| CA-14.3 | Jefatura A, se designa B → solo B es jefatura; `JefaturaDelComiteDesignada` con jefatura anterior A |
| CA-14.4 | Miembro con 1 Asignada y 1 Enviada, se desactiva → Asignada pasa a Anulada, Enviada se conserva |
| CA-14.5 | Coordinador no responsable del programa → acceso negado (403), comité sin cambios (prueba de API) |
| CA-15.1 / 15.2 / 15.3 | `Rubrica` con pesos 40-40-20 queda Vigente; 40-40-15 falla con "Suma actual: 95%"; rango 10–5 falla |
| CA-18.1 | Notas 8, 6, 10 (rango 0–10, pesos 40-40-20) → `Puntaje` 76,00 |
| CA-20.1 | 76,00 y 82,00 Enviadas + 40,00 Anulada → consolidado 79,00 |
| CA-20.3 / 20.4 | Cupo 2 → corte en posición 2; cupo 5, presupuesto 3.000, becas de 1.000 → corte en posición 3 |
| CA-21.1 / 21.2 / 21.3 | Umbral 20: 85-60 marca (25,00); 80-60 no marca; 70-75-95 marca (25,00) |
| CA-22.1 | 85, 60 + adicional 70 → 71,67 y sin marca |
| CA-23.4 | Presupuesto 800, siguiente 1.000, posterior 700 elegida → 700 dentro, 1.000 primera en lista |
| CA-24.4 | Liberado 800, lista [1.000, 700] → se propone la de 700 |
