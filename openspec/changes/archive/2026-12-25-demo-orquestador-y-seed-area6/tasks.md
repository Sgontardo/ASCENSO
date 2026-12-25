## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Crear `deploy/demo/herramientas/Ascenso.Demo.Areas67.Tests/Ascenso.Demo.Areas67.Tests.csproj` y pruebas xUnit + FluentAssertions (patrón AAA y nombres de 3 segmentos `Unidad_Escenario_ResultadoEsperado`) cubriendo parser de `.env` con claves duplicadas, UUIDs reservados `67de0000-...`, modo `calendario` (creación y respeto de periodo `Actual` preexistente), doble siembra idempotente en PostgreSQL 16 desechable, integridad de cadena de bitácora (`CA-70.5`) y verificación de tablas `__historial_migraciones`.
- [x] 1.2 Ejecutar `dotnet test deploy/demo/herramientas/Ascenso.Demo.Areas67.Tests` y confirmar la fase roja esperada antes de implementar `Ascenso.Demo.Areas67`.

## 2. Herramienta .NET de siembra y verificación (Áreas 6 y 7)

- [x] 2.1 Crear `deploy/demo/datos/areas6-7-demo.json` y `deploy/demo/herramientas/Ascenso.Demo.Areas67/Ascenso.Demo.Areas67.csproj` referenciando `Ascenso.Administracion.Infrastructure`, `Ascenso.Comunicaciones.Infrastructure`, `Ascenso.Reporteria.Infrastructure` y `Testcontainers.PostgreSql 3.10.0`.
- [x] 2.2 Implementar los sembradores y verificadores idempotentes para calendario del Área 7 (`AdministracionDbContext`), Comunicaciones (`ComunicacionesDbContext`) y Reportería (`ReporteriaDbContext`, con sellos encadenados válidos de `RegistroDeBitacora`), soportando modos `aislado`, `calendario`, `sembrar` y `verificar`.

## 3. Scripts PowerShell y orquestador maestro

- [x] 3.1 Crear `deploy/demo/sembrar-areas6-7-demo.ps1` (`-Aislado`, `-DemoLocal`, `-SoloCalendario`, `-Verificar`, `-WhatIf`), `deploy/demo/verificaciones/verificar-areas6-7-demo.ps1` y `deploy/demo/preparar-entorno-demo.ps1` (`-RutaDelEnv`, `-RutaClaves`, `-OmitirKeycloak`, `-OmitirAreas45`, `-SoloVerificar`, `-WhatIf`), validando sintaxis de los tres con `[System.Management.Automation.Language.Parser]::ParseFile`.

## 4. Verificación end-to-end y cierre OpenSpec

- [x] 4.1 Ejecutar `dotnet test deploy/demo/herramientas/Ascenso.Demo.Areas67.Tests` (0 fallos), `./deploy/demo/sembrar-areas6-7-demo.ps1 -Aislado` (exit 0) y `./deploy/demo/preparar-entorno-demo.ps1 -WhatIf` (exit 0), confirmando cero secretos impresos y cero cambios en `src/`.
- [x] 4.2 Validar `openspec validate demo-orquestador-y-seed-area6 --strict`, sincronizar sus deltas en `openspec/specs/demo-seed-negocio/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`), marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-25-demo-orquestador-y-seed-area6/` y ejecutar `openspec validate --specs` (0 failed).
