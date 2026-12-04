# 13 – Eventos de dominio y bitácora

La bitácora es inmutable y guarda actor, fecha, hora y justificación (RN-03).

| Evento | Emisor | Payload principal | Consumidores / Notificación |
|---|---|---|---|
| `PerfilDePostulanteRegistrado` | Postulante | postulanteId | Bitácora |
| `PerfilDePostulanteActualizado` | Postulante | quién, cuándo, campos cambiados | Bitácora |
| `CicloDePostulacionPublicado` | Ciclo | cicloId, programa, ventana, cupo | Bitácora |
| `CicloDePostulacionModificado` | Ciclo | cambios | Bitácora |
| `CicloDePostulacionAbierto` | Ciclo | cicloId | Bitácora |
| `CicloDePostulacionCerrado` | Ciclo | cicloId, programaId, coordinadorId, totales y sinEnvios | Bitácora al cerrar y resumen único por outbox al terminar el procesamiento |
| `PostulacionBloqueadaPorDobleBeneficio` | Servicio | postulante, programa, beca, regla | Bitácora |
| `DocumentoCargado` | Postulación | tipo, versión, fecha | Bitácora |
| `DocumentoReemplazado` | Postulación | tipo, versión anterior y nueva, indicador de rechazo y coordinador en subsanación | Bitácora y aviso al coordinador por Comunicaciones |
| `PostulacionIniciada` | Postulación | postulación, ciclo, programa, persona y cierre | Outbox, recordatorio de cierre en Comunicaciones |
| `PostulacionRecibida` | Postulación | número, programa, persona, ciclo, recepción, documentos, próximo paso, universidad y carrera | Bitácora y outbox para Comunicaciones y Reportería |
| `PostulacionEnVerificacion` | Proceso | postulacionId, número, cicloId, programaId, personaId y fechaLimiteSubsanacion | Bitácora y outbox para Comunicaciones |
| `PostulacionSinEfecto` | Proceso | postulacionId, cicloId, programaId y personaId | Bitácora y outbox |
| `DocumentoAprobado` | Postulación | documento, versión, coordinador | Bitácora |
| `DocumentoRechazado` | Postulación | documento, versión, motivo, coordinador | Bitácora, correo con motivo y fecha límite |
| `PostulacionEnEvaluacion` | Postulación | postulacionId, cicloId | Bitácora, Área 2, correo |
| `PostulacionNoElegible` | Postulación | motivo, documentos | Bitácora, correo; oculta al comité |
| `ResultadoNoElegibleAnulado` | Postulación | coordinador, justificación, destino, fecha nueva | Bitácora, correo |
| `PostulacionRechazada` | Evaluación | postulación, postulante, programa, ciclo y fecha | Cambia a Rechazada desde En evaluación. |
| `PostulacionRechazadaPorDobleBeneficio` | Programas | postulación, postulante, programa, ciclo y fecha | Cambia a Rechazada desde En evaluación. |
| `OfertaEmitida` | Programas | oferta, postulación, postulante, programa, ciclo y fecha | Cambia a Otorgada desde En evaluación. |
| `PostulacionOtorgada` | Postulación | postulación, postulante, oferta y evento de origen | Bitácora y outbox para Reportería. |
| `PostulacionRetirada` | Postulación | postulante, programa, ciclo, estado previo, motivo, fecha y `avisarCoordinador` | Bitácora, historial de Programas y notificación al postulante. Comunicaciones usa el programa para avisar a su coordinador cuando el indicador es verdadero. |

## Convenciones
- Eventos en pasado, inmutables, con `eventId`, `occurredOn`, `version`.
- Outbox transaccional; consumidores idempotentes por `eventId`.
- Los eventos de bitácora incluyen actor (`Sistema` en procesos programados).
