# Design: HU-75 Gestionar usuarios internos y evaluadores externos

> **Microservicio:** `Ascenso.Administracion` (`src/Administracion`, contexto Identidad y Acceso). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/usuarios-internos/spec.md` (requisitos). Amplía `Ascenso.Administracion` y Keycloak de las HU-73 y HU-74 (PR #30 y #31), y usa el catálogo de tipos de usuario de la HU-76. Nada de eso está mergeado todavía en develop.

Modelo de referencia:
- `docs/ddd/area-7/06-agregado-usuario.md` (usuario interno, alcance, estados, invariante de la última Dirección).
- `07-agregado-tipo-de-usuario.md` (permisos e incompatibilidades), `09-servicio-de-autorizacion.md`, `14-eventos-de-dominio.md` y `16-consistencia-y-concurrencia.md`.
- Nota de diseño de la HU: las cuentas viven en Keycloak; la plataforma guarda el tipo de usuario y el alcance por programa. No existe el borrado físico.

## Goals / Non-Goals

**Goals:**
- Casos de uso de alta, cambio de tipo y alcance, desactivación, reactivación y restablecimiento del segundo factor, solo para la Dirección.
- Cambios de permisos efectivos desde la siguiente operación.
- Invariante de al menos una Dirección activa con control de concurrencia.

**Non-Goals:**
- Editar los tipos de usuario y sus permisos (HU-76).
- La verificación de permisos en cada servicio (HU-77).

## Decisions

### 1. `Usuario` interno
- `CrearInterno(nombre, correo, tipo, alcance, externo?, institucion?)` → Activo; `UsuarioInternoCreado`. Un externo solo admite tipos de comité y alcance de comité (FA-2).
- `CambiarTipoYAlcance(tipo, alcance)` → `PermisosDeUsuarioCambiados` con antes y después.
- `Desactivar(motivo)`, `Reactivar()`, `RestablecerSegundoFactor()`.
- No hay método de borrado (CA-75.6).

**Patrones:** Aggregate, Domain Event, Specification (tipo compatible con externo).

### 2. Keycloak
`IProveedorDeIdentidad` amplía con `Invitar` (correo con acción de fijar contraseña y configurar OTP), `CerrarSesiones`, `Deshabilitar`, `Habilitar` y `BorrarCredencialOtp`.

### 3. Efecto inmediato
Tipo y alcance no viajan en el JWT: cada servicio los consulta al servicio de autorización en cada operación (con caché corta invalidada por `PermisosDeUsuarioCambiados`), así que un cambio aplica desde la siguiente operación sin cerrar sesión (CA-75.4). Ver HU-77.

### 4. Última Dirección
La comprobación de "única Dirección activa" se hace dentro de una transacción serializable o con un bloqueo sobre el conteo, para que dos desactivaciones simultáneas no dejen la plataforma sin Dirección (CA-75.7).

### 5. Evaluador desactivado
`UsuarioDesactivado` sale por outbox; el Área 2 anula las evaluaciones Asignadas o En borrador y avisa al Coordinador (CA-75.5); el Área 6 anula los plazos del comité.

### 6. Correos duplicados
Índice único de correo entre todas las cuentas (postulantes, becarios e internos), así que un correo de becario no puede reutilizarse para personal (CA-75.2).

## Risks / Trade-offs

- [Caché de permisos] → Mitigación: invalidación por evento y vencimiento corto (por ejemplo, 30 segundos).

## Open Questions

- Si un Coordinador puede proponer evaluadores externos desde la plataforma (actor secundario de la HU) o lo pide por fuera.
