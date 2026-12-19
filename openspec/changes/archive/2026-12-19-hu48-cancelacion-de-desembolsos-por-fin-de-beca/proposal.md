# Proposal: HU-48 Revocar una beca y cancelar los desembolsos por fin de beca

## Why

Cuando el Coordinador revoca directamente una beca (RF-22, acuerdo A1/A2 en `Ascenso.GestionDeBecas`, con causa, motivo y verificación OTP) o cuando una beca concluye (HU-58), sus desembolsos pendientes deben cancelarse en `Ascenso.Desembolsos` y el presupuesto no desembolsado debe volver al programa, conservando lo ya pagado (no se reclama automáticamente). Además, un pago confirmado después del cambio debe quedar detectado para su conciliación.

## What Changes

- En `Ascenso.GestionDeBecas` (acuerdo A2): se implementa el handler `RevocarBeca` (implementando `Beca.Revocar` para que HU-55 lo reutilice, con `IConflictoDeInteresPort`, `IServicioOtp` con `Huella`, `CausaDeRevocacion`, motivo y `ContextoDeDecision`) y el endpoint `POST /api/seguimiento/becas/{becaId}/revocar`, publicando `BecaRevocada` por outbox.
- En `Ascenso.Desembolsos`: al recibir `BecaRevocada` o `BecaConcluida`, el sistema cambia a Cancelado todos los desembolsos Programados, Detenidos y Fallidos/Devueltos sin resolver de la beca; los Pagados se conservan.
- Se publica `DesembolsoCancelado` por cada uno para trazabilidad y avisos. Programas libera el saldo pendiente por `BecaRevocada` o `BecaConcluida` y el cupo por revocación.
- Una beca Otorgada que se revoca no tiene desembolsos: no hay nada que cancelar.
- Si un desembolso fue confirmado como Pagado después del instante del cambio de estado, se registra `PagoPosteriorAlCambioDeEstado` para conciliación.
- Se actualiza la réplica `becas_para_pagos` (estado Revocada o Concluida, final).
- Se notifica a finanzas; se registra `DesembolsoCancelado`. Idempotente y tolerante al desorden.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de cancelación de desembolsos ante la revocación o conclusión de la beca.

## Impact

- **Trazabilidad:** RF-22 · HU-48 CA-48.1 a CA-48.7 y FA-4, HU-58 (conclusión) · reglas RN-11, RN-19, RD-13, RD-15, RN-03 · invariantes INV-CAL-12, INV-BEC-02, INV-BEC-04, INV-BEC-06, INV-BEC-12 · RNF de consistencia bajo concurrencia.
- **Microservicios:**
  - `Ascenso.GestionDeBecas`: handler `RevocarBeca` y endpoint `POST /api/seguimiento/becas/{becaId}/revocar` implementando `Beca.Revocar` para que HU-55 lo reutilice (acuerdo A2); publica `BecaRevocada` por outbox. (La conclusión la publica `hu58`.)
  - `Ascenso.Desembolsos`: método `CancelarPendientesPorFinDeBeca`, manejadores de `BecaRevocada` y `BecaConcluida`.
  - Programas y presupuesto (Área 3): ya libera la reserva y el cupo ante `BecaRevocada`; esta HU agrega el cierre por `BecaConcluida`. Los eventos de cancelación por fin de beca se publican para trazabilidad y avisos.
  - Comunicaciones (Área 6): notifica a becario, finanzas y Dirección (el catálogo del Área 6 ya contempla `BecaRevocada` para finanzas, pero aún no `PagoPosteriorAlCambioDeEstado` ni `DesembolsoCancelado`; por acordar).
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `docs/ddd/area-5/06-agregado-beca.md`, `10-eventos-de-dominio.md`, `12-consistencia-y-concurrencia.md`.
