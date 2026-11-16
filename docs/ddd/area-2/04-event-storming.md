# 04 · Event Storming del área

*Eventos en pasado, ordenados en el tiempo. De los grupos salen los agregados.*

```
tiempo ──────────────────────────────────────────────────────────────────────────────────────────►

[ComiteEvaluador]          [CicloDeEvaluacion]                    [Evaluacion]
MiembroAgregadoAlComite    RubricaGuardada                        EvaluadorAsignado
JefaturaDelComiteDesignada RubricaModificada                      DeclaracionSinConflictoRegistrada
MiembroDesactivadoDelComite RubricaCongelada  ◄─ 1.ª asignación   ConflictoDeInteresDeclarado
                           ExcepcionDeEvaluadorUnicoAutorizada    EvaluacionAnulada
                           PeriodoDeRevisionCerrado               EvaluacionEnviada
                                                                  EvaluacionAdicionalSolicitada

[Ranking]                                       [ListaDeEspera]
RankingConsolidado                              ListaDeEsperaConformada
DiscrepanciaDetectada                           PostulanteDeListaDeEsperaPropuesto
DiscrepanciaResuelta                            ListaDeEsperaCerrada
CasoLimiteResuelto
RankingEmitido
                                                (en Área 1: PostulacionRechazada)
```

**Dudas que aparecieron y cómo se resolvieron** (puntos calientes del Event Storming):

| Duda | Resolución |
|---|---|
| ¿"En discrepancia" y "En lista de espera" son estados de la postulación? | **No.** El PRD fija los 7 estados. La discrepancia es una marca en la posición del ranking; la lista de espera, una posición numerada. La postulación sigue En evaluación (CA-21.5, CA-24.2). |
| ¿Cuándo "comienza la evaluación" para congelar la rúbrica? | Con la primera asignación de evaluadores del ciclo (RD-06). |
| ¿Quién cambia la postulación a Rechazada? | El contexto de Postulación, reaccionando a eventos de este contexto. |
| ¿El ranking reserva presupuesto? | No. Solo consulta el disponible; la reserva la hace la carta de otorgamiento (Área 3). |

