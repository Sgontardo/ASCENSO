# Proposal: HU-75 Gestionar usuarios internos y evaluadores externos

## Why

El personal de la Fundación (Coordinadores, comité, finanzas, Dirección) y los evaluadores externos necesitan cuentas con el tipo de usuario y el alcance justos para su trabajo: cada persona debe ver y decidir solo sobre los programas que le corresponden (RF-37). La Dirección necesita dar de alta, cambiar y desactivar esas cuentas sin perder nunca el historial de lo que cada uno decidió.

## What Changes

- La Dirección abre **Usuarios › Nuevo usuario** e ingresa nombre, correo, tipo de usuario y alcance (todos los programas o una lista). El sistema valida que el correo no sea de otro usuario y que el tipo no combine permisos incompatibles (RD-24); crea el usuario Activo, envía la invitación y registra `UsuarioInternoCreado` (CA-75.1). En su primer ingreso el usuario fija su contraseña y configura el segundo factor (HU-74).
- Un correo de Postulante o Becario se rechaza: la misma persona no puede ser postulante y personal a la vez (FA-1, CA-75.2).
- **Evaluador externo**: se marca Externo con su institución; su alcance solo puede ser el comité de uno o más programas y no ve datos financieros ni de otros programas (FA-2, CA-75.3).
- **Cambiar tipo o alcance**: aplica desde la siguiente operación, sin esperar a cerrar sesión, y se registra `PermisosDeUsuarioCambiados` con el valor anterior y el nuevo (FA-3, CA-75.4).
- **Desactivar** con motivo: se cierran sus sesiones y se registra `UsuarioDesactivado`; si es evaluador con evaluaciones Asignadas o En borrador, se anulan y se avisa al Coordinador (FA-4, CA-75.5). Nunca se borra un usuario con historial (CA-75.6).
- No se puede desactivar ni cambiar de tipo al único usuario Activo de Dirección (FA-5, CA-75.7).
- **Restablecer el segundo factor** (`SegundoFactorRestablecido`, FA-6) y **reactivar** conservando el historial (`UsuarioReactivado`, FA-7).

## Capabilities

### New Capabilities

- `usuarios-internos`: alta, cambio de tipo y alcance, desactivación, reactivación y restablecimiento del segundo factor del personal y de los evaluadores externos (Área 7, BC Identidad y Acceso).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-37 (control de acceso).
  - HU-75: CA-75.1 a CA-75.7 y FA-1 a FA-7.
  - Reglas RN-12 (segundo factor), RD-23 (verificación en el servidor), RD-24 (permisos incompatibles) y RN-03 (bitácora).
  - Bitácora: `UsuarioInternoCreado`, `PermisosDeUsuarioCambiados`, `UsuarioDesactivado`, `UsuarioReactivado`, `SegundoFactorRestablecido`.
- **Microservicios:**
  - `Ascenso.Administracion` (**modificado**; contexto Identidad y Acceso). Cambios en el dominio: `Usuario` interno con tipo, alcance (`AlcanceDeProgramas`) y marca de externo; uso del catálogo de tipos de la HU-76.
  - Evaluación (Área 2): consume `UsuarioDesactivado` para anular las evaluaciones pendientes y avisar al Coordinador (HU-14 FA-3, HU-16 FA-3).
  - Comunicaciones (Área 6): invitación, aviso de cambio de permisos y de desactivación; anula los plazos del comité.
  - Todos los servicios: leen tipo y alcance en cada operación (HU-77).
- **Documentación de referencia:** `docs/ddd/area-7/06-agregado-usuario.md`, `07-agregado-tipo-de-usuario.md`, `09-servicio-de-autorizacion.md`, `14-eventos-de-dominio.md` y `16-consistencia-y-concurrencia.md`.
