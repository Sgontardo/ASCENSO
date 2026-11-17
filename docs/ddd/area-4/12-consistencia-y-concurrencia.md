# 12 · Consistencia y concurrencia

## Escenarios

| Escenario | Estrategia |
|---|---|
| Confirmar un pago frente a suspender o revocar la misma beca (RD-13, CA-43.3, CA-45.6, CA-48.5) | El caso de uso bloquea primero la beca (`SELECT … FOR UPDATE` sobre su fila) y solo entonces carga el calendario. El resultado es uno de los dos órdenes posibles, nunca un pago confirmado sobre una beca ya revocada. |
| Doble confirmación del mismo desembolso (CA-43.5) | Bloqueo de la beca más concurrencia optimista por `Version` en el calendario; la segunda confirmación encuentra el desembolso fuera de `Programado` y se rechaza. |
| Programar o agregar desembolsos en paralelo sobre el mismo calendario | Concurrencia optimista por `Version`; el segundo guardado falla y se reintenta con el estado actual (el tope se vuelve a validar). |
| Modificar datos de pago mientras se confirma un pago | Los agregados son independientes: el pago se resuelve contra los datos vigentes al momento de confirmar (CA-41.6). |
| Código OTP incorrecto, vencido o con intentos agotados | El desembolso permanece `Programado` y los datos de pago no cambian. Los intentos fallidos se registran en **su propia transacción** (no se revierten con el rollback del pago). |
| Orden de bloqueo | Siempre `Beca` → `CalendarioDeDesembolsos` → presupuesto (Área 3), para evitar interbloqueos. |

## Concurrencia optimista (EF Core)

Cada raíz tiene una propiedad `Version` configurada como token de concurrencia. Un `DbUpdateConcurrencyException` se traduce a un resultado de negocio ("el calendario cambió, reintente") o a un reintento acotado.

## Publicación de eventos y outbox

1. Los agregados acumulan sus eventos de dominio; no los publican.
2. Antes del commit se despachan en proceso los **manejadores síncronos** (mover presupuesto, detener, reanudar o cancelar desembolsos).
3. Los eventos de integración se escriben en la tabla `outbox_mensajes` **en la misma transacción** que los datos.
4. Un publicador los envía **después del commit** y los marca como enviados.

## Idempotencia de los consumidores

Los consumidores registran cada evento procesado (tabla `eventos_procesados`, clave = id del evento) y descartan los duplicados. `DetenerProgramados`, `ReanudarDetenidos` y `CancelarPendientesPorFinDeBeca` además son **idempotentes por diseño**: aplicarlos dos veces deja el mismo estado.

## Reportes (HU-50)

Las consultas pesadas se ejecutan en segundo plano y contra un modelo de lectura, sin bloquear las operaciones transaccionales (requisito no funcional de procesamiento en segundo plano).