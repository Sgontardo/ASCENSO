# Proposal: HU-73 Crear mi cuenta e iniciar sesión

## Why

Para registrar su perfil (HU-01) y postular, una persona necesita primero una cuenta propia y segura. RF-37 y la precondición de RF-01 piden crear cuentas de postulante con un correo verificado y una contraseña robusta, iniciar sesión solo con cuentas activas y proteger las cuentas contra intentos repetidos. La misma cuenta debe servir después como becario, sin duplicar identidades.

## What Changes

- El Postulante elige **Crear cuenta** e ingresa nombre, correo y contraseña (mínimo 10 caracteres, con letras y números) y acepta el tratamiento de datos personales.
- El sistema valida que el correo no esté registrado y que la contraseña cumpla la política; crea la cuenta pendiente de verificación con el rol Postulante, envía el enlace de verificación y registra `CuentaCreada`.
- Al abrir el enlace, la cuenta queda activa y se registra `CorreoVerificado`; el postulante inicia sesión y va a registrar su perfil (CA-73.1). Una cuenta sin verificar no puede iniciar sesión (CA-73.2).
- Correo ya registrado: se rechaza sin revelar datos y se ofrece recuperar la contraseña (FA-1, CA-73.3). Contraseña débil: se indica la política (FA-2).
- El enlace de verificación vence a las 24 horas y se puede reenviar (FA-3).
- Tras 5 intentos fallidos (configurable), la cuenta queda **Bloqueada** 15 minutos, se avisa al correo y se registra `CuentaBloqueada` (FA-4, CA-73.4).
- Recuperar contraseña con un enlace al correo; se registra `ContrasenaRestablecida` (FA-5).
- Al aceptar una oferta (HU-35), la misma cuenta recibe el rol Becario/a (FA-6, CA-73.5).

## Capabilities

### New Capabilities

- `cuentas-y-autenticacion`: cuentas, verificación del correo, inicio de sesión, bloqueo, recuperación de contraseña y segundo factor (Área 7, BC Identidad y Acceso). Esta HU agrega las cuentas de postulantes y becarios; la HU-74 agregará el segundo factor del personal a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-37 (control de acceso) y RF-01 (precondición del perfil).
  - HU-73: CA-73.1 a CA-73.5 y FA-1 a FA-6.
  - Reglas RD-23 (identidad verificada en el servidor) y RN-03 (bitácora); RNF de protección de datos personales y accesibilidad.
  - Bitácora: `CuentaCreada`, `CorreoVerificado`, `CuentaBloqueada`, `ContrasenaRestablecida`.
- **Microservicios:**
  - `Ascenso.Administracion` (**modificado**; contexto Identidad y Acceso), con su estructura hexagonal, su bitácora local y su outbox, que reutilizan las HU-74 a HU-77 y HU-79. Delega contraseñas, verificación, bloqueo y recuperación en Keycloak y guarda el agregado `Usuario` con sus roles.
  - Ofertas (Área 3): publica `OfertaDeBecaAceptada`, que agrega el rol Becario/a.
  - Postulaciones (Área 1): la HU-01 usa la cuenta para registrar el perfil.
  - Comunicaciones (Área 6): envía los enlaces y el aviso de bloqueo (o los envía Keycloak, según el diseño).
- **Documentación de referencia:** `docs/ddd/area-7/06-agregado-usuario.md`, `12-value-objects.md`, `13-servicios-fabricas-y-repositorios.md`, `14-eventos-de-dominio.md`, `17-trazabilidad-reglas.md` y `18-arquitectura-hexagonal-y-antipatrones.md`.
