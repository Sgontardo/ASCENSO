# Design: HU-78 Gestionar el calendario académico

> **Microservicio:** `Ascenso.Administracion` (`src/Administracion`, contexto Calendario académico). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/calendario-academico/spec.md` (requisitos). Es la primera HU del contexto Calendario del Área 7.

Modelo de referencia:
- `docs/ddd/area-7/10-agregado-calendario-academico.md` (agregado `CalendarioAcademico`, estados del periodo e invariantes).
- `12-value-objects.md` (`CodigoDePeriodo`, `RangoDeFechas`), `14-eventos-de-dominio.md`, `16-consistencia-y-concurrencia.md` y `17-trazabilidad-reglas.md` (RN-24).
- Nota de diseño de la HU: el cambio automático de periodo es un trabajo programado (Hangfire); programas, ciclos y reportes académicos guardan su periodo.
- Despliegue: se sigue el modelo del Área 2, tres microservicios para las Áreas 6 y 7 (decidido el 2026-12-06).

## Goals / Non-Goals

**Goals:**
- Microservicio `Ascenso.Administracion` con estructura hexagonal, base `ascenso_identidad`, bitácora local y outbox.
- Agregado `CalendarioAcademico` como raíz única de todos los periodos, para proteger "exactamente un Actual" y "sin solapamiento".
- Trabajos diarios de cambio de periodo y de aviso de periodo faltante.

**Non-Goals:**
- Lo que cada área hace con `PeriodoActualCambiado` (cada una lo maneja en sus HU).

## Decisions

### 1. Agregado `CalendarioAcademico`
- Un solo agregado con la lista de `Periodo` (entidad): `CodigoDePeriodo` (AAAA-N), `RangoDeFechas` y estado Futuro, Actual o Anterior.
- `CrearPeriodo`, `EditarPeriodo`, `EliminarPeriodo`, `ActivarAnticipadamente(codigo, justificacion)` y `CambiarSegunFecha(hoy)`.
- Invariantes: códigos únicos, sin solapamiento, exactamente un Actual, Anterior no editable, solo Futuro sin uso eliminable.
- Control de concurrencia optimista por versión: dos cambios simultáneos no pueden dejar dos Actuales (CA-78.3).

**Patrones:** Aggregate (raíz única para invariantes del conjunto), Value Object.

### 2. Periodo en uso
Puerto `IConsultaDeUsoDePeriodo` que pregunta a las Áreas 1, 3 y 5 si hay ciclos, programas o becas ligados antes de eliminar (CA-78.6).

### 3. Trabajos programados (Hangfire)
- `CambiarPeriodoSegunFecha` diario a la medianoche de la Fundación: si un Futuro empieza hoy, lo activa y publica `PeriodoActualCambiado`.
- `VerificarPeriodoSiguiente` diario: 30 días antes del fin del Actual, sin Futuro, publica `PeriodoSiguienteFaltante` (aviso a la Dirección por Comunicaciones, una vez).

### 4. Trabajo en curso
`PeriodoActualCambiado` es solo un aviso: no cambia el periodo de nada que ya exista. Cada área conserva el periodo de sus renovaciones, reportes y desembolsos (CA-78.4). Los periodos Anteriores se exponen en `GET /periodos` para los filtros (CA-78.5).

## Risks / Trade-offs

- [Zona horaria del cambio de periodo] → Mitigación: medianoche de la zona de la Fundación.

## Open Questions

- Si el código de periodo admite más de dos periodos por año (por ejemplo, 2026-3 para cursos intensivos).
