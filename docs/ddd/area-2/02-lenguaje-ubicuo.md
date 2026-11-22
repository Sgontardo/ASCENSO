# 02 · Lenguaje ubicuo (glosario)

*Una palabra, un significado: el mismo en la conversación, el documento, el código y la base de datos.*

| Término del negocio | Definición | En el código (clase / miembro) | En la BD (tabla) |
|---|---|---|---|
| Comité evaluador | Grupo responsable de revisar y puntuar las postulaciones de un programa (PRD). Uno por programa. | `ComiteEvaluador` | `comite_evaluador` |
| Miembro del comité | Persona interna o externa que integra uno o varios comités. Puede estar activa o inactiva. | `MiembroDelComite` | `miembro_del_comite` |
| Jefatura del comité | Miembro designado que puede decidir empates y casos límite junto con el coordinador. Solo una a la vez. | `ComiteEvaluador.JefaturaId` | columna `jefatura_id` |
| Tipo de miembro | Origen del miembro del comité: Interno (personal de la Fundación) o Externo (de otra institución). | `TipoDeMiembro` (enum) | columna `tipo` |
| Miembro activo / inactivo | Si el miembro participa hoy en el comité. El inactivo no recibe asignaciones y conserva su historial; agregarlo de nuevo lo reactiva (RD-37). | `MiembroDelComite.EstaActivo` | columna `activo` |
| Coordinador responsable | Coordinador de programa que tiene ese programa a su cargo (dato del JWT). Solo él gestiona el comité del programa. | política `CoordinadorResponsableDelPrograma` | — |
| Advertencia de mínimo de miembros | Aviso, que no bloquea, cuando el comité queda con menos de dos miembros activos (RN-07). | `ComiteEvaluador.CumpleMinimoDeMiembros` | — |
| Requiere reasignación | Marca de una **postulación** con al menos una evaluación Anulada (por conflicto o por desactivación del miembro) y menos evaluaciones válidas que su mínimo. Desaparece al asignarle un sustituto (HU-16, RD-54). | `PostulacionEnBandejaDto.RequiereReasignacion`, consulta `ObtenerEvaluacionesQueRequierenReasignacion` | — (se calcula) |
| Evaluador | **Papel** de un miembro frente a una postulación que tiene asignada. No es una clase: es el `EvaluadorId` de una `Evaluacion`. | `Evaluacion.EvaluadorId` | columna `evaluador_id` |
| Postulación En evaluación | Postulación del Área 1 en el estado En evaluación. Aquí solo se **consulta**: id, postulante, nombre, universidad, carrera, ciclo y fecha de recepción (HU-16, HU-17). | `PostulacionEnEvaluacion` (DTO del puerto `ICatalogoDePostulaciones`) | — |
| Postulante | Persona que presentó la postulación. Se usa para excluir al evaluador que declaró conflicto con ella en el ciclo (RD-52). | `PostulanteId` | columna `postulante_id` |
| Asignación de evaluadores | Acción del Coordinador que crea una evaluación Asignada por cada par postulación–evaluador. Por lote y atómica (RD-49). La primera del ciclo fija la fecha límite y congela la rúbrica. | comando `AsignarEvaluadores`, `ServicioDeAsignacion` | — |
| Bandeja de asignación | Vista del Coordinador con las postulaciones En evaluación del ciclo, sus evaluaciones válidas y Anuladas, su mínimo y la marca Requiere reasignación (HU-16). | consulta `ObtenerBandejaDeAsignacion` | — |
| Evaluador disponible | Miembro activo del comité del programa, sin conflicto con el postulante en el ciclo y sin una evaluación previa de esa postulación, aunque esté Anulada (RD-50, RD-52). | `ServicioDeAsignacion.EvaluadoresDisponibles` | — |
| Mínimo de evaluaciones | Evaluaciones válidas que debe tener una postulación: dos, o una con excepción de evaluador único (RN-07). | `CicloDeEvaluacion.MinimoDeEvaluacionesPara` | — |
| Justificación | Texto obligatorio, no vacío, con el que se fundamenta una decisión excepcional (RN-03). | `Justificacion` (VO) | columna `justificacion` |
| Ciclo de evaluación | La evaluación de **un ciclo de postulación**: su rúbrica, su periodo de revisión y sus excepciones. Comparte identificador con el ciclo de postulación del Área 1 (mismo ciclo, otro modelo). *Término del equipo.* | `CicloDeEvaluacion` | `ciclo_de_evaluacion` |
| Ciclo de postulación | Convocatoria de un programa con fechas de apertura y cierre (HU-03, Área 1). Aquí solo se **consulta** si existe, de qué programa es y cuándo abre. | `CicloDePostulacion` (DTO del puerto `ICatalogoDeCiclos`) | — |
| Apertura del ciclo | Fecha de apertura del ciclo de postulación. Ordena los ciclos de un programa para saber cuál es el anterior (RD-45). | `CicloDeEvaluacion.AperturaDelCiclo` | `apertura_del_ciclo` |
| Rúbrica | Criterios de evaluación de un programa para un ciclo, con su peso y su rango (RF-07). Estados: Borrador, Vigente, Congelada. | `Rubrica`, `EstadoRubrica` | `rubrica` |
| Rúbrica en Borrador / Vigente / Congelada | Borrador: aún no se guardó una versión válida. Vigente: guardada y válida; puede modificarse. Congelada: desde la primera asignación del ciclo, ya no cambia (RD-06, RN-06b). | `EstadoRubrica` | columna `estado` |
| Definición de la rúbrica | Lo que el Coordinador envía al guardar (criterios, umbral, mínimo), **sin validar**. El agregado la valida y, si es correcta, la convierte en la rúbrica. | `DefinicionDeRubrica`, `DefinicionDeCriterio` | — |
| Rúbrica del ciclo anterior | Rúbrica Vigente o Congelada del ciclo más reciente del mismo programa, que se ofrece copiar como punto de partida; copiarla no cambia nada hasta guardar (RD-45). | consulta `ObtenerRubricaDelCicloAnterior` | — |
| Criterio | Aspecto que se puntúa (mérito académico, necesidad socioeconómica, ensayo…). Tiene nombre (único en la rúbrica, RD-42), descripción para el evaluador, peso y rango. | `Criterio`, `CriterioId` | `criterio` |
| Peso | Porcentaje de un criterio dentro de la rúbrica. Mayor que 0, con hasta 2 decimales (RD-43); la suma de todos es exactamente 100. | `Peso` (VO) | `peso` |
| Rango de puntuación | Mínimo y máximo permitidos para la nota de un criterio. Mínimo ≥ 0 y máximo > mínimo. | `RangoDePuntuacion` (VO) | `rango_min`, `rango_max` |
| Umbral de discrepancia | Diferencia máxima (sobre 100) tolerada entre el mayor y el menor puntaje de evaluador de una postulación. | `UmbralDeDiscrepancia` (VO) | `umbral_discrepancia` |
| Puntaje mínimo de aprobación | Opcional. Debajo de él la postulación se rechaza al emitir el ranking y no entra en la lista de espera (RD-08). | `PuntajeMinimoDeAprobacion` (VO) | `puntaje_minimo` |
| Periodo de revisión | Tiempo entre la primera asignación y el cierre que declara el coordinador; durante él las puntuaciones son ciegas entre evaluadores. | `PeriodoDeRevision` (VO dentro de `CicloDeEvaluacion`) | columnas en `ciclo_de_evaluacion` |
| Avance de revisión | Vista del Coordinador con, por postulación En evaluación, cuántas evaluaciones están Asignadas, En borrador, Enviadas y Anuladas, su mínimo, los evaluadores pendientes y si el ciclo puede cerrarse. Sin puntuaciones hasta el cierre (CA-19.6, RD-76). | consulta `ObtenerAvanceDeRevision`, `AvanceDeRevision` (VO) | — |
| Evaluación pendiente | Evaluación válida todavía no enviada: Asignada o En borrador. Las Anuladas no son pendientes (RD-72). | `AvanceDePostulacion.Pendientes` | — |
| Cierre del periodo de revisión | Decisión definitiva del Coordinador cuando no hay pendientes y cada postulación tiene el mínimo de Enviadas. Habilita la visibilidad cruzada y la consolidación (HU-19, RD-74). | `CicloDeEvaluacion.CerrarPeriodoDeRevision`, evento `PeriodoDeRevisionCerrado` | `estado_periodo`, `fecha_de_cierre_revision` |
| Sin evaluaciones asignadas | Marca de una postulación En evaluación que no tiene ninguna evaluación; impide el cierre (RD-73). Distinta de Requiere reasignación. | `AvanceDePostulacion.SinEvaluaciones` | — (se calcula) |
| Visibilidad cruzada | Tras el cierre, el evaluador ve, con nombre, las notas y el puntaje de las demás evaluaciones Enviadas de las postulaciones que evaluó; el Coordinador, todas (RN-08, RD-75, RD-76). | `PoliticaDeVisibilidad`, consulta `ObtenerPuntuacionesDelComite` | — |
| Alerta de vencimiento | Aviso al Coordinador, una vez por ciclo, cuando vence la fecha límite con evaluaciones pendientes; el periodo no se cierra solo (FA-3, RD-78). | `CicloDeEvaluacion.RegistrarVencimientoDeLaRevision`, evento `FechaLimiteDeRevisionVencida`, proceso `AlertarRevisionesVencidas` | `vencimiento_notificado_en` |
| Fecha límite de revisión | Fecha fijada en la primera asignación; debe ser futura y no cambia en las asignaciones siguientes (RD-47). Al vencer se alerta; el periodo **no** se cierra solo. | `PeriodoDeRevision.FechaLimite` (`FechaLimite` VO) | `fecha_limite_revision` |
| Evaluación | Revisión de una postulación por un evaluador. Estados: Asignada, En borrador, Enviada, Anulada. | `Evaluacion`, `EstadoEvaluacion` | `evaluacion` |
| Nota | Puntuación de un criterio (dentro de su rango, hasta 2 decimales) y su comentario. En el borrador puede estar incompleta; para enviar, todas completas (HU-18, RD-64). | `NotaDeCriterio` (VO) | `nota_de_criterio` |
| Comentario | Fundamento escrito de la puntuación de un criterio. Obligatorio para enviar, no vacío, hasta 2000 caracteres (RD-67); permite revisar una discrepancia (HU-21). | `Comentario` (VO) | columna `comentario` |
| Borrador de la evaluación | Lo que el evaluador guardó sin completar todos los criterios. Cada guardado lo reemplaza; no deja rastro en la bitácora del negocio (RD-65). | `Evaluacion.GuardarBorrador`, `BorradorGuardadoEn` | `borrador_guardado_en` |
| Envío de la evaluación | Paso definitivo: todas las notas completas, cálculo del puntaje y estado Enviada, inmodificable (HU-18, CA-18.5). Dos envíos de la misma evaluación se serializan (RD-70). | `Evaluacion.Enviar`, `EnviadaEn`, evento `EvaluacionEnviada` | `enviada_en` |
| Puntaje de evaluador | Puntaje normalizado y ponderado de una evaluación Enviada: Σ (nota − mín) / (máx − mín) · peso, entre 0 y 100, redondeado a 2 decimales solo al final (CA-18.1). Solo lo ve su evaluador mientras la revisión esté abierta (RD-69). | `Evaluacion.Puntaje` (`Puntaje` VO), `Rubrica.CalcularPuntaje` | `puntaje` |
| Declaración de conflicto de interés | Declaración obligatoria del evaluador, **con o sin** conflicto, antes de ver el expediente. Sin conflicto se registra una sola vez (RD-57); con conflicto es definitiva y anula la evaluación (RD-58). | `DeclaracionDeConflicto` (VO) | columnas `tiene_conflicto`, `declarada_en` en `evaluacion` |
| Causa del conflicto | Motivo declarado: parentesco, relación académica, relación laboral, relación personal u otra. | `CausaDeConflicto` (enum) | columna `causa_conflicto` |
| Explicación del conflicto | Texto breve y obligatorio para cualquier causa (RD-59). Solo queda en la bitácora: no viaja en la alerta al Coordinador (RD-61). | `DeclaracionDeConflicto.Explicacion` (`Justificacion`) | columna `explicacion_conflicto` |
| Bandeja del evaluador | Evaluaciones no Anuladas del Miembro del comité en todos sus programas; antes de declarar solo muestra nombre, universidad y carrera del postulante (HU-17, RD-60). | consulta `ObtenerMiBandeja` | — |
| Puede ver el expediente | El evaluador declaró sin conflicto y su evaluación no está Anulada (CA-17.1). | `Evaluacion.PuedeVerExpediente` | — |
| Excepción de evaluador único | Autorización justificada del coordinador para que una postulación tenga una sola evaluación. Una por postulación y ciclo; se pide solo si la postulación quedaría con una sola válida (RD-53). | `ExcepcionDeEvaluadorUnico` (VO) | `excepcion_evaluador_unico` |
| Evaluación adicional | Evaluación pedida por el coordinador para resolver una discrepancia, aun con el periodo de revisión cerrado. | `Evaluacion.EsAdicional` | `es_adicional` |
| Expediente | Conjunto de datos y documentos de una postulación (Área 1). Aquí solo se **lee**, por el puerto `IConsultaDeExpediente`, y solo lo ve el evaluador que puede ver el expediente (HU-17). | `ExpedienteDeEvaluacion` (DTO del puerto) | — |
| Puntaje consolidado | Promedio simple de los puntajes de las evaluaciones Enviadas (sin Anuladas) de una postulación, a 2 decimales. | `PosicionEnRanking.PuntajeConsolidado` | `puntaje_consolidado` |
| Discrepancia | Mayor puntaje de evaluador menos el menor de una misma postulación. Si supera el umbral, la postulación queda **En discrepancia** (marca, no estado). | `Discrepancia` (VO) | `discrepancia` |
| Ranking | Orden de las postulaciones del ciclo por puntaje consolidado. Estados: Preliminar, Emitido. | `Ranking`, `EstadoRanking` | `ranking` |
| Línea de corte | Posición del ranking hasta la que alcanzan el cupo y el presupuesto disponibles. | `LineaDeCorte` (VO) | `linea_de_corte` |
| Caso límite | Empate en la línea de corte, o presupuesto insuficiente con cupo restante. Requiere decisión justificada. | `CasoLimite`, `TipoDeCasoLimite` | `caso_limite` |
| Monto estimado | Monto que costaría la beca de una postulación según la cobertura del programa. Lo calcula el contexto de Programas (Área 3). | `Dinero` (VO) | `monto_estimado` |
| Lista de espera | Postulaciones elegibles bajo la línea de corte, en el orden del ranking. **Es una posición, no un estado** de la postulación. | `ListaDeEspera` | `lista_de_espera` |
| Vigencia de la lista de espera | Fecha, fijada al emitir el ranking, en la que la lista se cierra y lo que queda pasa a Rechazada. | `ListaDeEspera.Vigencia` | `vigencia` |
| Decisor | Quien toma una decisión de caso límite: Coordinador o Jefatura del comité. | `Decisor` (VO), `RolDecisor` | — |

**Palabras prohibidas en el código de este contexto** (sinónimos que traen malentendidos): `Score` (usar *Puntaje*), `Review` (usar *Evaluacion*), `Judge`/`Reviewer` (usar *Evaluador*), `Waitlist` (usar *ListaDeEspera*), `Status` genérico (usar el enum del agregado: `EstadoEvaluacion`, `EstadoRubrica`, `EstadoRanking`).

