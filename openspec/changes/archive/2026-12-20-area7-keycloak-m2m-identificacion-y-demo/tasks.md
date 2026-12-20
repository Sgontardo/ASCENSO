# Tasks — Clientes M2M en Keycloak, propagación de `identificacion` y cuentas demo

Aplicar con TDD (rojo → verde → refactor) usando `xUnit + NSubstitute + FluentAssertions` (no introducir `Moq`).

## 1. Pruebas TDD (rojo primero)

- [x] 1.1 Agregar pruebas unitarias en `src/Administracion/tests/Ascenso.Administracion.Application.Tests/Cuentas/CasosDeCuentasTests.cs` (usando `NSubstitute`) para `PropagarIdentificacionDeCuenta`: propaga atributo `"identificacion"`, normaliza espacios, propaga error de Keycloak y no llama al proveedor con datos vacíos.
- [x] 1.2 Crear `src/Administracion/tests/Ascenso.Administracion.Integration.Tests/Cuentas/IdentificacionEnKeycloakTests.cs` cubriendo `PerfilDePostulanteActualizado` (sobre común) y `PerfilDePostulanteRegistrado` (sobre legado `nombre`/`datos` en PascalCase), preservación de `becarioId`, idempotencia por `eventoId`, evento histórico sin `identificacion` y error de Keycloak para reintento.
- [x] 1.3 Agregar prueba de integración en `src/Administracion/tests/Ascenso.Administracion.Integration.Tests/Autorizacion/` verificando que `GET /internos/autorizacion/contexto/{usuarioId}` devuelve `"alcance": "Todos"` para usuario interno con `TipoDeAlcance.Todos` y para personal base sin alta con `Autorizacion:PermitirPersonalSinAlta=true`.
- [x] 1.4 Crear `src/Administracion/tests/Ascenso.Administracion.Integration.Tests/Seguridad/RealmKeycloakTests.cs` validando `deploy/keycloak/realm-ascenso.json`: `gestion-becas-desembolsos` corregido, los 14 clientes M2M con scopes/audiencias/service accounts/roles exactos, los 4 mappers en `ascenso-web` y ausencia total de la propiedad `secret`.
- [x] 1.5 Ejecutar las nuevas pruebas y confirmar que fallan antes de implementar (fase roja TDD).

## 2. Implementación en `Ascenso.Administracion`

- [x] 2.1 Actualizar `src/Administracion/Ascenso.Administracion.Api/Controllers/EventosInternosController.cs` para aceptar tanto el sobre común (`tipo`/`contenido`) como el sobre legado de Postulaciones (`nombre`/`datos`, `actor`, `personaId`, `programaId`).
- [x] 2.2 Implementar `PropagarIdentificacionDeCuenta` y su handler en `src/Administracion/Ascenso.Administracion.Application/Cuentas/CasosDeCuentas.cs` (sin registrar `identificacion` en eventos ni bitácora, RD-25).
- [x] 2.3 Implementar `ManejadorDeIdentificacionDeCuenta` en `src/Administracion/Ascenso.Administracion.Infrastructure/Cuentas/AdaptadoresDeCuentas.cs` y registrarlo en `DependencyInjection.cs` para `PerfilDePostulanteActualizado` y `PerfilDePostulanteRegistrado` (lectura case-insensitive y soporte de `tipoIdentificacion`/`numeroIdentificacion`).

## 3. Keycloak realm, aprovisionamiento demo y `.env.example`

- [x] 3.1 Actualizar `deploy/keycloak/realm-ascenso.json`: corregir `gestion-becas-desembolsos` y agregar los 14 clientes M2M y sus `service-account-*` con los roles y audiencias exactos de `design.md`, sin secretos.
- [x] 3.2 Actualizar `deploy/keycloak/aprovisionar-demo.ps1`: asegurar los 4 mappers en `ascenso-web` (`programas`, `es_jefatura_del_comite`, `becarioId`, `identificacion`), aprovisionar todos los clientes M2M y sus variables de secreto en `.env`, y crear de forma idempotente `finanzas.demo@ascenso.test`, `direccion.demo@ascenso.test` y `becario.demo@ascenso.test` (con `becarioId` e `identificacion`).
- [x] 3.3 Agregar en `.env.example` las variables vacías del catálogo §5.2 (`COMUNICACIONES_*`, `REPORTERIA_*`, `DESEMBOLSOS_IDENTIDAD_*`, `GESTION_BECAS_IDENTIDAD_*`, `ADMINISTRACION_CALENDARIO_*` y las URLs base faltantes), sin duplicar variables existentes ni escribir secretos.

## 4. Verificación y archivo del change

- [x] 4.1 Ejecutar `dotnet test src/Administracion/Ascenso.Administracion.sln` y verificar la sintaxis PowerShell de `deploy/keycloak/aprovisionar-demo.ps1` (por ejemplo con `[System.Management.Automation.Language.Parser]::ParseFile`).
- [x] 4.2 Verificar que no existan secretos en el diff, que `/api/identidad/otp/*` sigue compatible (`[AllowAnonymous]` hasta Change `15`), y que no se agregó `Moq`.
- [x] 4.3 Marcar todos los checkboxes completados en `tasks.md` y ejecutar `openspec validate area7-keycloak-m2m-identificacion-y-demo --strict`.
- [x] 4.4 Archivar `area7-keycloak-m2m-identificacion-y-demo` en `openspec/changes/archive/2026-12-20-area7-keycloak-m2m-identificacion-y-demo`, sincronizar los 2 delta specs hacia `openspec/specs/cuentas-y-autenticacion/spec.md` y `openspec/specs/identidad-y-acceso/spec.md` (sin encabezados `## ADDED Requirements`), y ejecutar `openspec validate --specs`.
