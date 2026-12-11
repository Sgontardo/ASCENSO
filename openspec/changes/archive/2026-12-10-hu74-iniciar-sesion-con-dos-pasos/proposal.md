# Proposal: HU-74 Iniciar sesión con verificación en dos pasos

## Why

El cliente exige que "cualquier persona con acceso a información financiera o de decisión —coordinadores, finanzas, dirección, comité— debe verificar su identidad con un segundo factor" (RN-12). Con solo una contraseña robada se podrían tomar decisiones sobre becas o ver datos financieros. Esta HU agrega el segundo factor al inicio de sesión del personal y garantiza que el servidor rechace toda operación de una sesión sin verificar.

## What Changes

- Al iniciar sesión, el sistema valida correo y contraseña y, según el rol (Coordinador, Miembro del comité interno o externo, Administrador financiero, Dirección), pide el código de la aplicación autenticadora (CA-74.2).
- Con un código correcto y vigente, abre la sesión marcada como verificada en dos pasos y registra `SesionIniciadaConDosPasos`.
- Primer ingreso: si el usuario no configuró su segundo factor, el sistema le muestra el código para vincular su aplicación y le pide confirmar un código; registra `SegundoFactorConfigurado` (FA-1).
- Tras 5 códigos incorrectos o vencidos, el inicio de sesión queda bloqueado 15 minutos, se registra `VerificacionEnDosPasosFallida` y se avisa al usuario (FA-2, CA-74.3).
- Una sesión sin segundo factor no puede usar pantallas ni servicios de esos roles, aunque entre por URL o llame directo al servidor (FA-3, CA-74.1, CA-74.4).
- Pérdida del dispositivo: la Dirección restablece el segundo factor (HU-75) y en el siguiente ingreso se aplica el primer ingreso (FA-4).
- Postulantes y becarios no tienen segundo factor (FA-5, CA-74.5).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `cuentas-y-autenticacion` (la crea la HU-73): se agregan el segundo factor obligatorio para el personal, el rechazo de sesiones sin verificar, la configuración en el primer ingreso y el bloqueo por códigos inválidos.

## Impact

- **Trazabilidad:**
  - Restricción técnica del cliente (segundo factor) y RF-37.
  - HU-74: CA-74.1 a CA-74.5 y FA-1 a FA-5.
  - Reglas RN-12 (segundo factor para el personal), RD-23 (verificación en el servidor) y RN-03 (bitácora).
  - Bitácora: `SesionIniciadaConDosPasos`, `SegundoFactorConfigurado`, `VerificacionEnDosPasosFallida`.
- **Microservicios:**
  - `Ascenso.Administracion` (**modificado**; contexto Identidad y Acceso): TOTP configurado en Keycloak como requisito para los roles internos y traducción de sus eventos a la bitácora.
  - Todos los microservicios con operaciones del personal: exigen en el JWT la marca de autenticación con segundo factor (`acr`/`amr`), como ya hace `Ascenso.Evaluacion` con su configuración de seguridad.
  - Comunicaciones (Área 6): aviso al usuario ante bloqueo.
- **Documentación de referencia:** `docs/ddd/area-7/06-agregado-usuario.md`, `09-servicio-de-autorizacion.md`, `14-eventos-de-dominio.md`, `17-trazabilidad-reglas.md` y `18-arquitectura-hexagonal-y-antipatrones.md`.
