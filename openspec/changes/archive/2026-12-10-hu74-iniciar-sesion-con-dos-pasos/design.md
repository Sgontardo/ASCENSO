# Design: HU-74 Iniciar sesión con verificación en dos pasos

> **Microservicio:** `Ascenso.Administracion` (`src/Administracion`, contexto Identidad y Acceso). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/cuentas-y-autenticacion/spec.md` (requisitos). Amplía `Ascenso.Administracion` y la configuración de Keycloak de la HU-73 (PR de la HU-73). `Ascenso.Evaluacion` (Área 2) ya valida el JWT de Keycloak en `Seguridad/ConfiguracionDeSeguridad.cs`.

Modelo de referencia:
- `docs/ddd/area-7/06-agregado-usuario.md` (estado del segundo factor), `09-servicio-de-autorizacion.md` (verificación de sesión con segundo factor), `14-eventos-de-dominio.md` y `18-arquitectura-hexagonal-y-antipatrones.md`.
- Nota de la HU: el código de un solo uso de las operaciones sensibles (HU-41, HU-43, HU-48) es adicional y se pide en el momento de la operación.

## Goals / Non-Goals

**Goals:**
- TOTP obligatorio en Keycloak para los usuarios con roles internos.
- Marca de autenticación con segundo factor en el JWT y política de autorización común que la exige en todos los servicios.
- Bitácora de inicio verificado, configuración y fallos.

**Non-Goals:**
- Códigos de un solo uso de operaciones sensibles (Áreas 3 y 4).
- Restablecer el segundo factor desde la administración (HU-75 FA-6).

## Decisions

### 1. TOTP en Keycloak
- *Required action* "Configure OTP" para los usuarios con roles internos que no lo tengan (FA-1). Flujo de autenticación del realm con paso OTP condicional por rol: los roles Postulante y Becario/a no lo ven (CA-74.5).
- Protección contra fuerza bruta del paso OTP: 5 intentos, 15 minutos (CA-74.3).

### 2. Marca en el token
El token de una sesión con OTP lleva `acr = "2fa"` (o `amr` con `otp`). Política `SesionConDosPasos` en un paquete compartido de seguridad: si el usuario tiene un rol interno y el token no trae la marca, responde 401 con un indicador para que el frontend lleve a la verificación (CA-74.1, CA-74.4). Se aplica por defecto a todos los endpoints del personal.

### 3. Bitácora
El *event listener* de Keycloak traduce `LOGIN` con OTP → `SesionIniciadaConDosPasos`, `UPDATE_TOTP` → `SegundoFactorConfigurado` y los fallos de OTP que llevan al bloqueo → `VerificacionEnDosPasosFallida`. El aviso de bloqueo sale por Comunicaciones.

### 4. Restablecimiento
`RestablecerSegundoFactor` (HU-75) borra la credencial OTP y vuelve a poner la *required action*; el siguiente ingreso sigue el FA-1 (FA-4).

## Risks / Trade-offs

- [Servicios que olvidan aplicar la política] → Mitigación: política por defecto en el paquete compartido y prueba de arquitectura que revisa que ningún endpoint interno quede sin ella.

## Open Questions

- Si se aceptan otros segundos factores además de TOTP (por ejemplo, llaves de seguridad).
