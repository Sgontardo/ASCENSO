# Proposal: HU-42 Programar el calendario de desembolsos

## Why

Las becas deben pagarse según un calendario de fechas, montos y destinatario (RF-19), sin superar lo aprobado en la oferta de cada becario (RN-18). Hoy el equipo financiero lo arma a mano; sin el calendario no existen desembolsos que confirmar (HU-43). Esta HU también introduce en el servicio la información de las becas que viene de otros microservicios.

## What Changes

- El Administrador financiero ve la bandeja "Becas por programar" (becas Activas o Renovadas sin calendario en el periodo), elige una y la modalidad (Mensual, Por semestre o Pago directo a la universidad).
- El sistema propone el calendario según la modalidad (cuotas iguales por mes, un pago al inicio, o un pago a la universidad al inicio); el Administrador puede ajustar fechas o montos y confirma.
- El sistema rechaza un calendario cuya suma supere el monto aprobado del periodo, con fechas fuera del periodo o con montos no positivos.
- Solo se programa para becas Activas o Renovadas, con compromiso Aprobado si el programa lo exige y con datos de pago si el destinatario es el becario.
- Se puede agregar desembolsos a un calendario existente mientras no se supere el tope.
- Programar no consume presupuesto nuevo: el monto del periodo ya está comprometido desde la oferta o la renovación.
- Se informa al Becario con su calendario. Se registran `CalendarioDeDesembolsosProgramado` y `DesembolsoProgramado`.
- Al intentar registrar datos de pago, el Becario cuyos desembolsos van todos a la universidad recibe el aviso de que no los necesita (HU-40 FA-4).
- El servicio mantiene una réplica local de las becas (`becas_para_pagos`), alimentada por eventos del Área 5 (`BecaOtorgada`, `BecaActivada`, `BecaRenovada` y los cambios de estado).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de programación del calendario de desembolsos.

## Impact

- **Trazabilidad:** RF-19 · HU-42 (CA-42.1 a CA-42.6, FA-1 a FA-6), HU-40 FA-4 · reglas RN-17, RN-18, RN-12, RN-03 · invariantes INV-CAL-01 a 03.
- **Microservicios:**
  - `Ascenso.Desembolsos`: agregado `CalendarioDeDesembolsos` con `Desembolso`, réplica `becas_para_pagos`, API y bandeja.
  - Seguimiento (Área 5): **publica** `BecaOtorgada` y `BecaActivada` (con monto aprobado del periodo, programa, universidad y compromiso exigido) y `BecaRenovada`. Contrato por acordar.
  - Programas y presupuesto (Área 3): ya no publica eventos de beca hacia este servicio; si se requiere respaldo HTTP de beca otorgada (`IBecaOtorgadaPort`), correspondería al Área 5 (dueña de `Beca`), no al Área 3 (por acordar).
  - Comunicaciones (Área 6): consume el outbox para notificar al Becario (pendiente incorporar `BecarioDebeRegistrarDatosDePago` al catálogo del Área 6).
- **Documentación de referencia:** `docs/ddd/area-4/06-agregado-calendario-de-desembolsos.md`, `08-value-objects.md`, `09-servicios-fabricas-y-repositorios.md`, `10-eventos-de-dominio.md`, `11-casos-de-uso.md`, `13-trazabilidad-reglas.md`.