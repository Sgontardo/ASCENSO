# Proposal: HU-76 Gestionar tipos de usuario y permisos

## Why

Las responsabilidades del personal cambian: un día los Coordinadores necesitan exportar reportes, otro día se crea un tipo nuevo para un rol de apoyo. Si los permisos estuvieran fijos en el código, cada ajuste exigiría un cambio del sistema. RF-37 pide que la Dirección defina qué operaciones puede hacer cada tipo de usuario, sin permitir combinaciones peligrosas (RD-24) y sin dejar la plataforma sin administración.

## What Changes

- La Dirección abre **Tipos de usuario** y ve los tipos base (Coordinador de programa, Miembro del comité evaluador, Administrador financiero, Dirección) con sus permisos.
- Marca o desmarca permisos de una **lista fija de operaciones** (verificar postulaciones, asignar evaluadores, evaluar, emitir ranking, aprobar programas, registrar aportes, confirmar desembolsos, revocar becas, ver datos socioeconómicos, exportar reportes, gestionar usuarios…).
- El sistema impide combinar permisos incompatibles e indica cuáles chocan: evaluar con emitir ranking, registrar con confirmar desembolsos, editar rúbricas con registrar desembolsos (FA-1, CA-76.2).
- Muestra cuántos usuarios se verán afectados y pide confirmar; al confirmar guarda y registra `PermisosDeTipoCambiados` con la lista anterior y la nueva (CA-76.5).
- El cambio aplica a todos los usuarios del tipo desde su siguiente operación (CA-76.1).
- La Dirección puede crear tipos nuevos con nombre único (FA-2, `TipoDeUsuarioCreado`).
- Un tipo con usuarios Activos no se puede eliminar (FA-3, CA-76.3).
- Al tipo Dirección no se le pueden quitar gestionar usuarios ni gestionar tipos de usuario (FA-4, CA-76.4).
- Postulante y Becario/a no son editables (FA-5).

## Capabilities

### New Capabilities

- `tipos-de-usuario`: catálogo de tipos de usuario con permisos de una lista fija de operaciones, incompatibilidades y reglas de protección (Área 7, BC Identidad y Acceso).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-37 (control de acceso).
  - HU-76: CA-76.1 a CA-76.5 y FA-1 a FA-5.
  - Reglas RN-12 (segundo factor para todo tipo interno), RD-24 (permisos incompatibles) y RN-03 (bitácora); RN-25 (separación entre evaluación y finanzas).
  - Bitácora: `TipoDeUsuarioCreado`, `PermisosDeTipoCambiados`.
- **Microservicios:**
  - `Ascenso.Administracion` (**modificado**; contexto Identidad y Acceso). Cambios en el dominio: agregados `TipoDeUsuario` y `CatalogoDeIncompatibilidades`; lista fija de operaciones (`Permiso`).
  - Todos los servicios: verifican el permiso de la operación, no el nombre del tipo (HU-77).
- **Documentación de referencia:** `docs/ddd/area-7/07-agregado-tipo-de-usuario.md`, `09-servicio-de-autorizacion.md`, `12-value-objects.md`, `14-eventos-de-dominio.md` y `17-trazabilidad-reglas.md`.
