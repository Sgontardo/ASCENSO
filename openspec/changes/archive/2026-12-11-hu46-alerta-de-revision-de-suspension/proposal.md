# Proposal: HU-46 Alertar la fecha de revisión de una suspensión

## Why

Una beca suspendida con fecha de revisión es dinero retenido: sus desembolsos están Detenidos y el presupuesto sigue comprometido. Hoy el seguimiento depende de que alguien recuerde revisar el caso y algunos casos se pierden (contexto del PRD). El Coordinador debe ser avisado el día en que vence la revisión para decidir si reactiva la beca (HU-47) o la revoca (HU-48), y el aviso debe repetirse hasta que decida (RF-21).

## What Changes

- Un proceso programado diario busca las suspensiones Vigentes cuya fecha de revisión es hoy o ya pasó, y por cada una genera una alerta en el panel del Coordinador responsable y le envía un correo con el becario, el programa, el motivo, los días suspendida y un enlace directo a la beca.
- El aviso se repite cada 7 días (configurable) mientras la suspensión siga Vigente y vencida; a partir del tercer aviso también se informa a la Dirección.
- No se alertan las suspensiones indefinidas ni las resueltas (beca reactivada o revocada).
- Si la suspensión es de tipo pausa solicitada, la fecha de revisión es el fin de la pausa y el aviso pide verificar el estatus académico del becario para reactivar.
- Si el Coordinador pospone la fecha de revisión, el comando `PosponerRevisionDeSuspension` se expone en `Ascenso.GestionDeBecas` (acuerdo A2) y publica `FechaDeRevisionModificada`; `Ascenso.Desembolsos` actualiza la fecha y no avisa hasta entonces.
- El aviso nunca cambia el estado de la beca: sigue Suspendida hasta que alguien decida.
- El servicio consume los eventos de Seguimiento `BecaSuspendida`, `FechaDeRevisionModificada`, `BecaReactivada` y `BecaRevocada` para mantener su propio seguimiento de revisiones.
- Se registra `RevisionDeSuspensionVencida` en la bitácora del servicio, en la misma transacción que el aviso; si no puede registrarse, el aviso no se cuenta y se reintenta.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de alerta de la fecha de revisión de una suspensión.

## Impact

- **Trazabilidad:** RF-21 · HU-46 (CA-46.1 a CA-46.5, FA-1 a FA-5) · reglas RN-19, RN-03 · RNF de procesamiento en segundo plano.
- **Microservicios:**
  - `Ascenso.Desembolsos`: nuevo agregado `RevisionDeSuspension`, proceso diario, panel de alertas del Coordinador. Reutiliza la réplica `becas_para_pagos` (HU-42, HU-45).
  - `Ascenso.GestionDeBecas`: método `Beca.PosponerRevisionDeSuspension`, comando/endpoint `POST /api/seguimiento/becas/{becaId}/suspension/posponer-revision` y publicación de `FechaDeRevisionModificada` (acuerdo A2). También incluye `suspensionId` y `programaId` en `BecaSuspendida`.
  - Programas (Área 3) / áreas vecinas: se necesita consultar el Coordinador responsable del programa y los nombres del becario y del programa (`IContextoDeBecaPort`); hoy no existe endpoint por `becaId` en Área 3. Origen y contrato por acordar.
  - Comunicaciones (Área 6): **consume** `RevisionDeSuspensionVencida` por outbox para el correo al Coordinador y, desde el tercer aviso, a la Dirección (evento aún no incluido en el catálogo del Área 6; por acordar).
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md` (sección "Efecto de la beca"), `10-eventos-de-dominio.md`, `11-casos-de-uso.md`, `12-consistencia-y-concurrencia.md`, `13-trazabilidad-reglas.md`.
