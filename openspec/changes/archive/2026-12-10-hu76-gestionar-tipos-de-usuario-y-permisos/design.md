# Design: HU-76 Gestionar tipos de usuario y permisos

> **Microservicio:** `Ascenso.Administracion` (`src/Administracion`, contexto Identidad y Acceso). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/tipos-de-usuario/spec.md` (requisitos). Amplía `Ascenso.Administracion` de la HU-73 (PR #30).

Modelo de referencia:
- `docs/ddd/area-7/07-agregado-tipo-de-usuario.md` (agregados `TipoDeUsuario` y `CatalogoDeIncompatibilidades`).
- `09-servicio-de-autorizacion.md`, `12-value-objects.md` (`Permiso`), `14-eventos-de-dominio.md` y `17-trazabilidad-reglas.md` (RD-24).
- Nota de diseño de la HU: la lista de operaciones es fija y la define el sistema; cada servicio verifica el permiso de la operación, no el nombre del tipo; las incompatibilidades se guardan como configuración.

## Goals / Non-Goals

**Goals:**
- Lista fija de permisos como enum compartido entre servicios.
- `TipoDeUsuario` con sus reglas: incompatibilidades, protección de la Dirección, tipo en uso, segundo factor obligatorio.
- Confirmación con conteo de usuarios afectados y bitácora con antes y después.

**Non-Goals:**
- Asignar tipos a usuarios (HU-75) y verificar permisos en cada operación (HU-77).

## Decisions

### 1. `Permiso` (lista fija)
Enum en un paquete compartido (`Ascenso.Seguridad.Permisos`) con las operaciones de todas las áreas. Agregar una operación nueva es un cambio de código; asignarla a tipos es configuración.

### 2. `TipoDeUsuario`
- `Crear(nombre, permisos, incompatibilidades)` y `CambiarPermisos(nuevos, incompatibilidades)`: rechazan cualquier par incompatible con el error `TipoDeUsuario.PermisosIncompatibles` que lista los choques (FA-1).
- Tipo Dirección: `CambiarPermisos` falla si faltan `GestionarUsuarios` o `GestionarTiposDeUsuario` (FA-4).
- `ExigeSegundoFactor` siempre verdadero para tipos internos; no hay método para cambiarlo (RN-12).
- Postulante y Becario/a no son `TipoDeUsuario` editables: son roles fijos (FA-5).
- Eliminar: el caso de uso consulta el número de usuarios Activos del tipo y falla si es mayor que cero (FA-3).

### 3. `CatalogoDeIncompatibilidades`
Pares de permisos guardados como configuración sembrada (los tres de RD-24 de la HU), que la Dirección podría ampliar más adelante.

### 4. Confirmación y bitácora
`PrevisualizarCambioDePermisos(tipo, nuevos)` devuelve el conteo de usuarios Activos afectados; `CambiarPermisosDeTipo` guarda y registra `PermisosDeTipoCambiados` (antes, después, usuario) en la bitácora local.

### 5. Aplicación inmediata
`PermisosDeTipoCambiados` invalida la caché de permisos del servicio de autorización (HU-77), así que el cambio rige desde la siguiente operación (CA-76.1).

## Risks / Trade-offs

- [Un permiso nuevo en código sin asignar a ningún tipo] → Mitigación: prueba que cada permiso del enum está en al menos un tipo base o documentado como reservado.

## Open Questions

- Lista definitiva de permisos por área (cada área debe entregar sus operaciones).
