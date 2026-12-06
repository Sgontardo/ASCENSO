# 12 · Consistencia y concurrencia

## Principio

Cada microservicio controla su propia persistencia. Gestión de la Beca y Programas coordinan las reservas mediante HTTP. Los cambios confirmados se propagan por eventos con outbox.

## Escenarios

| Escenario | Estrategia |
|---|---|
| Cambiar el estado de la beca (suspender, reactivar, revocar, renovar, concluir) | `ObtenerPorIdConBloqueo` (`SELECT … FOR UPDATE`) serializa los comandos de este servicio sobre la misma beca. La operación guarda la beca y el evento (outbox) en una sola transacción local. El Área 4 y el Área 3 reaccionan de forma asíncrona. |
| Suspender o revocar frente a confirmar un pago (RD-13, CA-45.6, CA-48.5) | El Área 4 consulta `EstadoParaPagos` antes de confirmar y concilia los pagos posteriores al cambio de estado. Este servicio solo garantiza que el evento sale con `versionDeEstado`. |
| Aprobar una renovación a la vez que se suspende o revoca la beca (HU-45, HU-48, HU-55 o HU-60) | La beca bloqueada (`ObtenerPorIdConBloqueo`): la segunda operación encuentra el estado ya cambiado y falla por INV-BEC-01. |
| Reserva de la renovación | El resultado confirmado por la API de Programas actualiza la solicitud de forma idempotente. Un timeout se trata como resultado desconocido y se reconcilia con el mismo identificador de operación. |
| `OfertaAceptada` llega sin `universidadId` (antes de `OfertaEmitida`) o sin código de periodo | El manejador reintenta sin marcar el evento como procesado (misma estrategia transitoria); tras el máximo de intentos, alerta. |
| `CompromisoAprobado` llega antes que `OfertaAceptada` | El manejador se reintenta (con espera) sin marcar procesado hasta que exista la beca; tras el máximo de intentos, alerta. |
| Evento `OfertaAceptada` repetido | `OfertaId` único: no se crea otra beca. `Activar` es idempotente. |
| Reportes y evaluaciones simultáneas | Concurrencia optimista por `Version` en `SeguimientoAcademico`. |
| Solicitud de renovación en el cierre de la ventana | La ventana (guardada de [#20] o de configuración) se verifica con `IReloj` dentro de la operación. |
| OTP incorrecto, vencido o agotado al revocar | La beca no cambia; los intentos fallidos se registran en su propia transacción. |
| Orden de bloqueo (dentro de este servicio) | `Beca` → `SeguimientoAcademico`. |

## Concurrencia optimista (EF Core)

Cada raíz tiene una propiedad `Version` configurada como token de concurrencia. `DbUpdateConcurrencyException` se traduce a un resultado de negocio ("el caso cambió, reintente") o a un reintento acotado.

## Publicación de eventos y outbox

1. Los agregados acumulan eventos; no los publican.
2. Los manejadores síncronos solo existen dentro de este servicio (evaluar permanencia tras un reporte, ejecutar la suspensión o revocación confirmada, aplicar una pausa).
3. Los eventos de integración se escriben en `outbox_mensajes` en la misma transacción que los datos.
4. Un publicador los envía después del commit (al menos una vez).

## Consumo idempotente y orden

`eventos_procesados` con clave `(manejador, evento_id)`; los eventos de estado llevan `versionDeEstado`.

## Procesos programados interrumpidos

Cada proceso (HU-52, HU-53, HU-58 y HU-60. Para HU-46, el dueño de la detección se acuerda en D11) registra qué hizo por `(beca, periodo, día)` y, al reanudarse, solo procesa lo pendiente.

## Resiliencia ante la API de las universidades

Si la API falla, reintenta en segundo plano (3 intentos espaciados, configurable) y no bloquea el resto. Tras el tercer fallo alerta al Coordinador y a la Dirección; el becario conserva la vía manual de HU-51 (CA-52.4).

## Reserva distribuida y recuperación

1. Antes de solicitar una reserva, identificar la operación y su origen de forma durable. El origen es `ofertaId` o `renovacionId`. Repetir una llamada de resultado desconocido con el mismo `OperacionId` y los mismos datos. Para un nuevo intento tras un rechazo confirmado, acordar con Programas el tratamiento de la clave.
2. Al emitir una oferta, exigir reserva confirmada y carta guardada. Persistir la oferta, la bitácora y el outbox en una transacción local. Un rechazo de Programas deja la oferta sin emitir. Verificar la unicidad por postulación al confirmar, incluso si dos solicitudes pasaron la comprobación inicial.
3. Si falla el guardado tras reservar, liberar con una clave estable de compensación. La recuperación debe poder detectar operaciones interrumpidas después del éxito remoto y antes de guardar el resultado o programar la liberación. El registro durable de la operación y su reconciliación deben sobrevivir al rollback local. Ante un resultado local incierto, verificar si se confirmó la oferta o la renovación antes de liberar.
4. En renovación, conservar la solicitud aunque falte monto o presupuesto. Al aprobar, reutilizar la reserva efectiva. Revalidar la versión y elegibilidad de la beca después de la llamada remota y antes de confirmar la transición. Si la operación obtuvo una reserva que ya no corresponde, compensarla. La liberación por rechazo queda registrada como obligación hasta confirmarse.
5. Aceptación y expiración deben competir sobre la misma oferta y verificar estado y plazo al confirmar. Los reintentos de aceptación reutilizan el mismo `becaId`. El contrato remoto de vinculación debe permitir repetir la operación y distinguir una vinculación ya aplicada de una pendiente.
6. Conservar bitácora y outbox en la transacción que confirma el cambio local. Desembolsos usa `versionDeEstado` para ordenar cambios y concilia pagos confirmados cerca de una transición. Evaluación y Programas deduplican por evento y aplican sus propias guardas de vigencia y estado.

Durante la conmutación, cada caso tiene un único escritor. Validar el flujo con datos y consumidores reales antes de retirar el procesamiento de Programas. Los contratos pendientes están en [15](15-decisiones-y-supuestos.md).
