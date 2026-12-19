# Design: HU-47 Reactivar una beca y reanudar sus desembolsos

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. El flujo principal conecta dos microservicios desacoplados sin transacciones compartidas (acuerdo A1/A2):
- `Ascenso.GestionDeBecas`: implementa `Beca.Reactivar` (`docs/ddd/area-5/06-agregado-beca.md`, INV-BEC-05), el handler `ReactivarBeca` y su endpoint, publicando `BecaReactivada` por outbox.
- `Ascenso.Desembolsos`: reutiliza el patrón de consumo de eventos de la HU-45 (idempotencia, versión de estado y réplica `becas_para_pagos`). Modelo: `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (INV-CAL-11) y `12-consistencia-y-concurrencia.md`.

## Goals / Non-Goals

**Goals:**
- `Beca.Reactivar`, handler `ReactivarBeca` y endpoint `POST /api/seguimiento/becas/{becaId}/reactivar` en `Ascenso.GestionDeBecas` (acuerdo A2).
- `ReanudarDetenidos` en `CalendarioDeDesembolsos`.
- Manejador de `BecaReactivada` con el patrón idempotente y el orden causal de HU-45.

**Non-Goals:**
- Reprogramar desembolsos Fallidos o Devueltos (HU-44).
- Reactivar becas en estado final `Concluida` o `Revocada` (prohibido por RN-19 / INV-BEC-02).

## Decisions

### 1. `ReanudarDetenidos` en `CalendarioDeDesembolsos`
`Result ReanudarDetenidos(PeriodoAcademico periodoVigente, DateOnly hoy, DateTimeOffset ahora)`: por cada Detenido,
- si su calendario es del periodo vigente → Programado (si `fechaProgramada < hoy`, la fecha pasa a `hoy`); evento `DesembolsoReanudado`;
- si es de un periodo anterior → Cancelado; evento `DesembolsoCancelado(becaId, desembolsoId, monto, causa: PeriodoCerrado)`.
No toca los Pagados, Fallidos ni Devueltos.

### 2. Manejador de `BecaReactivada`
Mismo patrón de la HU-45 (decisión 3): idempotencia por id de evento y versión de estado, actualización de la réplica (estado Activa, sin datos de suspensión), carga de **todos** los calendarios de la beca (periodo vigente y anteriores), `ReanudarDetenidos` en cada uno, guardado en una transacción local.

### 3. Presupuesto
Los `DesembolsoCancelado` con causa `PeriodoCerrado` salen por outbox a Programas. Incorporar allí la liberación parcial de la reserva de la beca, con importe, moneda y clave idempotente por desembolso. Reducir solo el saldo pendiente y conservar el cupo y los importes pagados. Si la reserva ya está cerrada por revocación o conclusión, la cancelación no vuelve a liberar saldo. Los reanudados no mueven presupuesto.

### 4. Lado de `Beca` en `Ascenso.GestionDeBecas` (acuerdo A2)
- Dominio (`Beca.Reactivar(VerificacionDeMatricula, ContextoDeDecision)`): solo desde `Suspendida` (INV-BEC-05; falla con `TransicionNoPermitida` en `Concluida`/`Revocada`, CA-47.3), exige matrícula vigente verificada y justificación obligatoria, resuelve la suspensión `Vigente` (`Resuelta`), pasa la beca a `Activa` (incluso si venía de `Renovada`, RD-16), incrementa `VersionDeEstado` y registra `BecaReactivada(becaId, suspensionId, becarioId, personaId, programaId, periodoVigente, periodoAcademicoId, versionDeEstado, versionFinancieraAnterior, instante)`.
- Handler `ReactivarBeca`: verifica conflicto de interés (`IConflictoDeInteresPort`), resuelve `VerificacionDeMatricula` (vía `IProveedorEstatusAcademico` o constancia adjunta verificada), bloquea `Beca`, invoca `Beca.Reactivar` y guarda con bitácora y outbox.
- Endpoint: `POST /api/seguimiento/becas/{becaId}/reactivar` (`Coordinador` + 2FA + alcance por programa). Payload: `{ justificacion, origenVerificacion, referenciaConstancia? }`.

## Risks / Trade-offs

- [Reactivar una beca que venía de Renovada] → la beca vuelve a Activa (RD-16); no cambia el comportamiento de este servicio.
- [El periodo vigente se toma del evento] → `BecaReactivada` debe incluirlo; si falta o no se puede identificar el periodo, no avanza la versión ni se modifican pagos; el mensaje queda pendiente de corrección.
- [Eventos de reactivación y revocación casi simultáneos] → se aplica el orden causal de HU-45.

## Migration Plan

No requiere migración. Rollback: no aplica.

## Acuerdos de integración

- Gestión usa el permiso `SuspenderBecas` y comprueba el alcance y el conflicto para la persona y el programa. Exige segundo factor. La resolución queda en bitácora con el identificador de la suspensión y se limpian los campos vigentes.
- El calendario académico determina el periodo actual. `Proveedor` requiere convenio e intercambio habilitados, identidad académica y respuesta certificada con matrícula Inscrito. `Constancia` requiere coincidencia exacta con la referencia de certificación vigente para la beca, universidad y periodo.
- Cada renovación actualiza el cursor financiero. Posponer la revisión solo incrementa la versión de estado. Si falta la suspensión previa, el receptor devuelve conflicto y el outbox emisor conserva el mensaje. Un periodo incompleto o que no corresponda al UUID y fecha del evento impide aplicar cambios.
- El periodo del evento dirige la comparación de calendarios. Los futuros permanecen detenidos. La réplica conserva juntos el monto y el periodo de la última aprobación financiera. La reactivación y el cierre de revisiones comparten transacción.
- El Área 6 consume `BecaReactivada` para el becario. El Área 4 publica `DesembolsosReanudadosPorReactivacion` con `reactivacionId` igual al evento de Gestión y una lista no vacía para el Administrador financiero. Los eventos individuales no generan avisos adicionales.
- Cada cancelación por `PeriodoCerrado` incluye el código del periodo del pago cancelado. Programas resuelve su UUID y distingue la liberación parcial en el JSON de movimientos. Los movimientos históricos sin discriminador conservan su interpretación.
