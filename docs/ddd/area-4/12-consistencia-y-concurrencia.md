# 12 · Consistencia y concurrencia

## Principio

Cada área es un microservicio con su propia base de datos. No hay transacciones entre áreas: se comunican por eventos asíncronos (outbox) y por consultas de lectura. La consistencia entre áreas es eventual.

## Escenarios

| Escenario | Estrategia |
|---|---|
| Confirmar un pago frente a suspender o revocar la misma beca (RD-13, CA-43.3, CA-45.6, CA-48.5) | Antes de confirmar, el caso de uso consulta a Seguimiento el estado de la beca (sin bloqueo, con tiempo de espera corto) y rechaza si no está Activa o Renovada o si no puede verificarlo. Queda una ventana de milisegundos: si un pago se confirma después del instante de un cambio de estado, al llegar el evento se registra `PagoPosteriorAlCambioDeEstado` y se alerta al Administrador financiero. El pago no se revierte (la transferencia ya ocurrió fuera del sistema). |
| Suspender, reactivar, revocar o concluir una beca y sus desembolsos | Seguimiento cambia la beca y publica el evento (outbox). Este servicio lo consume de forma asíncrona e idempotente y cambia el calendario en su propia transacción. |
| Doble confirmación del mismo desembolso (CA-43.5) | Bloqueo de la fila del calendario (`SELECT … FOR UPDATE`) y `Version` (`xmin`); la segunda confirmación encuentra el desembolso fuera de `Programado`. |
| Programar o agregar desembolsos en paralelo | Concurrencia optimista por `Version`; el segundo guardado falla y se reintenta (el tope se vuelve a validar). |
| Modificar datos de pago mientras se confirma un pago | Agregados independientes: el pago se resuelve contra los datos vigentes al confirmar (CA-41.6). |
| Código OTP incorrecto, vencido o agotado | El desembolso sigue `Programado`; los intentos fallidos se registran en su propia transacción. |

## Concurrencia optimista (EF Core)

Cada raíz tiene `Version` como token de concurrencia. Un `DbUpdateConcurrencyException` se traduce a un resultado de negocio ("el calendario cambió, reintente") o a un reintento acotado.

## Publicación de eventos y outbox

1. Los agregados acumulan sus eventos; no los publican.
2. Los manejadores síncronos solo existen dentro de este servicio (por ejemplo, validar el tope al reprogramar). No hay manejadores síncronos entre áreas.
3. Los eventos de integración se escriben en `outbox_mensajes` en la misma transacción que los datos.
4. Un publicador los envía después del commit (al menos una vez).

## Consumo idempotente y orden

- `eventos_procesados` con clave `(manejador, evento_id)`.
- `versionDeEstado`: se ignora un evento con versión menor o igual a la de la réplica.
- Una beca Revocada o Concluida es final: los eventos posteriores se ignoran.
- Si la réplica no tiene la beca, se usa `IBecaOtorgadaPort` y, si tampoco responde, el evento se reintenta.

## Reportes (HU-50)

Las consultas pesadas se ejecutan en segundo plano contra un modelo de lectura y muestran la fecha de corte, porque el presupuesto del Área 3 es eventualmente consistente.
