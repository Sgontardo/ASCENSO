# Design: HU-71 Consultar la bitácora de auditoría

> **Microservicio:** `Ascenso.Reporteria` (`src/Reporteria`, contexto Auditoría). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/bitacora-de-auditoria/spec.md` (requisitos). Consulta la bitácora consolidada de `Ascenso.Reporteria`, que crea la HU-70 (PR de la HU-70).

Modelo de referencia:
- `docs/ddd/area-6/11-agregado-registro-de-bitacora.md` (estructura del registro).
- `16-casos-de-uso.md` (`ConsultarBitacora`, `ExportarBitacora`) y `19-arquitectura-hexagonal-y-antipatrones.md`.

## Goals / Non-Goals

**Goals:**
- Consulta paginada con filtros combinables y orden cronológico.
- Alcance por rol aplicado en el servidor.
- Exportación CSV o PDF registrada en la bitácora.

**Non-Goals:**
- Línea de tiempo del becario (HU-61, Área 5).
- Exportación para auditorías externas (HU-72).

## Decisions

### 1. Consulta
`ConsultarBitacora(filtros, pagina)` sobre la tabla consolidada con índices por entidad, persona, actor, acción, programa y fecha. Solo lectura: la API no expone operaciones de edición (CA-71.3).

### 2. Alcance
El servicio de autorización del Área 7 devuelve el alcance del usuario: Dirección = todo; Coordinador = sus programas, que se agregan como filtro obligatorio (CA-71.4). Los demás tipos no tienen el permiso `ConsultarBitacora` y reciben 403 (CA-71.5). Se exige sesión con segundo factor.

### 3. Exportación
`ExportarBitacora(filtros, formato)` genera CSV o PDF del resultado; resultados grandes pasan a un trabajo de Hangfire con aviso al terminar. Registra `BitacoraExportada` (usuario, filtros, formato) en la propia bitácora.

### 4. Persona
El filtro por persona usa la identificación, que se resuelve a `PersonaId` con el Área 1; la bitácora guarda identificadores, no la identificación completa.

## Risks / Trade-offs

- [Consultas lentas con mucho volumen] → Mitigación: índices compuestos y paginación por cursor.

## Open Questions

- Límite de filas para exportar en la misma petición.
