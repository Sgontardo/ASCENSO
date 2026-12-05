# 13 · Eventos de dominio

*Nombre en pasado · inmutables · llevan los datos de lo ocurrido · quien publica no sabe quién escucha.* Implementados como `record ... : IEventoDeDominio`. El agregado los **registra**; la unidad de trabajo, en la misma transacción del cambio, escribe por cada uno una fila de **bitácora** y un mensaje de **outbox**, que el despachador entrega después (D-A2-03, D-A2-09). En la columna "Quién reacciona", "Auditoría" significa que el Área 6 consolida la bitácora del servicio.

## Eventos que publica este contexto

| Evento | Agregado | Datos | Quién reacciona |
|---|---|---|---|
| `MiembroAgregadoAlComite` | ComiteEvaluador | ProgramaId, UsuarioId, Tipo | Comunicaciones (aviso al miembro), Auditoría |
| `MiembroDesactivadoDelComite` | ComiteEvaluador | ProgramaId, UsuarioId | **Este contexto**: anula sus evaluaciones Asignadas/En borrador · Comunicaciones · Auditoría |
| `JefaturaDelComiteDesignada` | ComiteEvaluador | ProgramaId, UsuarioId, JefaturaAnterior? | Auditoría |
| `RubricaGuardada` / `RubricaModificada` | CicloDeEvaluacion | CicloId, criterios, pesos, rangos, umbral, mínimo | Auditoría |
| `RubricaCongelada` | CicloDeEvaluacion | CicloId, fecha | Auditoría |
| `EvaluadorAsignado` | Evaluacion | EvaluacionId, ProgramaId, CicloId, PostulacionId, EvaluadorId, FechaLimite | Comunicaciones (aviso + fecha límite; agrupa por evaluador, decisión 38 de 18), Auditoría |
| `ExcepcionDeEvaluadorUnicoAutorizada` | CicloDeEvaluacion | CicloId, ProgramaId, PostulacionId, Justificacion, CoordinadorId | Auditoría |
| `DeclaracionSinConflictoRegistrada` | Evaluacion | EvaluacionId, ProgramaId, CicloId, PostulacionId, EvaluadorId, fecha | Auditoría |
| `ConflictoDeInteresDeclarado` | Evaluacion | EvaluacionId, ProgramaId, CicloId, PostulacionId, PostulanteId, EvaluadorId, Causa, Explicacion | Solo **Auditoría**: la causa y la explicación no van en la alerta al coordinador (RD-61) |
| `EvaluacionAnulada` | Evaluacion | EvaluacionId, ProgramaId, PostulacionId, EvaluadorId, Motivo (`Conflicto` / `MiembroDesactivado`) — sin explicación | **Comunicaciones** (alerta "requiere reasignación" al coordinador, RD-61) · **Este contexto**: bandeja "Requiere reasignación" · Auditoría |
| `EvaluacionEnviada` | Evaluacion | EvaluacionId, ProgramaId, CicloId, PostulacionId, EvaluadorId, Puntaje, fecha (**sin notas ni comentarios**, RN-08, RD-69) | Auditoría. Guardar el borrador no registra evento (RD-65) |
| `PeriodoDeRevisionCerrado` | CicloDeEvaluacion | CicloId, ProgramaId, CoordinadorId, Evaluadores (los que tienen Enviadas en el ciclo, RD-79), fecha | Comunicaciones (aviso a cada evaluador), Auditoría |
| `FechaLimiteDeRevisionVencida` | CicloDeEvaluacion | CicloId, ProgramaId, FechaLimite, Pendientes, fecha — una vez por ciclo (RD-78), actor Sistema | Comunicaciones (alerta al coordinador, HU-19 FA-3), Auditoría |
| `RankingConsolidado` | Ranking | CicloId, ProgramaId, cantidad de posiciones, línea de corte propuesta, cantidad de discrepancias y casos límite, `Discrepancias` (`ResumenDeDiscrepancia`: PostulacionId, NombreDelPostulante, Diferencia, Umbral; RD-88, RD-89) | **Comunicaciones** (una única alerta al coordinador si `Discrepancias` no está vacía, HU-21 CA-21.4), Auditoría |
| `DiscrepanciaDetectada` | Ranking | CicloId, ProgramaId, PostulacionId, puntajes, diferencia, umbral | **Auditoría** (bitácora detallada por postulación, HU-21 paso 4; no dispara alerta individual para garantizar una sola alerta en CA-21.4) |
| `EvaluacionAdicionalSolicitada` | Evaluacion | EvaluacionId, ProgramaId, CicloId, PostulacionId, EvaluadorId, FechaLimite | Comunicaciones (aviso al miembro con fecha propia), Auditoría |
| `EvaluacionAdicionalVencida` | Evaluacion | ProgramaId, CicloId, PostulacionId, EvaluacionId, EvaluadorId, FechaLimite — una vez por evaluación (RD-94), actor Sistema | Comunicaciones (alerta al coordinador, HU-22 FA-4), Auditoría |
| `DiscrepanciaResuelta` | Ranking | CicloId, ProgramaId, PostulacionId, Forma (`EvaluacionAdicional` / `DecisionJustificada`), Justificacion?, EvaluacionAdicionalId?, ActorId | Auditoría |
| `CasoLimiteResuelto` | Ranking | CicloId, ProgramaId, CasoLimiteId, Tipo, DecisorId, RolDecisor, PostulacionesInvolucradas, Seleccionadas, Justificaciones, OrdenListaDeEspera, OcurridoEn | Auditoría (**sin notificaciones**, HU-23 CA-23.6) |
| `RankingEmitido` | Ranking | CicloId, ProgramaId, CoordinadorId, línea de corte, cupo y presupuesto usados, seleccionadas, lista de espera (orden), rechazadas por mínimo, vigencia | **Otorgamiento** (seleccionadas) · **Postulación** (rechaza las bajo mínimo) · **este contexto** (conforma atómicamente `ListaDeEspera` en `EmitirRanking`, RD-102) · Comunicaciones · Auditoría |
| `PostulacionRechazada` | Ranking / ListaDeEspera | CicloId, ProgramaId, PostulacionId, PostulanteId, PuntajeConsolidado, `PuntajeMinimo?`, `Motivo` (`"Puntaje consolidado por debajo del puntaje mínimo de aprobación"` en HU-20 o `"No otorgada por falta de cupo o presupuesto"` en HU-25, RD-109), OcurridoEn | **Postulación** (pasa a Rechazada respetando RN-26) · **Comunicaciones** (correo al postulante con resultado y motivo, CA-25.2) · Auditoría |
| `ListaDeEsperaConformada` | ListaDeEspera | CicloId, ProgramaId, VigenciaHasta, Entradas (`PostulacionId`, `PostulanteId`, `NombreDelPostulante`, `Posicion`, `PuntajeConsolidado`, `MontoEstimado`), OcurridoEn | Comunicaciones (aviso de posición y vigencia a cada postulante, CA-24.6), Auditoría |
| `PostulanteDeListaDeEsperaPropuesto` | ListaDeEspera | CicloId, ProgramaId, PostulacionId, PostulanteId, NombreDelPostulante, Posicion, PuntajeConsolidado, MontoEstimado, MontoLiberado, Motivo, OcurridoEn | Comunicaciones (aviso al coordinador, CA-24.3/CA-24.4), Otorgamiento (bandeja, D-06), Auditoría |
| `CupoReintegradoPorListaVacia` | ListaDeEspera | CicloId, ProgramaId, MontoLiberado, Motivo, OcurridoEn | Comunicaciones (aviso de reintegro al coordinador, HU-24 FA-1), Otorgamiento, Auditoría |
| `PresupuestoLiberadoInsuficienteParaListaDeEspera` | ListaDeEspera | CicloId, ProgramaId, MontoLiberado, PrimeraPostulacionId, MontoDeLaPrimera, Motivo, OcurridoEn | Comunicaciones (aviso al coordinador para caso límite, HU-24 FA-2), Auditoría |
| `ListaDeEsperaCerrada` | ListaDeEspera | CicloId, ProgramaId, VigenciaHasta, CantidadDeRechazadas, PostulacionesRechazadas, OcurridoEn — actor `Sistema` | Comunicaciones (resumen al coordinador con cantidad de rechazadas, HU-25), Auditoría |

> `PostulacionRechazada` se registra en Bitácora/Outbox de Evaluación con evolución retrocompatible (`RD-109`); el agregado `Postulacion` del Área 1 lo consume para ejecutar la transición de estado (`RN-26`).

## Eventos que consume este contexto

| Evento | Origen | Manejador en Evaluación |
|---|---|---|
| `PostulacionEnEvaluacion` | Postulación (A1) | `ProyectarPostulacionEnEvaluacion` → guarda la proyección local |
| `OfertaEmitida` | Otorgamiento (A3) | `RetirarDeListaDeEsperaAlEmitirOferta` → `ListaDeEspera.RegistrarOfertaEmitida` |
| `OfertaRechazada`, `OfertaExpirada` | Otorgamiento (A3) | `ProponerSiguienteAlLiberarseCupo` → `ListaDeEspera.ProponerSiguiente` |
| `BecaRevocada` | Seguimiento de becas (A5) | `ProponerSiguienteAlLiberarseCupo` → `ListaDeEspera.ProponerSiguiente` |
| `MiembroDesactivadoDelComite` | este contexto | `AnularEvaluacionesDelMiembroDesactivado` |

> `ConflictoDeCoordinadorDeclarado` (proyección local por evento) fue descartado en HU-22 en favor de consulta HTTP/ACL síncrona (`IConflictosDelCoordinador` hacia Área 7) para evitar proyecciones desactualizadas al decidir.
