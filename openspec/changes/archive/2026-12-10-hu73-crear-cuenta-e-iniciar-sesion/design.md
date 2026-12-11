# Design: HU-73 Crear mi cuenta e iniciar sesión

> **Microservicio:** `Ascenso.Administracion` (`src/Administracion`, contexto Identidad y Acceso). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/cuentas-y-autenticacion/spec.md` (requisitos). Es la primera HU del Área 7: todavía no existe código de Identidad y Acceso en `src/`. El Área 2 ya valida el JWT de Keycloak en `Ascenso.Evaluacion`.

Modelo de referencia:
- `docs/ddd/area-7/06-agregado-usuario.md` (agregado `Usuario`, estados, roles e invariantes).
- `12-value-objects.md`, `13-servicios-fabricas-y-repositorios.md` (`IProveedorDeIdentidad`), `14-eventos-de-dominio.md`, `17-trazabilidad-reglas.md` y `18-arquitectura-hexagonal-y-antipatrones.md`.
- Nota de diseño de la HU: la gestión de usuarios y contraseñas se delega en Keycloak.
- Inconsistencia de despliegue de `docs/ddd/area-7/19-decisiones-y-supuestos.md`: se sigue el modelo del Área 2, tres microservicios para las Áreas 6 y 7 (decidido el 2026-12-06).

## Goals / Non-Goals

**Goals:**
- Microservicio `Ascenso.Administracion` con estructura hexagonal, base `ascenso_identidad`, bitácora local y outbox.
- Registro, verificación, bloqueo y recuperación delegados en Keycloak detrás de `IProveedorDeIdentidad`.
- Agregado `Usuario` local con roles (Postulante, Becario/a) y estado.

**Non-Goals:**
- Segundo factor del personal (HU-74) y usuarios internos (HU-75).
- Pantallas de Next.js (las de inicio de sesión pueden ser las de Keycloak con tema propio).

## Decisions

### 1. Keycloak como proveedor de identidad
- Realm `ascenso` con registro de usuarios habilitado, política de contraseñas (longitud mínima 10, letras y números), verificación de correo obligatoria con vencimiento de 24 horas y protección contra fuerza bruta (5 intentos, 15 minutos).
- `IProveedorDeIdentidad` (puerto de salida) con `CrearUsuario`, `EnviarVerificacion`, `ReenviarVerificacion` y `EnviarRecuperacion`; adaptador con la API de administración de Keycloak.
- Los eventos de Keycloak (registro, verificación, bloqueo, restablecimiento) se reciben con un *event listener* y se traducen a `CuentaCreada`, `CorreoVerificado`, `CuentaBloqueada` y `ContrasenaRestablecida` en la bitácora local.

### 2. Agregado `Usuario`
- `Usuario` con `UsuarioId` (igual al `sub` del JWT), correo, nombre, estado (PendienteDeVerificacion, Activo, Bloqueado, Desactivado) y roles.
- `AsignarRolBecario()` es idempotente: agrega el rol a la misma cuenta (CA-73.5), en respuesta a `OfertaDeBecaAceptada`.
- Invariante: un correo pertenece a una sola cuenta (índice único).

**Patrones:** Aggregate, Adapter (Keycloak), Anti-Corruption Layer.

### 3. Correo duplicado sin revelar datos
`CrearCuentaDePostulante` responde con el mismo mensaje genérico y la oferta de recuperar la contraseña, sin decir de qué tipo es la cuenta existente (CA-73.3).

### 4. Inicio de sesión
Flujo OIDC de Keycloak (Authorization Code con PKCE). Una cuenta sin verificar no recibe token (CA-73.2). Al primer inicio, el frontend lleva al registro del perfil (HU-01).

## Risks / Trade-offs

- [Dependencia de Keycloak] → Mitigación: puerto `IProveedorDeIdentidad`; pruebas con un contenedor de Keycloak.
- [Correos de Keycloak frente a los de Comunicaciones] → Mitigación: usar el SMTP de Keycloak para enlaces de verificación y recuperación; el aviso de bloqueo puede salir por Comunicaciones.

## Open Questions

- Si los correos de verificación y recuperación los envía Keycloak o el Área 6.
