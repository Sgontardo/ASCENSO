# Proposal: HU-70 Registrar la bitácora de auditoría

## Why

La Fundación debe poder demostrar quién tomó cada decisión sobre un postulante o becario, cuándo y por qué, y que nadie alteró ese historial (RF-35, RNF de trazabilidad: "sin posibilidad de edición retroactiva silenciosa"). Todas las HU de las Áreas 1 a 7 declaran eventos de bitácora; esta HU define cómo se registran, cómo se protegen y qué pasa si el registro falla (RN-03, RD-22).

## What Changes

- Por cada decisión o cambio de estado declarado en la línea "Bitácora" de las HU, el sistema agrega un registro con fecha y hora del servidor, actor, rol, acción, entidad afectada, estado anterior y nuevo, justificación (cuando la HU la exige) y datos relevantes (CA-70.1).
- Las acciones de procesos programados quedan con actor **Sistema** y el nombre del proceso (CA-70.2).
- La decisión y su registro se confirman juntos: si el registro no se puede guardar, la decisión no se confirma y el usuario recibe un error para reintentar (FA-1, CA-70.4).
- Ningún rol, ni siquiera la Dirección, puede editar ni borrar registros, por pantalla ni por API; cada intento se rechaza y se registra como `IntentoDeAlteracionDeBitacora` (FA-2, CA-70.3).
- Cada registro lleva el resumen criptográfico del anterior. Un proceso diario verifica la cadena y, si algo no coincide, alerta a la Dirección y registra `IntegridadDeBitacoraComprometida` (FA-3, CA-70.5).
- Los datos del registro no incluyen datos sensibles completos: por ejemplo, una cuenta aparece solo con sus últimos 4 dígitos.

## Capabilities

### New Capabilities

- `bitacora-de-auditoria`: registro permanente, inmutable y verificable de cada decisión o cambio de estado de las Áreas 1 a 7 (Área 6, BC Auditoría y Cumplimiento). Esta HU agrega el registro; la HU-71 agregará la consulta y la exportación a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-35 (bitácora de auditoría) y RNF de trazabilidad.
  - HU-70: CA-70.1 a CA-70.5 y FA-1 a FA-3.
  - Reglas RN-03 (toda decisión en la bitácora, sin editar ni borrar) y RD-22 (solo se agregan registros; un intento de alterar queda como evento de seguridad); RD-25 (datos sensibles).
  - Bitácora: es la propia HU (`IntentoDeAlteracionDeBitacora`, `IntegridadDeBitacoraComprometida`).
- **Microservicios:**
  - `Ascenso.Reporteria` (**modificado**; el contexto Auditoría vive en este microservicio), con la bitácora consolidada, la verificación de integridad y, más adelante, la consulta (HU-71) y la exportación para auditoría (HU-72).
  - Todos los microservicios (Áreas 1 a 7): registran la bitácora en la misma transacción que la decisión, con el contrato `IBitacora` del núcleo compartido. El Área 2 ya lo hace con bitácora local más outbox (D-A2-03); `Ascenso.Reporteria` consolida esos registros.
  - Comunicaciones (Área 6): alerta a la Dirección ante alteraciones.
- **Documentación de referencia:** `docs/ddd/area-6/11-agregado-registro-de-bitacora.md`, `17-consistencia-y-concurrencia.md`, `18-trazabilidad-reglas.md`, `19-arquitectura-hexagonal-y-antipatrones.md` y `20-decisiones-y-supuestos.md` (inconsistencia 6).
