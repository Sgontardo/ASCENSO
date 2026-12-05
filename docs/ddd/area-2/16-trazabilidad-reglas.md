# 16 · Trazabilidad: reglas → dónde se protegen

| Regla | Enunciado | Dónde vive |
|---|---|---|
| RN-02 | Quien tiene conflicto no evalúa ni decide; la declaración es previa | `Evaluacion.PuedeVerExpediente` / `DeclararConflicto` (HU-17), `ServicioDeAsignacion`, `Ranking.ResolverCasoLimite` / `ResolverDiscrepanciaPorDecision` con `ConflictosDelDecisor` |
| RN-03 | Toda decisión queda en bitácora con actor, fecha, justificación; no se edita | Cada método registra su evento; la unidad de trabajo escribe la bitácora del servicio (solo inserción) en la misma transacción, y el Área 6 la consolida (D-A2-03). `Justificacion` obligatoria en excepciones, discrepancias y casos límite |
| RN-06a | Pesos suman exactamente 100 | `CicloDeEvaluacion.GuardarRubrica` (`Rubrica.PesosNoSumanCien`) + `Peso` |
| RN-06b | Rúbrica no se modifica iniciada la evaluación | `CicloDeEvaluacion.GuardarRubrica` falla con `Rubrica.Congelada` si está Congelada |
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
| RD-40 | Una modificación inválida de una rúbrica Vigente se rechaza completa y la rúbrica conserva su versión Vigente anterior; no vuelve a Borrador (HU-15) | `CicloDeEvaluacion.GuardarRubrica` (valida todo antes de cambiar) + `TransaccionBehavior` revierte |
| RD-41 | No se registra la primera asignación si la rúbrica no está Vigente; la rúbrica se congela una sola vez (HU-15) | `CicloDeEvaluacion.RegistrarAsignacion` (`Ciclo.RubricaNoVigente`) |
| RD-42 | Nombre y descripción de cada criterio son obligatorios; el nombre es único en la rúbrica, sin distinguir mayúsculas ni espacios de los extremos (HU-15) | `CicloDeEvaluacion.GuardarRubrica` (`Rubrica.CriterioIncompleto`, `Rubrica.CriterioRepetido`) |
| RD-43 | Peso, límites del rango, umbral y puntaje mínimo admiten hasta 2 decimales; la suma de pesos se compara exacta (HU-15) | `Peso`, `RangoDePuntuacion`, `UmbralDeDiscrepancia`, `PuntajeMinimoDeAprobacion` |
| RD-44 | Guardar una rúbrica Vigente sin cambios no registra `RubricaModificada` (HU-15) | `CicloDeEvaluacion.GuardarRubrica` |
| RD-45 | Se ofrece copiar la rúbrica Vigente o Congelada del ciclo más reciente del mismo programa (criterios, pesos, rangos, umbral y mínimo); copiarla no cambia nada hasta guardar (HU-15) | consulta `ObtenerRubricaDelCicloAnterior` (`ILecturaDeRubricas`) |
| RD-46 | El ciclo debe pertenecer al programa indicado; si no, se responde como inexistente (404) (HU-15) | handlers de la rúbrica con `ICatalogoDeCiclos` (`Ciclo.NoEncontrado`) |
| RD-47 | La fecha límite de revisión es obligatoria en la primera asignación y debe ser futura; las asignaciones posteriores no la cambian (HU-16) | `FechaLimite` + `CicloDeEvaluacion.RegistrarAsignacion` (`Ciclo.FechaLimiteRequerida`, `Ciclo.FechaLimiteNoFutura`) |
| RD-48 | Solo se asignan postulaciones del ciclo que están En evaluación (HU-16) | handler `AsignarEvaluadores` con `ICatalogoDePostulaciones` (`Asignacion.PostulacionNoEnEvaluacion`) |
| RD-49 | La asignación por lote es atómica: si una postulación falla, no se asigna ninguna (HU-16) | handler `AsignarEvaluadores` devuelve el primer `Error` + `TransaccionBehavior` no confirma |
| RD-50 | Un evaluador no tiene dos evaluaciones de la misma postulación, aunque la anterior esté Anulada; los repetidos se omiten (HU-16 FA-6) | `ServicioDeAsignacion` + índice único (`postulacion_id`, `evaluador_id`) |
| RD-51 | El servidor rechaza a un evaluador no disponible (inactivo, no miembro o con conflicto) aunque llegue directo a la API (HU-16) | `ServicioDeAsignacion.Asignar` (`Asignacion.EvaluadorNoDisponible`) |
| RD-52 | Un conflicto declarado con un postulante excluye al miembro de todas las postulaciones de ese postulante en el mismo ciclo (HU-16, CA-17.5) | `IEvaluacionRepository.MiembrosConConflictoCon(postulanteId, cicloId)` + `ServicioDeAsignacion` |
| RD-53 | La excepción de evaluador único se pide solo si la postulación quedaría con una válida; es una por postulación y ciclo; con ella el mínimo es 1 (HU-16 FA-1) | `ServicioDeAsignacion.Asignar` + `CicloDeEvaluacion.AutorizarEvaluadorUnico` / `MinimoDeEvaluacionesPara` |
| RD-54 | "Requiere reasignación" marca la postulación con alguna Anulada y válidas por debajo de su mínimo; desaparece al reasignar (HU-16 FA-3) | consulta `ObtenerBandejaDeAsignacion` y `ILecturaDeEvaluaciones.QueRequierenReasignacion` |
| RD-55 | No se asigna con el periodo de revisión Cerrado (HU-16 precondiciones) | `CicloDeEvaluacion.RegistrarAsignacion` (`Ciclo.PeriodoDeRevisionCerrado`) |
| RD-56 | Solo el evaluador asignado declara sobre su evaluación y ve su expediente; para otros usuarios la evaluación no existe (404) (HU-17) | handlers del evaluador (`Evaluacion.NoEncontrado`) + política `EvaluadorDelComite` |
| RD-57 | La declaración sin conflicto se registra una sola vez; repetirla no cambia la fecha ni registra otro evento (HU-17) | `Evaluacion.DeclararSinConflicto` |
| RD-58 | La declaración con conflicto es definitiva: la evaluación Anulada no admite nuevas declaraciones (HU-17) | `Evaluacion.DeclararSinConflicto / DeclararConflicto` (`Evaluacion.Anulada`) |
| RD-59 | La explicación del conflicto es obligatoria para cualquier causa, hasta 1000 caracteres (HU-17 FA-3) | `Justificacion` + handler `DeclararConflictoDeInteres` (`Evaluacion.ExplicacionRequerida`) |
| RD-60 | La bandeja del evaluador muestra sus evaluaciones no Anuladas de todos sus programas; antes de declarar solo nombre, universidad y carrera (HU-17) | consulta `ObtenerMiBandeja` (`ILecturaDeEvaluaciones.DelEvaluador`) |
| RD-61 | La alerta de reasignación al Coordinador no incluye la causa ni la explicación del conflicto; quedan solo en la bitácora (HU-17) | la alerta sale de `EvaluacionAnulada` (sin explicación); `ConflictoDeInteresDeclarado` es solo de auditoría |
| RD-62 | El vencimiento de la fecha límite no impide declarar; solo el periodo de revisión cerrado (HU-17 FA-5) | `Evaluacion.DeclararSinConflicto / DeclararConflicto` (`Evaluacion.RevisionCerrada`) |
| RD-63 | Guardar o enviar la evaluación exige la declaración sin conflicto, igual que ver el expediente (HU-18 precondiciones) | `Evaluacion.GuardarBorrador / Enviar` (`Evaluacion.DeclaracionPendiente`) |
| RD-64 | El borrador admite notas parciales, pero toda puntuación ingresada debe estar en el rango de su criterio y ser de un criterio de la rúbrica (HU-18 FA-1, CA-18.3) | `Rubrica.VerificarNotas(exigirCompletas: false)` (`Evaluacion.PuntuacionFueraDeRango`, `Evaluacion.CriterioDesconocido`) |
| RD-65 | Cada guardado reemplaza el borrador completo y pasa a En borrador; no registra evento en la bitácora del negocio (HU-18 FA-1) | `Evaluacion.GuardarBorrador` |
| RD-66 | El envío lleva todas las notas y puede hacerse desde Asignada; un envío rechazado no guarda nada (HU-18 FA-2, CA-18.2) | `Evaluacion.Enviar` (valida todo antes de cambiar) + `TransaccionBehavior` |
| RD-67 | La puntuación admite hasta 2 decimales; el comentario se recorta, no puede ser solo espacios y admite hasta 2000 caracteres (HU-18) | `Comentario` + validador de `GuardarBorradorDeEvaluacion` / `EnviarEvaluacion` |
| RD-68 | La fecha límite vencida no impide guardar ni enviar; solo el periodo de revisión cerrado (HU-18 FA-4) | `Evaluacion.GuardarBorrador / Enviar` (`Evaluacion.RevisionCerrada`) |
| RD-69 | El evaluador ve solo sus notas y su puntaje; con la revisión abierta nunca los de otros evaluadores; `EvaluacionEnviada` no lleva notas (RN-08, CA-18.4) | consultas del evaluador filtradas por dueño (`ILecturaDeEvaluaciones.NotasDe`) + `EvaluacionEnviada` |
| RD-70 | Dos envíos de la misma evaluación se serializan: el segundo responde "ya fue enviada" (HU-18 FA-5) | `IEvaluacionRepository.ObtenerParaModificar` (`FOR UPDATE`) + `Evaluacion.Enviar` (`Evaluacion.YaEnviada`) |
| RD-71 | Solo cuentan las postulaciones En evaluación del ciclo según el Área 1; las evaluaciones de las demás no impiden el cierre (HU-19) | handler `CerrarPeriodoDeRevision` / `ObtenerAvanceDeRevision` con `ICatalogoDePostulaciones` |
| RD-72 | Pendientes = Asignadas o En borrador (no Anuladas); se informan antes que los mínimos, con postulación y evaluador (HU-19 FA-1) | `CicloDeEvaluacion.CerrarPeriodoDeRevision` (`Ciclo.EvaluacionesPendientes`) |
| RD-73 | Una postulación En evaluación sin evaluaciones impide el cierre y se marca Sin evaluaciones asignadas (HU-19 FA-2) | `CicloDeEvaluacion.CerrarPeriodoDeRevision` (`Ciclo.PostulacionesBajoMinimo`) + `AvanceDePostulacion.SinEvaluaciones` |
| RD-74 | El cierre es definitivo; cerrar otra vez o sin haber iniciado se rechaza (HU-19) | `CicloDeEvaluacion.CerrarPeriodoDeRevision` (`Ciclo.PeriodoDeRevisionCerrado`, `Ciclo.RevisionNoIniciada`) |
| RD-75 | Tras el cierre, el evaluador con su evaluación Enviada ve con nombre las demás Enviadas de esa postulación; propia Anulada → 403; ajena → 404 (HU-19 CA-19.3, CA-19.4) | `PoliticaDeVisibilidad.PuedeVerPuntuacionesCruzadas` + consulta `ObtenerPuntuacionesDelComite` |
| RD-76 | El Coordinador ve solo cantidades por estado hasta el cierre y todas las puntuaciones después (HU-19 CA-19.6) | `PoliticaDeVisibilidad.CoordinadorPuedeVerPuntuaciones` + consulta `ObtenerAvanceDeRevision` |
| RD-77 | El cierre y la asignación toman el ciclo con FOR UPDATE; el cierre nunca ve un avance desactualizado (HU-19) | `ICicloDeEvaluacionRepository.ObtenerParaModificar` en `CerrarPeriodoDeRevision` y `AsignarEvaluadores` |
| RD-78 | La alerta de fecha límite vencida con pendientes se registra una vez por ciclo; el periodo no se cierra solo (HU-19 FA-3) | `CicloDeEvaluacion.RegistrarVencimientoDeLaRevision` + proceso `AlertarRevisionesVencidas` (Hangfire) |
| RD-79 | El cierre notifica a los evaluadores con evaluaciones Enviadas en el ciclo (HU-19 paso 9) | `PeriodoDeRevisionCerrado.Evaluadores` → Área 6 |
| RD-80 | `Dinero` usa moneda única de la Fundación (alineado con `D-A3-11`), `decimal` no-negativo con máximo 2 decimales (HU-20) | `Dinero` (`Domain/Comun`) |
| RD-81 | La consolidación opera solo sobre postulaciones En evaluación del ciclo según Área 1, usando solo evaluaciones Enviadas (HU-20, RD-07) | `ConsolidarEvaluaciones` + `ServicioDeConsolidacion` |
| RD-82 | Las postulaciones bajo el puntaje mínimo de aprobación se marcan `BajoPuntajeMinimo` antes de recorrer cupo y presupuesto; no consumen cupo ni entran a lista de espera (HU-20 CA-20.6, RD-08) | `PoliticaDeLineaDeCorte` + `Ranking.Emitir` |
| RD-83 | Empates fuera de la línea de corte se ordenan de forma determinística por `RecibidaEn` ascendente; empates en el corte (2+ postulaciones) crean `CasoLimite` de tipo `Empate` que bloquea `Emitir` (HU-20 FA-3) | `ServicioDeConsolidacion` + `PoliticaDeLineaDeCorte` + `Ranking.Emitir` |
| RD-84 | `PresupuestoInsuficiente` (FA-4) es un caso límite informativo/opcional que no bloquea `Emitir`; `SinCupoNiPresupuesto` (FA-5) ubica el corte en 0 con alerta sin crear caso límite bloqueante (HU-20) | `PoliticaDeLineaDeCorte` + `Ranking.PuedeEmitirse` |
| RD-85 | Consolidar sobre `Preliminar` recalcula (FA-6) y sobre `Emitido` se rechaza (CA-20.7); la vigencia de la lista de espera al emitir debe ser futura (HU-20) | `Ranking.Recalcular` + `Ranking.Emitir` + `VigenciaDeListaDeEspera` |
| RD-86 | Consolidación y emisión consultan Área 1 y Área 3 fuera del bloqueo y se serializan con `FOR UPDATE` sobre el ciclo (HU-20) | `ConsolidarEvaluaciones` + `EmitirRanking` |
| RD-87 | Recálculo selectivo: solo las discrepancias resueltas por `DecisionJustificada` (`Discrepancia.EsDecisionJustificada`) se conservan sin reevaluar; las de `EvaluacionAdicional` se reevalúan con los puntajes vigentes (HU-21 FA-3) | `Discrepancia` + `ServicioDeConsolidacion` + `Ranking.Recalcular` |
| RD-88 | `RankingConsolidado.Discrepancias` publica en outbox el resumen completo y coherente con `DiscrepanciaDetectada` (sin notas ni puntajes individuales) para enviar una única alerta por consolidación si hay pendientes (HU-21 CA-21.4) | `Ranking.AplicarConsolidacion` + `RankingConsolidado` |
| RD-89 | Compatibilidad hacia atrás de `RankingConsolidado`: ausencia del campo `discrepancias` o valor `null` deserializa a lista vacía no nula (HU-21) | `RankingConsolidado` |
| RD-90 | `EnDiscrepancia` es marca derivada de `TieneDiscrepanciaSinResolver`, sin columna en PostgreSQL ni transición de estado en Postulación (HU-21 CA-21.5) | `PosicionEnRanking` + `PosicionEnRankingDto` |
| RD-91 | Solo una adicional HU-22 puede declarar, guardar y enviar con revisión Cerrada hasta su `FechaLimiteAdicional`; una ordinaria sigue bloqueada y una adicional `Enviada` no admite declaraciones (HU-22) | `Evaluacion.AdmiteDeclaracion / AdmiteRegistrarNotas` |
| RD-92 | Al enviarse a tiempo una adicional asignada, resuelve la discrepancia en esa misma operación aunque el rango siga sobre el umbral; una consolidación posterior la reevalúa por RD-87 (HU-22 CA-22.1) | `Ranking.RecalcularYResolverPorEvaluacionAdicional` |
| RD-93 | Mientras haya una adicional vigente (`FechaLimiteAdicional > ahora`), no se permite otra adicional ni confirmación justificada; se valida en dominio con `FOR UPDATE` sobre el ciclo (HU-22) | `EvaluacionAdicionalVigente` + `Ranking.AsegurarResolucionPendiente` |
| RD-94 | El vencimiento sin envío no crea un estado `Vencida` ni reabre la revisión: avisa una vez por evaluación (`EvaluacionAdicionalVencida`) y vuelve a habilitar ambas vías de resolución (HU-22 FA-4) | `Evaluacion.RegistrarVencimientoAdicional` + `AlertarEvaluacionesAdicionalesVencidas` |
| RD-95 | En el envío adicional que recalcula y resuelve, `RankingConsolidado`, su resumen y `DiscrepanciaDetectada` se emiten tras resolver, sin alertar esa postulación (HU-22) | `Ranking.RecalcularYResolverPorEvaluacionAdicional` |
| RD-96 | En `Empate`, `CuposEnDisputa` (`N`) nunca supera ni `cupoRestante` ni la cantidad máxima de empatados que caben juntos en `PresupuestoRestante`; el decisor elige exactamente `N` con justificación no vacía por cada una (HU-23 CA-23.1 a CA-23.3) | `PoliticaDeLineaDeCorte` + `Ranking.ResolverCasoLimite` |
| RD-97 | En `PresupuestoInsuficiente`, el decisor puede dejar el cupo sin asignar (con justificación general) o elegir `1..cupoRestante` posteriores de `ListaDeEspera` que quepan juntas en presupuesto (cada una justificada); las que no cupieron quedan primeras en `ListaDeEspera` (HU-23 FA-1, CA-23.4) | `Ranking.ResolverCasoLimite` |
| RD-98 | Al resolver un caso límite, las seleccionadas pasan a `DentroDelCorte`, las no seleccionadas encabezan `ListaDeEspera` en el orden indicado, se renumeran posiciones y se recalcula `LineaDeCorte`; `Recalcular` (FA-6) reconstruye casos límite si cambian las condiciones (HU-23) | `Ranking.ResolverCasoLimite` + `CalcularYReemplazar` |
| RD-99 | Solo el Coordinador responsable del programa o la Jefatura activa del comité (`JefaturaId` en HU-14), con JWT y `amr: otp`, pueden consultar `GET /ranking` y resolver casos límite; un miembro sin jefatura recibe 403 (HU-23 CA-23.5) | `CoordinadorOJefaturaDelComite` + `ResolutorDeDecisor` |
| RD-100 | El decisor no puede tener conflicto con ninguno de los postulantes involucrados ni seleccionados (Área 7 para Coordinador; conflictos del ciclo en `Evaluacion` para Jefatura); con conflicto se rechaza con 403 para que decida el otro rol (HU-23 FA-4) | `ResolutorDeConflictosDelDecisor` + `Ranking.ResolverCasoLimite` |
| RD-101 | `ResolverCasoLimite` consulta ciclo y conflictos externos fuera del bloqueo y toma `CicloDeEvaluacion` con `FOR UPDATE` en la misma transacción (HU-23) | `ResolverCasoLimiteHandler` |
| RD-102 | `EmitirRanking` conforma atómicamente `ListaDeEspera` con `ParaListaDeEspera` (`1, 2, 3…`) y registra `ListaDeEsperaConformada` con entradas y vigencia para `CA-24.6`, sin cambiar el estado `En evaluación` (`CA-24.2`) | `EmitirRankingHandler` + `ListaDeEspera.Conformar` |
| RD-103 | `ProponerSiguiente` solo evalúa entradas `EnEspera` por orden ascendente eligiendo la primera con `MontoEstimado <= montoLiberado`; una `Propuesta` no se salta ni se autoasigna (`CA-24.3`–`CA-24.5`, `FA-5`, `D-06`) | `ListaDeEspera.ProponerSiguiente` |
| RD-104 | `RegistrarOfertaEmitida` pasa la entrada a `Llamada` conservando posiciones relativas de las restantes y es idempotente si la postulación no estaba en la lista (HU-24 paso 7) | `ListaDeEspera.RegistrarOfertaEmitida` |
| RD-105 | Lista vencida/cerrada (`hoy >= Vigencia.Hasta`) no propone (`FA-3`, `CA-25.1`); sin `EnEspera` registra `CupoReintegradoPorListaVacia` (`FA-1`); sin entrada que quepa registra `PresupuestoLiberadoInsuficienteParaListaDeEspera` (`FA-2`) | `VigenciaDeListaDeEspera.Vencio` + `ListaDeEspera.ProponerSiguiente` + `ListaDeEspera.Cerrar` |
| RD-106 | `ProponerSiguienteAlLiberarseCupo` y `RetirarDeListaDeEsperaAlEmitirOferta` verifican `eventos_procesados` (`EventoId, Manejador`) y toman `FOR UPDATE` sobre el ciclo antes de mutar `ListaDeEspera` | `ProponerSiguienteAlLiberarseCupo` + `RetirarDeListaDeEsperaAlEmitirOferta` |
| RD-107 | `GET /lista-de-espera` exige `Coordinador` + `amr: otp` + programa a cargo (`FA-4`, `RD-46`); `/api/evaluacion/integracion/eventos/...` exige política `IntegracionDeEventos` (`Integracion`, o `Coordinador` + `amr: otp`) | `ListaDeEsperaController` + `IntegracionEventosController` |
| RD-108 | Al cerrar por vencimiento (`hoy >= Vigencia.Hasta`), solo `EnEspera` y `Propuesta` pasan a `Rechazada`; `Llamada` permanece intacta (`CA-25.3`, `FA-2`) y `ProponerSiguiente` rechaza futuros llamados (`CA-25.4`) | `ListaDeEspera.Cerrar` + `EntradaDeListaDeEspera.MarcarRechazada` |
| RD-109 | `PostulacionRechazada` conserva nombre único en `SerializadorDeEventos` con `PuntajeMinimo?` y `Motivo` retrocompatibles (default HU-20; literal `"No otorgada por falta de cupo o presupuesto"` en HU-25); `Cerrar` emite `ListaDeEsperaCerrada` + `PostulacionRechazada` por rechazada hacia bitácora y outbox sin tocar Postulación (`RN-26`) | `PostulacionRechazada` + `ListaDeEsperaCerrada` + `ListaDeEspera.Cerrar` |
| RD-110 | `ListaDeEspera.Cerrar` es idempotente si `EstaCerrada` y rechaza cierre anticipado (`AunVigente`); cada ciclo se procesa en transacción propia para reanudar sin duplicar (`FA-3`) | `ListaDeEspera.Cerrar` + `CerrarListaDeEsperaVencida` |
| RD-111 | `TrabajoCerrarListasDeEsperaVencidas` (`Cron.Hourly()`, Hangfire) ejecuta como actor `Sistema` tomando `FOR UPDATE` sobre `CicloDeEvaluacion` sin endpoint HTTP nuevo (`RF-26`) | `TrabajoCerrarListasDeEsperaVencidas` + `CerrarListaDeEsperaVencidaHandler` |
| RD-112 | `ListaDeEsperaDto` agrega `Rechazadas` separada de `Entradas` (pendientes) y `Llamadas`; cerrada muestra `Estado = "Cerrada"` y `Entradas = []` | `ListaDeEsperaDto` + `LecturaDeListaDeEspera` |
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
| CA-15.4 | Rúbrica Vigente + `RegistrarAsignacion` → Congelada y `RubricaCongelada` |
| CA-15.5 | Rúbrica Congelada + cambiar un peso → `Rubrica.Congelada`, sin cambios ni eventos |
| CA-15.6 | Token con rol `AdministradorFinanciero` → acceso negado (403), rúbrica sin cambios (prueba de API) |
| CA-16.1 | Dos evaluadores activos sin conflicto → dos `Evaluacion` Asignadas y dos `EvaluadorAsignado` con la fecha límite |
| CA-16.2 | Un evaluador sin justificación → `Asignacion.JustificacionRequerida` y ninguna evaluación |
| CA-16.3 | Un evaluador con "Comité reducido por licencia de un miembro" → una Asignada y `ExcepcionDeEvaluadorUnicoAutorizada` (bitácora, prueba de integración) |
| CA-16.4 | Miembro con evaluación Anulada por conflicto del mismo postulante en el ciclo → no está en `EvaluadoresDisponibles` |
| CA-16.5 | Rúbrica Vigente + primera `RegistrarAsignacion(fecha)` → Congelada y periodo Abierto con esa fecha |
| CA-16.6 | Una Anulada por conflicto y una válida → `RequiereReasignacion` = true en la bandeja |
| CA-17.1 | Asignada sin declaración → `PuedeVerExpediente` = false; el expediente responde `Evaluacion.DeclaracionPendiente` |
| CA-17.2 | `DeclararSinConflicto` → `PuedeVerExpediente` y `DeclaracionSinConflictoRegistrada` (bitácora con evaluador, postulación, fecha) |
| CA-17.3 | `DeclararConflicto` por parentesco → Anulada (motivo Conflicto) + `ConflictoDeInteresDeclarado` + `EvaluacionAnulada` |
| CA-17.4 | Enviada + `DeclararConflicto` con periodo abierto → Anulada, `EsValida` = false |
| CA-17.5 | Tras el conflicto persistido, `MiembrosConConflictoCon` incluye al miembro y no aparece en `EvaluadoresDisponibles` |
| CA-17.6 | `UPDATE`/`DELETE` sobre la fila de bitácora de la declaración → rechazado (prueba de integración) |
| CA-18.1 | Notas 8, 6, 10 (rango 0–10, pesos 40-40-20) → `Puntaje` 76,00 |
| CA-18.2 | Envío con un criterio sin puntuar → `Evaluacion.NotasIncompletas`; sigue En borrador o Asignada con su borrador anterior |
| CA-18.3 | 12 en un criterio 0–10 → `Evaluacion.PuntuacionFueraDeRango`, también en el borrador |
| CA-18.4 | Con una Enviada, el otro evaluador no ve sus notas ni su puntaje en ningún endpoint (prueba de API) |
| CA-18.5 | Enviada + `GuardarBorrador` o `Enviar` → `Evaluacion.YaEnviada`, sin cambios |
| CA-18.6 | Dos evaluadores de la misma postulación envían en paralelo → ambas Enviadas (prueba de API) |
| CA-19.1 | Todas con dos Enviadas → Cerrado y `PeriodoDeRevisionCerrado` con los evaluadores |
| CA-19.2 | Una En borrador → `Ciclo.EvaluacionesPendientes` ("Existen 1 evaluaciones pendientes de envío"), sigue Abierto |
| CA-19.3 | Cerrado → el evaluador ve con nombre las demás Enviadas de su postulación (prueba de API) |
| CA-19.4 | Cerrado → evaluación ajena 404; propia Anulada 403 (prueba de API) |
| CA-19.5 | Cerrado + `Enviar` → `Evaluacion.RevisionCerrada` |
| CA-19.6 | Abierto → el avance trae cantidades por estado y ninguna puntuación (prueba de API) |
| CA-20.1 | 76,00 y 82,00 Enviadas + 40,00 Anulada → consolidado 79,00 |
| CA-20.3 / 20.4 | Cupo 2 → corte en posición 2; cupo 5, presupuesto 3.000, becas de 1.000 → corte en posición 3 |
| CA-21.1 / 21.2 / 21.3 | Umbral 20: 85-60 marca (25,00); 80-60 no marca; 70-75-95 marca (25,00) |
| CA-21.4 / 21.5 | Dos marcadas → un único `RankingConsolidado` con ambas en `Discrepancias` (outbox/integración); `EnDiscrepancia = true` y postulación sigue `En evaluación` (API) |
| CA-22.1 | 85, 60 + adicional 70 → 71,67 y sin marca (`EnDiscrepancia = false`, forma `EvaluacionAdicional`) aunque siga 25,00 |
| CA-22.2 / 22.3 | Confirmar con justificación → sin marca y `DiscrepanciaResuelta` (`DecisionJustificada`); espacios/vacía → rechazada sin cambios |
| CA-22.4 | Evaluaciones Enviadas inmodificables e inexcluibles al resolver (dominio + ausencia en OpenAPI) |
| CA-22.5 | Evaluador adicional Asignada o Enviada → `PoliticaDeVisibilidad` y expediente/`puntuaciones-del-comite` sin notas ni puntajes previos |
| CA-23.1 / 23.2 / 23.3 | Empate 3 de 78,50 y 1 cupo → 1 dentro y 2 primero en espera; elegir 2 o sin justificación (`"Es obligatorio justificar la decisión final"`) → rechazado |
| CA-23.4 | Presupuesto 800, siguiente 1.000, posterior 700 elegida → 700 dentro, 1.000 primera en lista |
| CA-23.5 / 23.6 | Jefatura activa habilitada (`JefaturaDelComite`), miembro sin jefatura → 403; conflicto del decisor → 403; bitácora `CasoLimiteResuelto` sin notificaciones |
| CA-24.1 / 24.2 / 24.6 | Corte 10 y 6 bajo corte → `ListaDeEspera` con 6 entradas (`1..6`), siguen `En evaluación`, outbox `ListaDeEsperaConformada` con posición y vigencia |
| CA-24.3 / 24.5 | Expiración libera 1.000, 1.ª=1.000 → `Propuesta` + `PostulanteDeListaDeEsperaPropuesto`; segunda liberación no salta la `Propuesta` ni emite oferta |
| CA-24.4 | Liberado 800, lista [1.000, 700] → se propone la de 700 (salta la de 1.000 que sigue `EnEspera`) |
| CA-25.1 / CA-25.2 | Lista con 4 entradas al llegar `2027-01-15` → `EstaCerrada = true`, 4 `Rechazada`, `ListaDeEsperaCerrada` + 4 `PostulacionRechazada` (`"No otorgada por falta de cupo o presupuesto"`, actor `Sistema`) |
| CA-25.3 / CA-25.5 | Entrada `Llamada` (oferta emitida/otorgada) intacta al cerrar; ninguna queda pendiente (`EnEspera`/`Propuesta`) |
| CA-25.4 | Lista cerrada + liberación de cupo posterior → `ListaVencidaOCerrada`, sin nuevas propuestas |
