## Why

Con las semillas de Áreas 1–3 (`Ascenso.Demo.Areas123`), Áreas 4–5 (`Ascenso.Demo.Areas45`) y usuarios de Área 7 (`sembrar-area7-demo.ps1`) ya disponibles, faltan tres piezas para dejar el entorno de demostración listo de un solo comando: el seed de **calendario académico del Área 7** (prerrequisito de periodo `Actual` exigido por Áreas 1–5), el seed de negocio del **Área 6** (`Comunicaciones` y `Reporteria` con cadena de bitácora íntegra) y el **orquestador maestro** `deploy/demo/preparar-entorno-demo.ps1`.

**Trazabilidad:**
- **Punto crítico #3 de la auditoría integral:** cierre completo del seed de negocio de las 7 áreas y orquestación única del entorno demo, cubriendo escenarios base de `RF-29..RF-40` (`HU-62..HU-80`).
- **Microservicio(s) afectado(s):** Ningún microservicio de producción es modificado. Se añade la herramienta independiente `deploy/demo/herramientas/Ascenso.Demo.Areas67/` (+ pruebas `Ascenso.Demo.Areas67.Tests`), manifiesto JSON, lanzadores PowerShell y el orquestador maestro bajo `deploy/demo/`.

## What Changes

- Consola `.NET 8` independiente `deploy/demo/herramientas/Ascenso.Demo.Areas67` (fuera de `src/*/*.sln`) que siembra y verifica idempotente:
  1. **Área 7 — Calendario académico (`ascenso_identidad`, `AdministracionDbContext`):** garantiza un único periodo `Actual` (respetando uno preexistente) y un periodo `Futuro` en `CalendarioAcademico` para HU-78 y como prerrequisito obligatorio de Áreas 1–5, sin tocar usuarios/cuentas de `sembrar-area7-demo.ps1`.
  2. **Área 6 — Comunicaciones (`ascenso_comunicaciones`, `ComunicacionesDbContext`):** notificaciones de muestra (con al menos una no leída para la campana de HU-62), política de comunicación del programa principal (HU-63/64/66) y una consulta `Abierta` de `postulante.demo` (HU-65/66).
  3. **Área 6 — Reportería (`ascenso_reporteria`, `ReporteriaDbContext`):** proyecciones del programa y periodo actual (`DonanteProyectado`, `AporteProyectado`, `PresupuestoProyectado`, `BecarioProyectado`, `BecaProyectada`, `DesembolsoProyectado`, `PostulacionProyectada`, `RiesgoDeBecaProyectado`), `ConsentimientoDePresentacion` de muestra para `becario.demo` (HU-67) y registros iniciales en `RegistroDeBitacora` con cadena de hash/sello íntegra (`CA-70.5`, HU-70/71).
- Modos `-Aislado`, `-DemoLocal` (con `-SoloCalendario` y `-WhatIf`) y `-Verificar` mediante `deploy/demo/sembrar-areas6-7-demo.ps1` y `deploy/demo/verificaciones/verificar-areas6-7-demo.ps1`.
- Orquestador maestro `deploy/demo/preparar-entorno-demo.ps1` que ejecuta en orden estricto de dependencias: Keycloak → Área 7 usuarios → Área 7 calendario (`-SoloCalendario`) → Áreas 1–3 → Áreas 4–5 → Área 6 → verificadores globales, con soporte para `-WhatIf`, `-OmitirKeycloak`, `-OmitirAreas45` y `-SoloVerificar`.
- Proyecto de pruebas independiente `deploy/demo/herramientas/Ascenso.Demo.Areas67.Tests` (xUnit + FluentAssertions + Testcontainers PostgreSQL 16).

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `demo-seed-negocio`: Amplía el sembrado idempotente al calendario académico del Área 7 y a Comunicaciones/Reportería del Área 6, e incorpora el orquestador maestro de entorno demo.

## Impact

- Nuevos archivos únicamente bajo `deploy/demo/` y `openspec/`.
- Cero modificaciones en `src/`, migraciones EF Core, `docker-compose.yml`, `.env.example` ni `deploy/keycloak/realm-ascenso.json`.
- Sin secretos ni credenciales reales en el repositorio.
