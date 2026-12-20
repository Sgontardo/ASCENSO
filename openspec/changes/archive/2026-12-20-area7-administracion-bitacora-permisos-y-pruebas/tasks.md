# Tasks — Bitácora consolidada, permisos dinámicos y pruebas de cierre en Administración

Aplicar con TDD (rojo → verde → refactor) usando `xUnit + NSubstitute + FluentAssertions` (no introducir `Moq`).

## 1. Pruebas TDD (rojo primero)

- [x] 1.1 Agregar prueba de integración verificando que `UnidadDeTrabajo` de `Administracion` encola en `outbox` un mensaje `Tipo = "RegistroDeBitacora"` (formato contrato §10.1 con `eventoId` de origen) por cada evento de dominio confirmado, y que los eventos de OTP no exponen el código en claro.
- [x] 1.2 Agregar pruebas de integración en `ConflictosApiTests.cs` (y unitarias en `AutorizacionBehaviorTests.cs`) verificando: (a) tipo personalizado `PersonalInterno` con permiso `DeclararConflictoDeInteres` + 2FA puede declarar y consultar sus conflictos; (b) Coordinador al que se le retira `DeclararConflictoDeInteres` recibe `403` + `AccesoDenegado` desde la siguiente operación; (c) usuario sin `GestionarUsuarios` recibe `403` + `AccesoDenegado` en reasignaciones, mientras tipo personalizado con `GestionarUsuarios` + 2FA puede acceder.
- [x] 1.3 Crear `src/Administracion/tests/Ascenso.Administracion.Integration.Tests/Calendario/CalendarioConcurrenciaTests.cs` (Tarea 6.4): dos activaciones anticipadas simultáneas sobre el calendario contra PostgreSQL real garantizan exactamente un `200 OK`, un único periodo `Actual` y ningún `PeriodoActualCambiado` duplicado.
- [x] 1.4 Agregar prueba propia en `src/Administracion/tests/Ascenso.Administracion.Integration.Tests/Cuentas/CuentasConKeycloakTests.cs` para HU-73 FA-3 (Tarea 6.6): enlace de verificación vencido rechazado por Keycloak (cuenta sigue sin poder entrar) + reenvío `POST api/identidad/cuentas/verificacion/reenvio` (`202`) + verificación exitosa con el segundo enlace (restaurando `actionTokenGeneratedByAdminLifespan` en `finally`).
- [x] 1.5 Confirmar que las nuevas pruebas fallan antes de implementar (fase roja TDD).

## 2. Implementación en `Ascenso.Administracion`

- [x] 2.1 Actualizar `src/Administracion/Ascenso.Administracion.Infrastructure/Persistencia/UnidadDeTrabajo.cs` para encolar en `Outbox` el mensaje `Tipo = "RegistroDeBitacora"` (`Id = Guid.NewGuid()`, `eventoId = evento.EventoId`, formato contrato §10.1) por cada evento de dominio confirmado, y actualizar aserciones de conteo de `Outbox` en pruebas existentes (como `CalendarioApiTests.cs`) para validar tanto eventos de dominio como `RegistroDeBitacora`.
- [x] 2.2 Migrar `ConflictosDeInteresController.cs`, `ComandosDeConflictos.cs` y `ConsultasDeConflictos.cs` a `PoliticaPersonal` + `[RequierePermiso(...)]` (`DeclararConflictoDeInteres` y `GestionarUsuarios`), eliminando checks hardcodeados de rol y soportando tipos personalizados `PersonalInterno` (manteniendo `[AllowAnonymous]` en `GET /api/conflictos-de-interes`).
- [x] 2.3 Si la prueba 1.3 detecta una condición de carrera en activaciones simultáneas del calendario, reforzar la serialización/concurrencia dentro de la transacción (sin romper invariantes).
- [x] 2.4 Actualizar el comentario XML de `Permisos` en `src/Administracion/Ascenso.Administracion.Domain/Usuarios/TiposDeUsuario.cs` retirando la mención de "propuesta" de D-A7-08 (sin cambiar permisos ni incompatibilidades).

## 3. Verificación y archivo del change

- [x] 3.1 Ejecutar `dotnet test src/Administracion/Ascenso.Administracion.sln` (todas las suites en verde, incluyendo Testcontainers y Keycloak 26).
- [x] 3.2 Confirmar que no existen secretos, que no se agregó `Moq` ni migraciones de BD, y que no se modificaron otros microservicios.
- [x] 3.3 Marcar todos los checkboxes completados en `tasks.md` y ejecutar `openspec validate area7-administracion-bitacora-permisos-y-pruebas --strict`.
- [x] 3.4 Archivar `area7-administracion-bitacora-permisos-y-pruebas` en `openspec/changes/archive/2026-12-20-area7-administracion-bitacora-permisos-y-pruebas`, sincronizar los 2 delta specs hacia `openspec/specs/bitacora-de-auditoria/spec.md` y `openspec/specs/conflictos-de-interes/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), y ejecutar `openspec validate --specs`.
