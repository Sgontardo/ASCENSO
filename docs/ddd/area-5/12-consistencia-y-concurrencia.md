# 12 · Consistencia y concurrencia

## Escenarios

| Escenario | Estrategia |
|---|---|
| Suspender o revocar frente a confirmar un pago de la misma beca (RD-13, CA-45.6, CA-48.5) | El caso de uso bloquea la beca (`ObtenerPorIdConBloqueo`, `SELECT … FOR UPDATE`) antes de cambiar su estado. El pago concurrente queda ordenado antes o después, nunca en medio. |
| Cambio de estado de la beca y de sus desembolsos | Un único caso de uso abre la unidad de trabajo, bloquea la beca, ejecuta la operación del agregado, despacha los eventos síncronos (que modifican el calendario del Área 4) y confirma en un solo commit. |
| Aprobar una renovación a la vez que se suspende o revoca la beca | Misma beca bloqueada: la segunda operación encuentra el estado ya cambiado y se rechaza por INV-BEC-01. |
| Reportes y evaluaciones simultáneas | Concurrencia optimista por `Version` en `SeguimientoAcademico`. |
| Solicitud de renovación en el cierre de la ventana | La ventana se verifica con `IReloj` (hora del servidor) dentro de la operación (HU-56 paso 4). |
| Código OTP incorrecto, vencido o con intentos agotados al revocar | La beca no cambia; los intentos fallidos se registran en **su propia transacción** (no se revierten). |
| Orden de bloqueo | Siempre `Beca` → `CalendarioDeDesembolsos` → presupuesto (Área 3). |

## Concurrencia optimista (EF Core)

Cada raíz tiene una propiedad `Version` configurada como token de concurrencia. Un `DbUpdateConcurrencyException` se traduce a un resultado de negocio ("el caso cambió, reintente") o a un reintento acotado.

## Publicación de eventos y outbox

1. Los agregados acumulan sus eventos de dominio; no los publican.
2. Antes del commit se despachan en proceso los **manejadores síncronos** (detener, reanudar o cancelar desembolsos; reservar o liberar presupuesto; ejecutar la suspensión o revocación confirmada).
3. Los eventos de integración se escriben en `outbox_mensajes` **en la misma transacción** que los datos.
4. Un publicador los envía **después del commit**.

## Procesos programados interrumpidos

Cada proceso (HU-46, 52, 53, 58, 60) registra qué hizo por (beca, periodo, día) y, al reanudarse, solo procesa lo pendiente: no repite liberaciones de presupuesto ni notificaciones. Los consumidores de eventos registran lo procesado en `eventos_procesados` y descartan duplicados.

## Resiliencia ante la API de las universidades

Si la API falla, el proceso reintenta en segundo plano (3 intentos espaciados, configurable) y no bloquea el resto. Tras el tercer fallo alerta al coordinador y a la Dirección, y el becario conserva la vía manual de HU-51 (CA-52.4).