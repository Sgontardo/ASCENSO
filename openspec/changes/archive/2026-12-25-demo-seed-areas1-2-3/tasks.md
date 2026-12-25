## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Crear `deploy/demo/herramientas/Ascenso.Demo.Areas123.Tests/Ascenso.Demo.Areas123.Tests.csproj` y pruebas xUnit + FluentAssertions siguiendo patrón AAA y nombres de 3 segmentos (`Unidad_Escenario_ResultadoEsperado`), cubriendo: parser de `.env` con claves duplicadas, generación determinista de UUIDs reservados `123d0000-...`, doble siembra idempotente en PostgreSQL 16 desechable (Testcontainers) y verificaciones de Áreas 3, 1 (descifrado AES-GCM) y 2 (suma de pesos de rúbrica = 100 %).
- [x] 1.2 Ejecutar `dotnet test deploy/demo/herramientas/Ascenso.Demo.Areas123.Tests` y confirmar la fase roja esperada antes de implementar `Ascenso.Demo.Areas123`.

## 2. Herramienta .NET de siembra y verificación (Áreas 3, 1 y 2)

- [x] 2.1 Crear `deploy/demo/datos/areas1-2-3-demo.json` y `deploy/demo/herramientas/Ascenso.Demo.Areas123/Ascenso.Demo.Areas123.csproj` referenciando `Ascenso.Programas.Infrastructure`, `Ascenso.Postulaciones.Infrastructure`, `Ascenso.Evaluacion.Infrastructure` y `Testcontainers.PostgreSql 3.10.0`.
- [x] 2.2 Implementar los módulos de lectura segura de `.env`, resolución de identidades desde `ascenso_identidad` en modo `-DemoLocal` y siembra/verificación idempotente por transacción para Área 3 (`BecasDbContext`), Área 1 (`PostulacionesDbContext` + `CifradorAesGcm`) y Área 2 (`EvaluacionDbContext` con tabla `__historial_migraciones`).

## 3. Scripts PowerShell

- [x] 3.1 Crear `deploy/demo/sembrar-areas1-2-3-demo.ps1` (`-Aislado`, `-DemoLocal`, `-Verificar`, `SupportsShouldProcess` / `-WhatIf`) y `deploy/demo/verificaciones/verificar-areas1-2-3-demo.ps1`, validando sintaxis con `[System.Management.Automation.Language.Parser]::ParseFile`.

## 4. Verificación end-to-end y cierre OpenSpec

- [x] 4.1 Ejecutar `dotnet test deploy/demo/herramientas/Ascenso.Demo.Areas123.Tests` (0 fallos) y `./deploy/demo/sembrar-areas1-2-3-demo.ps1 -Aislado` (exit 0), confirmando cero secretos impresos y cero modificaciones en `src/`.
- [x] 4.2 Validar `openspec validate demo-seed-areas1-2-3 --strict`, crear `openspec/specs/demo-seed-negocio/spec.md` (con `# demo-seed-negocio Specification`, `## Purpose` y `## Requirements`, sin `## ADDED Requirements`), marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-25-demo-seed-areas1-2-3/` y ejecutar `openspec validate --specs` (0 failed).
