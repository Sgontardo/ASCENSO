## Propiedad de datos y contratos

| Dato o comando | Dueño objetivo |
|---|---|
| Emitir, aceptar, rechazar y expirar oferta. Cargar, aprobar y rechazar compromiso. | Gestión de la Beca |
| Historial de la beca y estado vigente | Gestión de la Beca. Se conserva la lectura actual de Programas durante la transición hasta que los consumidores migren. |
| Presupuesto, fondos, cupo, reserva y vínculo de reserva a beca | Programas |
| Ranking, selección y lista de espera | Evaluación. Durante la coexistencia se mantiene la ruta de entrega comprobada a Programas. |

Mantener en los sobres existentes el `cicloId`, `programaId`, `ofertaId`, `postulacionId`, `postulanteId` y los demás campos consumidos por Evaluación, Postulaciones y Gestión de la Beca. Conservar `montoLiberado` incluso cuando sea cero. Los eventos de aceptación y compromiso aprobado comparten exactamente el mismo `becaId`. Mantener `universidadId` en `OfertaAceptada`. Una operación que ya confirmó Programas conserva su identidad en el outbox al despacharse durante la transición.

### Superficie del corte

| Caso actual en Programas | Entrada y verificación |
|---|---|
| Bandeja y emisión | `GET /api/programas/{id}/postulaciones-seleccionadas` y `POST /api/programas/{id}/ofertas`. Evaluación y Postulaciones consumen la emisión. |
| Consulta, carta y respuesta | `GET /api/programas/ofertas/{id}`, `GET .../carta`, `POST .../aceptacion` y `POST .../rechazo`. Preservar la autorización del titular. |
| Compromiso | `GET /api/programas/becas/{becaId}/compromiso`, `GET .../documento`, `POST .../versiones` y `GET .../habilita-desembolsos`. Preservar las versiones y sus referencias. |
| Revisión de compromiso | Bandeja, descarga de versiones, aprobación y rechazo bajo `/api/programas/compromisos`. Preservar el alcance del coordinador y la auditoría. |
| Historial y beneficios | `GET /api/programas/historial` y `POST /api/programas/beneficios-para-postular`. Verificar paridad de lectura y compatibilidad con Postulaciones. |
| Hangfire | `TrabajoExpirarOfertas` y `TrabajoAlertarCompromisosVencidos`. Pausar sus registros en el escritor anterior y conciliar sus ejecuciones pendientes antes de habilitarlos en el nuevo. |

## Presupuesto remoto

Gestión registra una intención durable con `ofertaId`, `postulacionId` y una clave de reserva por operación antes de llamar a Programas. Si la respuesta se pierde, repite el mismo cuerpo con la misma clave o verifica la reserva por origen. Solo confirma la oferta y su outbox con reserva efectiva y carta persistida. Ante un fallo local posterior a la reserva, registra y reintenta una liberación compensatoria con una clave propia. La reconciliación distingue un guardado local confirmado de uno fallido antes de liberar.

Al aceptar, Programas vincula la reserva existente a la beca idempotentemente, con el mismo `reservaId`, `ofertaId` y `becaId` en todos los intentos. El rechazo y la expiración usan el saldo realmente liberado por Programas. El evento se publica después de obtener ese resultado. Aceptar, rechazar y expirar se excluyen sobre la misma oferta.

El contrato de vinculación usa `PUT /api/programas/{programaId}/reservas/{reservaId}/vinculo-beca` con `ofertaId` y `becaId`. Una repetición idéntica responde 204 y un vínculo diferente responde 409. `GET /api/programas/{programaId}/reservas/operaciones/{operacionId}` permite comprobar la reserva, su estado y el origen tras una respuesta incierta. La liberación admite `repetirMontoConfirmado: true` para recuperar el importe de la misma operación si hubo timeout. Estas operaciones requieren JWT de integración.

### Ensayo aislado de emisión

En Development, una cuenta de servicio designada puede usar `PUT /internos/ensayo/otorgamiento/ofertas/{ofertaId}` y revertir con `DELETE` en la misma ruta. La ruta requiere habilitación explícita. Gestión guarda el intento antes de llamar a Programas y bloquea la fila para serializar ejecuciones con el mismo identificador. Una restricción local impide dos emisiones para la misma postulación y programa. Si otra emisión ocupa esa clave, el intento perdedor libera la reserva confirmada. La reversión persiste su obligación antes de enviar la liberación.

La misma cuenta puede responder sobre las ofertas importadas con `POST .../{ofertaId}/aceptacion` y `POST .../{ofertaId}/vencimiento`. Gestión decide con la fecha límite y el reloj del servidor. Registra una única intención antes de vincular o liberar la reserva. Los reintentos mantienen el mismo `becaId` o el monto confirmado de la liberación. La confirmación actualiza la oferta y registra bitácora y outbox en una sola transacción.

`PUT .../{ofertaExpiradaId}/reemplazos/{ofertaId}` recibe al candidato del caso de ensayo. Exige una oferta expirada del mismo programa y ciclo y una postulación diferente. Solo puede quedar un reemplazo por oferta expirada. Revertir un reemplazo sin respuesta retira su fila, suprime el envío pendiente, borra el PDF y compensa la reserva. Gestión encola `OfertaRevertida`. Evaluación restaura la entrada únicamente si esa oferta originó su estado `Llamada` y registra el identificador original para neutralizar una entrega tardía de la emisión. La cuenta de servicio autorizada se configura también en Evaluación con `EVALUACION_GESTION_BECAS_ENSAYO_CLIENT_ID`.

El despacho de ensayo requiere `Development`, `Otorgamiento__EnsayoHabilitado` y `GESTION_BECAS_EVALUACION_EVENTOS_URL`. Hangfire entrega por el canal de Evaluación los mensajes de vencimiento, rechazo, emisión de reemplazo y reversión. Usa una cuenta de servicio de Keycloak con rol `Integracion` y audiencia `evaluacion-api`, configurada con `GESTION_BECAS_EVALUACION_CLIENT_ID` y `GESTION_BECAS_EVALUACION_CLIENT_SECRET`. Los mensajes se marcan procesados tras la respuesta exitosa y conservan el mismo identificador al reintentar.

Con los datos de publicación, el ensayo guarda la referencia de carta, una fila de bitácora con el actor autenticado y un mensaje `OfertaEmitida` con el contrato vigente, en la transacción que confirma el intento. Cuando la solicitud incluye los datos de la carta, Gestión pide a Programas que genere y almacene el PDF antes de confirmar la emisión. Esa ruta requiere habilitación explícita en desarrollo y el JWT de la cuenta de servicio de Gestión. La ruta del PDF se deriva del programa y la oferta para que un reintento use el mismo archivo.

El despachador mantiene el mensaje pendiente hasta que exista el flujo de corte. La reversión elimina el mensaje pendiente, borra el PDF creado por el ensayo, libera la reserva y conserva la bitácora histórica. La emisión pública, el almacenamiento definitivo y los compromisos requieren la implementación completa antes de conmutar rutas.

La ruta de ensayo de renovación consulta la beca activa en Gestión de la Beca y solicita a Programas una reserva por periodo. Usa el identificador de renovación como clave de idempotencia y transmite `becaDeRenovacionId`. Esta ruta prueba la reserva. La aprobación y los demás estados de la renovación corresponden al flujo de negocio definitivo.

## Corte y reversión

Gestión expone la consulta de la oferta al titular en `GET /api/seguimiento/ofertas/{ofertaId}` y el rechazo en `POST /api/seguimiento/ofertas/{ofertaId}/rechazo`. El rechazo y la tarea de vencimiento requieren `Otorgamiento__EscritorHabilitado`. La tarea también requiere el identificador de la cuenta que registra el vencimiento en `GESTION_BECAS_OTORGAMIENTO_ACTOR_ID`. Ambas operaciones confirman su intención antes de solicitar la liberación, y conservan el mismo importe en los reintentos. También se exponen lecturas del compromiso al titular y de habilitación de desembolsos al servicio autorizado.

La bandera de escritura se habilitó exclusivamente en el clon de ensayo. La carta se descarga por `GET /api/seguimiento/ofertas/{ofertaId}/carta`; Gestión valida al titular y solicita el PDF al almacén que ya conserva las cartas. Las rutas públicas de emisión, aceptación, carga y revisión ya existen. La [verificación del traslado](verificacion-traslado.md) distingue los contratos probados de las verificaciones operativas pendientes.

Ensayar con un respaldo restaurado. Pausar los comandos de Otorgamiento y sus trabajos en el escritor anterior, preservar el avance del outbox y capturar un punto de corte. Migrar ofertas, compromisos, referencias a documentos, estados e identificadores, preservando las reservas en Programas. Comparar filas por identificador, invariantes de estado, sumas comprometidas y desembolsadas, cupos y referencias huérfanas. Conmutar las rutas y los trabajos solo después de esa comparación.

El [inventario de Programas](inventario-programas.sql) obtiene los conteos, las anomalías de referencias, los saldos y el outbox en una única instantánea de solo lectura. Las filas pendientes del outbox se contrastan con los tipos que tienen destino configurado y se preservan al transferir la operación.

Programas ofrece `Otorgamiento__EscrituraPausada` para cerrar nuevas escrituras de ofertas y compromisos y saltar los trabajos programados correspondientes, conservando lecturas y el despacho de eventos ya confirmados. Antes de obtener la instantánea se deben drenar las solicitudes y trabajos que hubieran empezado antes de la pausa.

Probar la reversión con el escritor nuevo detenido. Si hubo escrituras después del corte, aplicar primero su diferencia y reconciliar eventos y operaciones de presupuesto. Reanudar el escritor anterior cuando conserve las mismas identidades y estados. Las pruebas del corte incluyen aceptación con y sin compromiso, rechazo, expiración, lista de espera y reintento de la misma operación.
