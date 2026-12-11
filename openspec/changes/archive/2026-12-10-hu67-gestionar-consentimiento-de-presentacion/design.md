# Design: HU-67 Dar o retirar el consentimiento de presentación al donante

> **Microservicio:** `Ascenso.Reporteria` (`src/Reporteria`, contexto Reportería). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/consentimiento-de-presentacion/spec.md` (requisitos). Es la primera HU del contexto Reportería del Área 6: todavía no existe código de ese contexto en `src/`.

Modelo de referencia:
- `docs/ddd/area-6/09-agregado-consentimiento-de-presentacion.md` (agregado, estados e invariantes).
- `13-value-objects.md`, `15-eventos-de-dominio.md`, `18-trazabilidad-reglas.md` (RN-22) y `19-arquitectura-hexagonal-y-antipatrones.md`.
- Inconsistencia 6 de `20-decisiones-y-supuestos.md` (monolito modular frente a microservicios): se sigue lo que hizo el Área 2, tres microservicios para las Áreas 6 y 7 (decidido el 2026-12-06).

## Goals / Non-Goals

**Goals:**
- Microservicio `Ascenso.Reporteria` con estructura hexagonal, base `ascenso_reporteria`, bitácora local y outbox.
- Agregado `ConsentimientoDePresentacion` con su historial, probado sin base de datos.
- Endpoints del becario para ver, otorgar y retirar el consentimiento.
- Consulta `ConsentimientosVigentes(programa, periodo)` que usará la HU-68.

**Non-Goals:**
- Generar el reporte de impacto (HU-68).
- Pantallas de Next.js.

## Decisions

### 1. Agregado `ConsentimientoDePresentacion`
- Identidad por beca: uno por `BecaId`. Estado `SinDecision`, `Otorgado` o `Retirado`.
- `Otorgar(becario, datosAutorizados, testimonio?, ahora)` y `Retirar(becario, ahora)` agregan una entrada al historial (fecha, hora, estado, datos) y registran `ConsentimientoOtorgado` o `ConsentimientoRetirado`.
- `DatosAutorizados` es un conjunto cerrado: `Nombre`, `Universidad`, `Carrera`, `Promedio`, `Testimonio`. Ingreso familiar, composición familiar e identificación no existen en el enum, así que no se pueden autorizar (CA-67.4).
- `AplicaA(periodo, fechaDeCorte)`: verdadero solo si el estado vigente a la fecha de corte es Otorgado y el periodo no es posterior al fin de la beca (FA-3).

**Patrones:** Aggregate, Value Object, Specification (`AplicaA`).

### 2. Fin de la beca
Manejadores de `BecaConcluida` y `BecaRevocada` guardan `PeriodoDeFin` en el consentimiento.

### 3. API
`GET /becas/{becaId}/consentimiento`, `POST .../otorgar` y `POST .../retirar`. Solo el becario dueño de la beca, tomado del JWT; un Coordinador o un tercero recibe 403.

### 4. Bitácora y notificación
Los eventos se escriben en la bitácora local en la misma transacción y se publican por outbox para que Comunicaciones envíe la confirmación al becario.

## Risks / Trade-offs

- [Varios donantes por programa] → Mitigación: el consentimiento es por beca y aplica a todos los donantes del programa, como dice la HU; si se necesita por donante, se amplía después.

## Open Questions

- Si el consentimiento debe poder darse por donante en vez de para todos los donantes del programa.
