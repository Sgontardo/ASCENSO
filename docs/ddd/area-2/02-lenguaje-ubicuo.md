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
| Requiere reasignación | Situación de una evaluación Anulada (por conflicto o por desactivación del miembro) cuya postulación necesita otro evaluador (HU-16). | consulta `ObtenerEvaluacionesQueRequierenReasignacion` | columna `motivo_anulacion` |
| Evaluador | **Papel** de un miembro frente a una postulación que tiene asignada. No es una clase: es el `EvaluadorId` de una `Evaluacion`. | `Evaluacion.EvaluadorId` | columna `evaluador_id` |
| Ciclo de evaluación | La evaluación de **un ciclo de postulación**: su rúbrica, su periodo de revisión y sus excepciones. Comparte identificador con el ciclo de postulación del Área 1 (mismo ciclo, otro modelo). *Término del equipo.* | `CicloDeEvaluacion` | `ciclo_de_evaluacion` |
| Rúbrica | Criterios de evaluación de un programa para un ciclo, con su peso y su rango (RF-07). Estados: Borrador, Vigente, Congelada. | `Rubrica`, `EstadoRubrica` | `rubrica` |
| Criterio | Aspecto que se puntúa (mérito académico, necesidad socioeconómica, ensayo…). Tiene nombre, descripción para el evaluador, peso y rango. | `Criterio` | `criterio` |
| Peso | Porcentaje de un criterio dentro de la rúbrica. Mayor que 0; la suma de todos es exactamente 100. | `Peso` (VO) | `peso` |
| Rango de puntuación | Mínimo y máximo permitidos para la nota de un criterio. | `RangoDePuntuacion` (VO) | `rango_min`, `rango_max` |
| Umbral de discrepancia | Diferencia máxima (sobre 100) tolerada entre el mayor y el menor puntaje de evaluador de una postulación. | `UmbralDeDiscrepancia` (VO) | `umbral_discrepancia` |
| Puntaje mínimo de aprobación | Opcional. Debajo de él la postulación se rechaza al emitir el ranking y no entra en la lista de espera (RD-08). | `PuntajeMinimoDeAprobacion` (VO) | `puntaje_minimo` |
| Periodo de revisión | Tiempo entre la primera asignación y el cierre que declara el coordinador; durante él las puntuaciones son ciegas entre evaluadores. | `PeriodoDeRevision` (VO dentro de `CicloDeEvaluacion`) | columnas en `ciclo_de_evaluacion` |
| Fecha límite de revisión | Fecha fijada en la primera asignación. Al vencer se alerta; el periodo **no** se cierra solo. | `PeriodoDeRevision.FechaLimite` | `fecha_limite_revision` |
| Evaluación | Revisión de una postulación por un evaluador. Estados: Asignada, En borrador, Enviada, Anulada. | `Evaluacion`, `EstadoEvaluacion` | `evaluacion` |
| Nota | Puntuación de un criterio, con su comentario obligatorio. | `NotaDeCriterio` (VO) | `nota_de_criterio` |
| Puntaje de evaluador | Puntaje normalizado y ponderado de una evaluación, entre 0 y 100, con 2 decimales. | `Evaluacion.Puntaje` (`Puntaje` VO) | `puntaje` |
| Declaración de conflicto de interés | Declaración obligatoria del evaluador, **con o sin** conflicto, antes de ver el expediente. | `DeclaracionDeConflicto` (VO) | columnas en `evaluacion` |
| Excepción de evaluador único | Autorización justificada del coordinador para que una postulación tenga una sola evaluación. | `ExcepcionDeEvaluadorUnico` (VO) | `excepcion_evaluador_unico` |
| Evaluación adicional | Evaluación pedida por el coordinador para resolver una discrepancia, aun con el periodo de revisión cerrado. | `Evaluacion.EsAdicional` | `es_adicional` |
| Expediente | Conjunto de datos y documentos de una postulación (Área 1). Aquí solo se **lee**. | `ExpedienteDeEvaluacion` (DTO de lectura) | — (proyección) |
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

