# 16 · Consistencia y concurrencia

## Escenarios

| Escenario | Estrategia |
|---|---|
| La Dirección cambia los permisos de un tipo o el alcance de un usuario mientras ese usuario opera | La autorización lee tipo, permisos y alcance del modelo en cada operación, con caché de pocos segundos **invalidada por evento** (`PermisosDeTipoCambiados`, `PermisosDeUsuarioCambiados`, `UsuarioDesactivado`); el cambio aplica en la siguiente operación sin cerrar sesión (CA-75.4, CA-76.1, D-A7-06). |
| Dos desactivaciones simultáneas de los dos últimos usuarios de Dirección | `GuardianDeDireccion` cuenta la Dirección activa antes de desactivar (I-U4). ⚠️ Como son dos agregados `Usuario` distintos, la concurrencia optimista de cada uno **no** basta; queda pendiente en [19](19-decisiones-y-supuestos.md) §4 (por ejemplo, serializar estas operaciones con un candado). |
| Dos declaraciones simultáneas del mismo conflicto | Índice único `(declarante, postulante)`; la segunda informa que ya existe (I-CI2). |
| Dos ediciones simultáneas del calendario (crear periodo, cambio anticipado) | `CalendarioAcademico` es una sola instancia con `Version` como token de concurrencia: el segundo guardado falla y se reintenta contra el estado actual, revalidando I-CA1 e I-CA2. |
| El cambio de periodo automático y una activación anticipada el mismo día | Mismo mecanismo: concurrencia optimista sobre el calendario; solo uno queda `Actual`. |
| Intentos fallidos de inicio de sesión concurrentes | El conteo y el bloqueo los aplica el proveedor de identidad (bloqueo por fuerza bruta); la ACL refleja `CuentaBloqueada`. |
| El mismo evento de integración (por ejemplo `OfertaDeBecaAceptada`) llega dos veces | Consumidores idempotentes por `eventoId`; `AgregarRolBecario` además es idempotente por diseño. |

## Concurrencia optimista (EF Core)

`Usuario`, `TipoDeUsuario`, `CatalogoDeIncompatibilidades`, `ResponsableAlterno` y `CalendarioAcademico` tienen una propiedad `Version` configurada como token de concurrencia. Un `DbUpdateConcurrencyException` se traduce en un reintento acotado o en un resultado de negocio ("los datos cambiaron, recargue").

## Publicación de eventos y outbox

1. Los agregados acumulan sus eventos de dominio; no los publican.
2. El caso de uso guarda el agregado, llama `IBitacora.Registrar` (Área 6) y escribe los eventos de integración en la tabla *outbox* **en la misma transacción**.
3. Un trabajo en segundo plano los envía **después del commit**.

## Proveedor de identidad

Las operaciones que tocan Keycloak (crear cuenta, cerrar sesiones, restablecer el segundo factor) van por el puerto `IProveedorDeIdentidad` y no comparten transacción con PostgreSQL. `Usuario` es la fuente de verdad de la autorización: un usuario `Desactivado` se deniega en el paso 3 de `Autorizar` aunque su sesión en el proveedor todavía exista. ⚠️ Cómo reintentar una llamada fallida al proveedor queda pendiente en [19](19-decisiones-y-supuestos.md) §4.
