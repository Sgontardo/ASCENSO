# 12 · Consistencia y concurrencia

## Principio

Cada área es un microservicio con su propia base de datos. No hay transacciones entre áreas: se comunican por eventos asíncronos (outbox) y consultas de lectura.

## Escenarios

| Escenario | Estrategia |
|---|---|
| Cambiar el estado de la beca (suspender, reactivar, revocar, renovar, concluir) | `ObtenerPorIdConBloqueo` (`SELECT … FOR UPDATE`) serializa los comandos de este servicio sobre la misma beca. La operación guarda la beca y el evento (outbox) en una sola transacción local. El Área 4 y el Área 3 reaccionan de forma asíncrona. |
| Suspender o revocar frente a confirmar un pago (RD-13, CA-45.6, CA-48.5) | El Área 4 consulta `EstadoParaPagos` antes de confirmar y concilia los pagos posteriores al cambio de estado. Este servicio solo garantiza que el evento sale con `versionDeEstado`. |
| Aprobar una renovación a la vez que se suspende o revoca la beca (HU-55, HU-60 o Área 4) | La beca bloqueada (`ObtenerPorIdConBloqueo`): la segunda operación encuentra el estado ya cambiado y falla por INV-BEC-01. |
| Reserva de la renovación | `RenovacionSolicitada` → el Área 3 responde. El manejador de la respuesta es idempotente y solo cambia `ReservaSolicitada` → `Reservado` / `SinReserva`. |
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

Cada proceso (HU-52, 53, 58, 60; la alerta de HU-46 corre en el Área 4) registra qué hizo por `(beca, periodo, día)` y, al reanudarse, solo procesa lo pendiente.

## Resiliencia ante la API de las universidades

Si la API falla, reintenta en segundo plano (3 intentos espaciados, configurable) y no bloquea el resto. Tras el tercer fallo alerta al Coordinador y a la Dirección; el becario conserva la vía manual de HU-51 (CA-52.4).
