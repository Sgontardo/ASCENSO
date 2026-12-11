# Design: HU-70 Registrar la bitácora de auditoría

> **Microservicio:** `Ascenso.Reporteria` (`src/Reporteria`, contexto Auditoría). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/bitacora-de-auditoria/spec.md` (requisitos). Es transversal: cada microservicio registra su bitácora, y el contexto Auditoría la consolida y la protege.

Modelo de referencia:
- `docs/ddd/area-6/11-agregado-registro-de-bitacora.md` (agregado `RegistroDeBitacora`, encadenamiento, contrato `IBitacora`).
- `17-consistencia-y-concurrencia.md` (decisión y registro en la misma transacción), `18-trazabilidad-reglas.md` (RN-03, RD-22) y `19-arquitectura-hexagonal-y-antipatrones.md`.
- Inconsistencia 6 de `20-decisiones-y-supuestos.md`: con microservicios, la bitácora "en la misma transacción" pasa a ser una bitácora local por servicio, consolidada por el Área 6. Es lo que ya hace el Área 2 (D-A2-03, bitácora local con outbox).
- Nota de diseño de la HU: el registro como aspecto transversal (AOP) sobre los casos de uso que deciden.

## Goals / Non-Goals

**Goals:**
- Contrato `IBitacora` en el núcleo compartido y un *behavior* de aplicación que registra en la misma transacción que la decisión.
- Microservicio `Ascenso.Reporteria` que consolida los registros de todos los servicios, encadenados con resumen criptográfico.
- Inmutabilidad en dos niveles: sin operaciones de edición en la API y permisos de base de datos solo `INSERT` y `SELECT`.
- Verificación diaria de la cadena con alerta a la Dirección.

**Non-Goals:**
- Consultar y exportar la bitácora (HU-71).
- Exportación para auditorías externas (HU-72).

## Decisions

### 1. Registro local en cada servicio (AOP)
- Un *behavior* de MediatR (`BitacoraBehavior`), como el del Área 2, toma los eventos de dominio de la operación y escribe los registros en la tabla `bitacora` del servicio dentro de la misma transacción (FA-1, CA-70.4). Si falla, la transacción se revierte y el usuario recibe un error.
- Actor: usuario del JWT o `Sistema:<NombreDelProceso>` para trabajos de Hangfire (CA-70.2).
- `EnmascaradorDeDatosSensibles` filtra los datos antes de guardarlos: cuentas con los últimos 4 dígitos y campos prohibidos eliminados.
- Validador de justificación para las acciones que la exigen (catálogo por acción).

### 2. Consolidación en `Ascenso.Reporteria`
- Cada registro local se publica por outbox; `Ascenso.Reporteria` lo agrega a `RegistroDeBitacora` con número de secuencia y `Resumen = SHA-256(registro + ResumenAnterior)`.
- Idempotencia por id del registro de origen: a lo sumo un registro consolidado por decisión.

**Patrones:** Aspect (behavior), Outbox, Hash chain.

### 3. Inmutabilidad
- La API de Auditoría no tiene endpoints de edición ni borrado; cualquier `PUT`, `PATCH` o `DELETE` sobre la bitácora responde 405 y registra `IntentoDeAlteracionDeBitacora` (FA-2).
- El usuario de base de datos del servicio solo tiene `INSERT` y `SELECT` sobre la tabla; un *trigger* rechaza `UPDATE` y `DELETE`.

### 4. Verificación de integridad
Trabajo diario de Hangfire que recorre la cadena; ante la primera diferencia registra `IntegridadDeBitacoraComprometida` y alerta a la Dirección por Comunicaciones (FA-3).

## Risks / Trade-offs

- [Retraso entre la bitácora local y la consolidada] → Mitigación: la bitácora local ya garantiza el registro junto con la decisión; la consolidada es eventual.
- [Volumen de la cadena] → Mitigación: verificación incremental desde el último punto verificado, con una verificación completa semanal.

## Open Questions

- Validar con el equipo la bitácora local por servicio más la consolidación (inconsistencia 6).
- Catálogo de acciones que exigen justificación, por área.
