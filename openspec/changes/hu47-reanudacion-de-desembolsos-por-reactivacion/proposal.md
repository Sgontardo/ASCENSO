# Proposal: HU-47 Reactivar una beca y reanudar sus desembolsos

## Why

Cuando el Coordinador reactiva una beca suspendida (RF-21, RF-27), la beca debe pasar de `Suspendida` a `Activa` (verificando matrícula vigente y justificación, acuerdo A1/A2 en `Ascenso.GestionDeBecas`) y, al propagarse el evento `BecaReactivada`, sus desembolsos Detenidos del periodo vigente deben volver a Programado para reanudar los pagos en `Ascenso.Desembolsos`; los de un periodo ya cerrado no se reanudan y su monto vuelve al disponible del programa.

## What Changes

- En `Ascenso.GestionDeBecas` (acuerdo A2): se implementa `Beca.Reactivar` (`INV-BEC-05`, `VerificacionDeMatricula`, `ContextoDeDecision`), el handler `ReactivarBeca` (con `IConflictoDeInteresPort` y `IProveedorEstatusAcademico`/constancia) y el endpoint `POST /api/seguimiento/becas/{becaId}/reactivar`, publicando `BecaReactivada` por outbox.
- En `Ascenso.Desembolsos`: al recibir `BecaReactivada`, el sistema devuelve a Programado los desembolsos Detenidos del periodo vigente.
- Si la fecha de un desembolso Detenido ya pasó, queda Programado con la fecha de hoy, para que el Administrador financiero la ajuste.
- Los Detenidos de un periodo anterior se cancelan y se publica `DesembolsoCancelado` para que el programa libere el monto.
- Se actualiza la réplica `becas_para_pagos` (estado Activa, sin suspensión vigente).
- Se notifica a finanzas; se registran `DesembolsoReanudado` y `DesembolsoCancelado`.
- Idempotente y tolerante a eventos duplicados o fuera de orden.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de reanudación de desembolsos ante la reactivación de la beca.

## Impact

- **Trazabilidad:** RF-21, RF-27 · HU-47 CA-47.1 a CA-47.4, FA-3, FA-4 · reglas RN-19, RN-03, RD-16 · invariantes INV-CAL-11, INV-BEC-02, INV-BEC-04, INV-BEC-05, INV-BEC-12.
- **Microservicios:**
  - `Ascenso.GestionDeBecas`: `Beca.Reactivar`, handler `ReactivarBeca` y endpoint `POST /api/seguimiento/becas/{becaId}/reactivar`; publica `BecaReactivada` por outbox (acuerdo A2; depende de HU-52 para la verificación vía proveedor; mantiene la constancia verificada como vía alternativa).
  - `Ascenso.Desembolsos`: método `ReanudarDetenidos`, manejador de `BecaReactivada`.
  - Programas y presupuesto (Área 3): ya proyecta `BecaReactivada`; esta HU incorpora el consumo financiero de `DesembolsoCancelado` por periodo cerrado.
  - Comunicaciones (Área 6): notifica al becario y a finanzas (pendiente incorporar el aviso a finanzas en el catálogo del Área 6, donde `BecaReactivada` hoy solo notifica al Becario).
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `docs/ddd/area-5/06-agregado-beca.md`, `10-eventos-de-dominio.md`, `12-consistencia-y-concurrencia.md`.
