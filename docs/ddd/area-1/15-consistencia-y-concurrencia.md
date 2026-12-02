# 15 – Consistencia y concurrencia

Una transacción por agregado. Los procesos programados consolidan por postulación individual.

| Escenario | Mitigación |
|---|---|
| Envío justo al cierre | Se valida con la hora del servidor dentro de la transacción (CA-05.6). |
| Retiro simultáneo al cierre | Bloqueo de fila `FOR UPDATE`. La confirmación de retiro verifica el estado de origen bajo ese bloqueo (HU-07 FA-4). |
| Retiro mientras pasa a En evaluación | El retiro se rechaza con el estado actual (CA-13.4). |
| Proceso de cierre ejecutado dos veces | Guarda cada transición una vez y bloquea el ciclo al confirmar `cierreProcesado` y su único evento de resumen. |
| Proceso interrumpido | Reanuda solo las que siguen en el estado de origen. |
| Coordinador aprueba mientras el postulante reemplaza | Mismo agregado y `version`; el segundo reintenta con el estado actual. |
| Anulación mientras se emite el ranking | Postulaciones serializa la anulación y la reserva de emisión con el bloqueo de fila del ciclo. La reserva exige que el ranking preliminar corresponda a los expedientes En evaluación y que no haya subsanaciones pendientes. Evaluación confirma la emisión después de la reserva y proyecta `RankingEmitido` vía outbox. |
| Doble clic al postular | Índice único `(postulanteId, cicloId)` para postulaciones vigentes (RD-02). Un bloqueo compartido del ciclo coordina el alta con el cierre. |
| Publicar ciclos solapados | Verificación con bloqueo del programa o restricción de exclusión sobre rangos. |
| Cupo disponible cambia | Se valida al publicar; el cupo del ciclo no se ajusta después. |
| Subida de archivo | Se sube a Firebase y luego se asocia; fallos no cambian el documento (HU-06 FA-2). Nunca se borra una versión anterior. |

## Picos
Alta concurrencia en aperturas y cierres: procesos masivos y notificaciones en segundo plano, sin bloquear al resto de la plataforma.
