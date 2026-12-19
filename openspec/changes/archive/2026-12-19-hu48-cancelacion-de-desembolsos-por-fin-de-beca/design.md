# Design: HU-48 Revocar una beca y cancelar los desembolsos por fin de beca

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Coordina microservicios desacoplados sin transacciones compartidas (acuerdo A1/A2):
- `Ascenso.GestionDeBecas`: expone el comando directo del Coordinador `RevocarBeca` implementando `Beca.Revocar` para que HU-55 lo reutilice (`docs/ddd/area-5/06-agregado-beca.md`, INV-BEC-06) y publica `BecaRevocada` por outbox.
- `Ascenso.Desembolsos`: reutiliza el patrón de las HU-45 y HU-47. Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-12), `10-eventos-de-dominio.md` y `12-consistencia-y-concurrencia.md`. La conciliación de pagos posteriores es la que cierra la ventana descrita en el design de la HU-43.

## Goals / Non-Goals

**Goals:**
- Handler `RevocarBeca` y endpoint `POST /api/seguimiento/becas/{becaId}/revocar` en `Ascenso.GestionDeBecas` (acuerdo A2).
- `CancelarPendientesPorFinDeBeca` en el agregado.
- Manejadores de `BecaRevocada` y `BecaConcluida` con el patrón idempotente.
- Detección de pagos confirmados después del cambio de estado, también para `BecaSuspendida` (HU-45).

**Non-Goals:**
- La conclusión automática de becas (HU-58) y la lista de espera (Área 2, HU-24).
- Reclamar los montos ya pagados (la revocación no los reclama automáticamente).

## Decisions

### 1. `CancelarPendientesPorFinDeBeca` en `CalendarioDeDesembolsos`
`Result CancelarPendientesPorFinDeBeca(CausaDeCancelacion causa, DateTimeOffset ahora)`: Programado, Detenido, y Fallido o Devuelto sin resolver pasan a Cancelado; los Pagados no cambian. Registra `DesembolsoCancelado(becaId, desembolsoId, monto, causa)` por cada uno. `CausaDeCancelacion`: `Revocacion`, `Conclusion`, `PeriodoCerrado`.

### 2. Manejadores
`BecaRevocadaHandler` y `BecaConcluidaHandler` comparten el servicio de aplicación `CancelarDesembolsosDeBecaTerminada`: idempotencia y orden causal por beca (HU-45 decisión 3), réplica en estado final, carga de todos los calendarios de la beca, cancelación y guardado en una transacción local. Una vez final, la réplica ignora cualquier evento posterior de esa beca.

### 3. Conciliación de pagos posteriores
Tras cancelar, el manejador invoca el conciliador de pagos existente de HU-43 con el instante del evento en la misma unidad de trabajo. HU-45 ya lo invoca al suspender.

### 4. Presupuesto y cupo
Programas conserva el consumidor de `BecaRevocada` como punto de liberación del saldo pendiente y del cupo por revocación. Verificar el cierre existente del saldo pendiente por `BecaConcluida` en Programas, con la semántica propia de conclusión y sin disparar el reemplazo de lista de espera por revocación. `DesembolsoCancelado` por revocación o conclusión sirve para trazabilidad y avisos; la causa `PeriodoCerrado` de HU-47 es la única que libera parcialmente por desembolso. Serializar los ajustes sobre la reserva y deduplicar los cierres por beca y las liberaciones parciales por desembolso. Si primero llega la liberación parcial, el cierre libera solo el remanente; si llega primero el cierre, la liberación parcial no vuelve a modificar el saldo. Conservar los pagos y verificar el caso de un pago ya confirmado cuya notificación a Programas llegue después del cierre.

### 5. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)
- Handler `RevocarBeca`: 1) verifica conflicto de interés (`IConflictoDeInteresPort`); 2) valida OTP en su propia transacción con `IServicioOtp.Validar(actorId, Operacion.RevocarBeca, huella, codigoOtp, ct)` (Shared Kernel con `Huella`); 3) bloquea `Beca`, invoca `Beca.Revocar(causa, motivo, otp, huella, decision)` (operación compartida con HU-55, INV-BEC-06, válido desde cualquier estado activo incluyendo `Otorgada`, RD-15, e irreversible, INV-BEC-02) y guarda con bitácora y outbox (`BecaRevocada`).
- Endpoint: `POST /api/seguimiento/becas/{becaId}/revocar` (`Coordinador` + 2FA + alcance por programa). Payload: `{ causa, motivo, codigoOtp }`.

## Risks / Trade-offs

- [El pago posterior ya ocurrió en el banco] → el sistema solo lo registra y alerta; no hay reversión automática (la Fundación decide).
- [Eventos fuera de orden entre suspensión y revocación] → la versión de estado y el estado final lo resuelven.
- [Reclamación de lo pagado a una beca revocada] → fuera de alcance (RF-22: no se reclama automáticamente).

## Migration Plan

Reutilizar la persistencia de conciliaciones de HU-43.

## Decisiones de implementación aprobadas

- La solicitud de OTP usa `POST /api/seguimiento/becas/{becaId}/revocar/otp`. Se valida el permiso `RevocarBecas` con programa y persona antes de emitir y validar. Tras consumir el OTP en Identidad se relee la beca con bloqueo y se comprueba la huella ligada a la versión.
- Sin réplica o con predecesor financiero pendiente se devuelve 409 sin marcar el mensaje. El despachador ordena los reintentos de revocación por intentos para permitir que llegue la base. El mensaje terminal declara `becaId`, `becarioId`, `programaId`, `causa`, `versionDeEstado`, `versionFinancieraAnterior` e `instante`.
- Programas utiliza el instante efectivo del cierre y conserva la reserva cerrada. Un pago confirmado hasta ese instante se imputa una sola vez si la reserva es inequívoca, el saldo cubre el importe y el disponible sigue siendo suficiente. Los casos incompatibles pasan a conciliación. El compromiso se cierra operativamente mediante el estado terminal de la beca.
- `BecaRevocada` comunica la decisión al Becario, Dirección y Finanzas. Cada cancelación genera `DesembolsoCancelado`. Si hubo cambios, `DesembolsosCanceladosPorFinDeBeca` comunica a Finanzas la lista completa en un único resumen por evento terminal. `PagoPosteriorAlCambioDeEstado` genera una alerta por desembolso. La resolución manual con una nota queda fuera del alcance.
