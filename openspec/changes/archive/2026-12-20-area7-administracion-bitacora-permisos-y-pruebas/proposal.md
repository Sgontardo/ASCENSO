# Proposal — Bitácora consolidada, permisos dinámicos y pruebas de cierre en Administración

## Why

Según `docs/acuerdos/contratos-interareas-areas6-7.md` (§6, §10.2 y §11 #8/#12), `Ascenso.Administracion` todavía tiene cuatro brechas internas antes de cerrarse: (1) su `UnidadDeTrabajo` guarda la fila de bitácora local pero no publica el mensaje `RegistroDeBitacora` en el outbox hacia `Reporteria` (HU-70/HU-71); (2) `ConflictosDeInteresController` y sus manejadores autorizan por roles fijos (`Coordinador`/`Direccion`) en lugar de permisos dinámicos vía `AutorizacionBehavior` (HU-76/HU-77, impidiendo operar con tipos personalizados `PersonalInterno` o cambios de permiso en caliente); (3) faltan las pruebas propias de concurrencia ante activaciones simultáneas del calendario (HU-78, tarea 6.4) y de enlace de verificación vencido + reenvío en Keycloak (HU-73 FA-3, tarea 6.6); y (4) el comentario XML de `TiposDeUsuario.cs` aún describe la lista D-A7-08 como "propuesta".

### Trazabilidad RF / RNF

- **RF-35 (HU-70, HU-71):** publicación de `RegistroDeBitacora` desde `Ascenso.Administracion` hacia la bitácora consolidada en la misma transacción de cada decisión (RN-03, RD-25).
- **RF-37, RF-39 (HU-76, HU-77, HU-79):** autorización dinámica por permiso (`DeclararConflictoDeInteres` y `GestionarUsuarios`) y 2FA en `ConflictosDeInteresController`, con soporte para tipos personalizados `PersonalInterno`.
- **RF-38 (HU-78):** consistencia bajo concurrencia ante activaciones simultáneas del calendario académico (exactamente un periodo `Actual`).
- **RF-37 (HU-73 FA-3):** verificación de enlace de verificación vencido y reenvío idempotente.
- **RNF:** trazabilidad, consistencia bajo concurrencia y seguridad (RN-12, RD-25).

## What Changes

- En `UnidadDeTrabajo.cs` de `Ascenso.Administracion`: encolar en `Outbox` un mensaje `Tipo = "RegistroDeBitacora"` (forma mínima de contrato §10.1 con `Id = Guid.NewGuid()`, `eventoId = evento.EventoId`, `evento`, `agregado`, `actorId`, `actorRol`, `ocurridoEn`, `datos`) por cada evento de dominio confirmado, sin exponer secretos, códigos OTP ni identificación (RD-25).
- En `ConflictosDeInteresController.cs`, `ComandosDeConflictos.cs` y `ConsultasDeConflictos.cs`: migrar de roles estáticos a `[Authorize(Policy = ClaimsDeAscenso.PoliticaPersonal)]` + `[RequierePermiso(...)]` evaluado por `AutorizacionBehavior` (`DeclararConflictoDeInteres` para declarar/listar propios; `GestionarUsuarios` para listar/asignar reasignaciones), soportando tipos `PersonalInterno` y manteniendo `[AllowAnonymous]` solo en `GET /api/conflictos-de-interes?declaranteId=&postulanteId=` (contrato HU-22 con Evaluación).
- Agregar prueba de concurrencia real en PostgreSQL (Testcontainers) de dos activaciones anticipadas simultáneas del calendario académico (HU-78), asegurando que exactamente una gane y siempre quede un único periodo `Actual` (reforzando serialización si la prueba revela una condición de carrera).
- Agregar prueba propia de integración con Keycloak 26 + Mailpit para enlace de verificación vencido + reenvío de verificación (HU-73 FA-3).
- Actualizar el comentario XML de `Permisos` en `TiposDeUsuario.cs` retirando la mención de "propuesta" sobre D-A7-08 (sin cambiar los 39 permisos ni los 3 pares incompatibles).

## Capabilities

### New Capabilities
- *(Ninguna.)*

### Modified Capabilities
- `bitacora-de-auditoria`: publicación de mensajes `RegistroDeBitacora` en el outbox de `Ascenso.Administracion` en la misma transacción de cada decisión.
- `conflictos-de-interes`: autorización por permisos dinámicos del tipo de usuario vigente y 2FA en la declaración y reasignación de conflictos.

## Impact

- **Microservicio afectado:** exclusivamente `Ascenso.Administracion` (Domain comentario XML, Application, Infrastructure, Api y tests).
- **Sin migraciones de BD ni cambios en otros microservicios.**
