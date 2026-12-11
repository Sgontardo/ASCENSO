# Proposal: HU-71 Consultar la bitácora de auditoría

## Why

Registrar las decisiones (HU-70) no sirve de mucho si la Dirección no puede encontrarlas cuando le preguntan quién decidió algo, cuándo y por qué. RF-35 pide consultar la bitácora por postulación, beca, persona, actor, acción y fechas, en modo de solo lectura y respetando el alcance de cada rol, para responder ante revisiones y garantizar la transparencia.

## What Changes

- La Dirección entra a **Bitácora de auditoría** y filtra por postulación o beca, persona (identificación), actor, tipo de acción, programa y rango de fechas.
- El sistema muestra los registros en orden cronológico con fecha y hora, actor y rol, acción, entidad, estado anterior y nuevo y justificación, sin opciones de edición (CA-71.1, CA-71.2, CA-71.3).
- La Dirección abre el detalle de un registro o exporta el resultado en CSV o PDF; cada exportación registra `BitacoraExportada`.
- Sin resultados, el sistema lo informa y conserva los filtros (FA-1).
- Un Coordinador solo ve los registros de sus programas (FA-2, CA-71.4).
- Administrador financiero, Miembro del comité, Postulante y Becario no acceden (FA-3, CA-71.5); el becario ve su propia línea de tiempo en la HU-61.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `bitacora-de-auditoria` (la crea la HU-70): se agregan la búsqueda, el alcance por rol y la exportación.

## Impact

- **Trazabilidad:**
  - RF-35 (bitácora de auditoría).
  - HU-71: CA-71.1 a CA-71.5 y FA-1 a FA-3.
  - Reglas RN-03 (bitácora), RN-12 (verificación en dos pasos); RNF de confidencialidad.
  - Bitácora: `BitacoraExportada`.
- **Microservicios:**
  - `Ascenso.Reporteria` (**modificado**; contexto Auditoría). Cambios: consulta de la bitácora consolidada con filtros y alcance, y exportación.
  - Identidad y Acceso (Área 7): permiso de consultar la bitácora y alcance por programa.
- **Documentación de referencia:** `docs/ddd/area-6/11-agregado-registro-de-bitacora.md`, `16-casos-de-uso.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.
