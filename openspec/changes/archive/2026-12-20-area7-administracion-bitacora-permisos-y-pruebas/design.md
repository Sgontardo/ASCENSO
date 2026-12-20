# Design — Bitácora consolidada, permisos dinámicos y pruebas de cierre en Administración

## Context

Archivos de referencia en `src/Administracion`:
- `Ascenso.Administracion.Infrastructure/Persistencia/UnidadDeTrabajo.cs`: ya guarda `RegistroDeBitacora` local y el evento de dominio en `Outbox` dentro de la misma transacción, pero no encola `Tipo = "RegistroDeBitacora"`.
- `Ascenso.Administracion.Api/Controllers/ConflictosDeInteresController.cs`, `Ascenso.Administracion.Application/Conflictos/ComandosDeConflictos.cs` y `ConsultasDeConflictos.cs`: aún validan roles estáticos (`Coordinador`/`Direccion`) en vez de `PoliticaPersonal` + `[RequierePermiso(...)]` vía `AutorizacionBehavior`.
- `Ascenso.Administracion.Application/Comportamientos/AutorizacionBehavior.cs`: aspecto AOP ya funcional para usuarios, tipos de usuario y calendario.
- `Ascenso.Administracion.Domain/Usuarios/TiposDeUsuario.cs`: comentario XML en línea 7 todavía describe los permisos de Áreas 1–5 como "propuesta".
- `tests/Ascenso.Administracion.Integration.Tests/Calendario/CalendarioApiTests.cs` y `tests/Ascenso.Administracion.Integration.Tests/Cuentas/CuentasConKeycloakTests.cs`.
- Contrato canónico: `docs/acuerdos/contratos-interareas-areas6-7.md` (§6, §10.1–10.2 y §11 #8/#12).

## Goals / Non-Goals

**Goals:**
- Publicar `RegistroDeBitacora` en `Outbox` por cada evento de dominio confirmado en `Administracion`.
- Migrar `ConflictosDeInteresController` y sus comandos/consultas a autorización dinámica por permiso (`DeclararConflictoDeInteres` y `GestionarUsuarios`) + 2FA (`PoliticaPersonal`).
- Verificar concurrencia real de dos activaciones simultáneas del calendario en PostgreSQL (Tarea 6.4, HU-78).
- Verificar enlace de verificación vencido + reenvío contra Keycloak 26 + Mailpit (Tarea 6.6, HU-73 FA-3).
- Actualizar el comentario XML de `Permisos` en `TiposDeUsuario.cs` (D-A7-08 definitivo).

**Non-Goals:**
- No quitar `[AllowAnonymous]` de `GET /api/conflictos-de-interes`, `/api/identidad/otp/*` ni `/internos/*`.
- No modificar otros microservicios ni crear migraciones de BD.
- No alterar el catálogo de 39 permisos ni los 3 pares incompatibles.

## Decisions

### 1. Publicación de `RegistroDeBitacora` en `UnidadDeTrabajo.cs`
Dentro del bucle `foreach (var evento in entrada.Entity.EventosPendientes)` de `ConfirmarAsync`, además del mensaje de dominio existente, agregar:

```csharp
_db.Outbox.Add(new MensajeDeOutbox
{
    Id = Guid.NewGuid(),
    Tipo = "RegistroDeBitacora",
    Contenido = JsonSerializer.Serialize(new
    {
        eventoId = evento.EventoId,
        evento = tipo,
        agregado = entrada.Entity.GetType().Name,
        actorId = _usuario.Id.Valor,
        actorRol = _usuario.Rol,
        ocurridoEn = evento.OcurridoEn,
        datos = contenido
    }, SerializadorDeEventos.Opciones),
    OcurridoEn = evento.OcurridoEn,
    Correlacion = _correlacion.Id
});
```

- `Id` del mensaje de outbox es un UUID nuevo (evita colisión con la PK `Id = evento.EventoId` del evento de dominio), mientras `eventoId` dentro de `Contenido` conserva el id de la decisión para idempotencia en `Reporteria`.
- Revisar y actualizar las aserciones de pruebas existentes que asuman `db.Outbox.CountAsync() == eventos.Count` (p. ej., `CalendarioApiTests.cs:90`), validando por separado eventos de dominio y mensajes `RegistroDeBitacora`.

### 2. Autorización dinámica en Conflictos de Interés (HU-76/77/79)
- **`ConflictosDeInteresController.cs`:** reemplazar `[Authorize(Roles = PersonalQueDecide)]` y `[Authorize(Policy = ClaimsDeAscenso.PoliticaDireccion)]` por `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]` en `Declarar`, `Mios`, `Reasignaciones` y `AsignarAlterno`. Mantener `[AllowAnonymous]` en `Consultar`.
- **`ComandosDeConflictos.cs`:**
  - `DeclararConflictoDeInteres`: decorar con `[RequierePermiso(Domain.Usuarios.Permisos.DeclararConflictoDeInteres)]`. En el handler, eliminar el rechazo por `RolDe(_usuario.Rol)` (ya decidió `AutorizacionBehavior`); usar `RolDelPersonal.Direccion` si `_usuario.Rol == nameof(RolDelPersonal.Direccion)` y `RolDelPersonal.Coordinador` para `Coordinador` u otros tipos personalizados (`PersonalInterno`) autorizados.
  - `AsignarResponsableAlterno`: decorar con `[RequierePermiso(Domain.Usuarios.Permisos.GestionarUsuarios)]` y eliminar el `if (_usuario.Rol != nameof(RolDelPersonal.Direccion))`.
- **`ConsultasDeConflictos.cs`:**
  - `ListarMisConflictos`: decorar con `[RequierePermiso(Domain.Usuarios.Permisos.DeclararConflictoDeInteres)]`.
  - `ListarReasignaciones`: decorar con `[RequierePermiso(Domain.Usuarios.Permisos.GestionarUsuarios)]` y eliminar el check hardcodeado de rol.
- **Pruebas unitarias:** en `ManejadoresDeConflictosTests.cs`, si algún test invocaba el handler directo esperando rechazo por rol, mover/ajustar esa expectativa hacia `AutorizacionBehaviorTests.cs` y `ConflictosApiTests.cs`.

### 3. Concurrencia de activaciones simultáneas del calendario (Tarea 6.4 / HU-78)
- Crear `src/Administracion/tests/Ascenso.Administracion.Integration.Tests/Calendario/CalendarioConcurrenciaTests.cs` contra PostgreSQL real (Testcontainers).
- Lanzar dos solicitudes simultáneas `POST api/calendario/periodos/{codigo}/activacion-anticipada` con `Task.WhenAll` y barrera de sincronización (`TaskCompletionSource`).
- Verificar que exactamente una responde `200 OK`, la otra `409 Conflict` o `422 UnprocessableEntity`, queda exactamente un periodo `Actual` y no se duplica `PeriodoActualCambiado`.
- Si la prueba detecta una condición de carrera en `CalendarioAcademico`/repositorio, serializar el cambio dentro de la transacción (p. ej. `pg_advisory_xact_lock`, patrón ya usado en `AccesosDenegadosRepository`).

### 4. Enlace de verificación vencido + reenvío (Tarea 6.6 / HU-73 FA-3)
- Agregar prueba en `CuentasConKeycloakTests.cs` (Keycloak 26 + Mailpit):
  1. Guardar el valor actual de `actionTokenGeneratedByAdminLifespan` del realm de prueba vía Admin API, fijarlo temporalmente a `1` segundo, crear cuenta nueva, esperar a que venza el enlace, abrir el enlace vencido y comprobar que Keycloak lo rechaza y la cuenta sigue sin poder iniciar sesión.
  2. En `finally`, restaurar siempre el valor original (`86400`) para no afectar el resto de `ColeccionKeycloak`.
  3. Invocar `POST api/identidad/cuentas/verificacion/reenvio` → `202 Accepted`, leer el nuevo enlace en Mailpit, completarlo y verificar que la cuenta queda `Activa` con `CorreoVerificado` en bitácora y puede iniciar sesión.

### 5. Comentario XML en `TiposDeUsuario.cs`
Actualizar el comentario XML de `Permisos` (línea 7) indicando que el catálogo es la lista definitiva congelada por D-A7-08 (`docs/acuerdos/contratos-interareas-areas6-7.md` §6), sin modificar constantes ni incompatibilidades.

## Authorization Matrix

| Endpoint | Política | Permiso dinámico |
|---|---|---|
| `GET /api/conflictos-de-interes` | `[AllowAnonymous]` | N/A (contrato HU-22 con Evaluación) |
| `POST /api/conflictos-de-interes` | `PoliticaPersonal` (2FA) | `DeclararConflictoDeInteres` |
| `GET /api/conflictos-de-interes/mios` | `PoliticaPersonal` (2FA) | `DeclararConflictoDeInteres` |
| `GET /api/conflictos-de-interes/reasignaciones` | `PoliticaPersonal` (2FA) | `GestionarUsuarios` |
| `PUT /api/conflictos-de-interes/reasignaciones/{id}/alterno` | `PoliticaPersonal` (2FA) | `GestionarUsuarios` |

## Risks / Trade-offs

- [Aserciones existentes de `Outbox.CountAsync()`] → Actualizarlas para verificar explícitamente eventos de dominio y `RegistroDeBitacora`.
- [Cambio temporal de `actionTokenGeneratedByAdminLifespan` en Keycloak] → Restaurar en `finally` para mantener aislamiento entre tests de `ColeccionKeycloak`.
