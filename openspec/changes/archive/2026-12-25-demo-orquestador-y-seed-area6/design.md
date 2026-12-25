## Context

Este cambio cierra la capa de semillas de demostración del proyecto replicando el estándar de `Ascenso.Demo.Areas45` y `Ascenso.Demo.Areas123`: consola `.NET 8` independiente (fuera de `src/*/*.sln`), `Testcontainers.PostgreSql 3.10.0`, manifiesto JSON en `deploy/demo/datos/` y lanzadores PowerShell con modos `-Aislado`, `-DemoLocal` (`-WhatIf`) y `-Verificar`.

## Goals / Non-Goals

**Goals:**
- Garantizar la existencia de un único periodo `Actual` (sin duplicar si ya existe) y un periodo `Futuro` en `ascenso_identidad`.
- Sembrar datos consistentes e idempotentes en `ascenso_comunicaciones` y `ascenso_reporteria` (incluyendo cadena de sellos de bitácora válida según `CA-70.5`).
- Orquestar toda la preparación y verificación demo en un único script fail-fast (`deploy/demo/preparar-entorno-demo.ps1`).

**Non-Goals:**
- No modificar código de producción (`src/`), migraciones EF Core ni soluciones `.sln`.
- No modificar `sembrar-area7-demo.ps1`, `sembrar-areas1-2-3-demo.ps1` ni `sembrar-areas4-5-demo.ps1`.
- No generar todavía el Excel maestro de 80 HU (paso 4 directo).

## Decisions

### 1. Identificadores deterministas y continuidad entre áreas

- **Programa principal:** primer UUID de `KEYCLOAK_DEMO_PROGRAMAS` (`8a2c5d10-3b4e-4f61-8c70-00000000c0a1` en `-Aislado`).
- **UUIDs reservados sin colisión:** `67de0000-0000-4000-8000-{n:D12}` (separado de `123d0000-...` de Áreas 1–3 y `45de0000-...` de Áreas 4–5).
- Referenciar los UUIDs de programa y entidades de Áreas 1–5 cuando corresponda para que las proyecciones de Reportería y consultas de Comunicaciones sean coherentes al navegar el portal.

### 2. Configuración exacta de los 3 `DbContext` (verificada en `DependencyInjection.cs`)

- **Administración (`AdministracionDbContext`, BD `ascenso_identidad`, esquema `administracion`):** `UseNpgsql(cs, o => o.MigrationsHistoryTable("__historial_migraciones", AdministracionDbContext.Esquema)).UseSnakeCaseNamingConvention()`.
- **Comunicaciones (`ComunicacionesDbContext`, BD `ascenso_comunicaciones`, esquema `comunicaciones`):** `UseNpgsql(cs, o => o.MigrationsHistoryTable("__historial_migraciones", ComunicacionesDbContext.Esquema)).UseSnakeCaseNamingConvention()`.
- **Reportería (`ReporteriaDbContext`, BD `ascenso_reporteria`, esquema `reporteria`):** `UseNpgsql(cs, o => o.MigrationsHistoryTable("__historial_migraciones", ReporteriaDbContext.Esquema)).UseSnakeCaseNamingConvention()`.

### 3. Reglas clave de idempotencia e integridad

- **Periodo `Actual` único (Área 7):** si `administracion.periodo_academico` ya contiene un periodo con estado `Actual`, reutilizarlo sin insertar otro; si no existe, crear el periodo `Actual` del manifiesto y un periodo `Futuro` adicional para HU-78. Nunca modificar ni borrar usuarios ni cuentas creados por `sembrar-area7-demo.ps1`.
- **Cadena de sellos de bitácora (`CA-70.5`, Reportería):** construir cada `RegistroDeBitacora` usando el mecanismo oficial del dominio para encadenar los hashes/sellos; verificar explícitamente la integridad completa de la cadena tanto en `-Verificar` como en las pruebas automatizadas.
- **Parser de `.env`:** tolerar claves duplicadas (última gana), comentarios `#` y comillas simples/dobles, sin imprimir secretos ni cadenas de conexión.

### 4. Orquestador maestro (`deploy/demo/preparar-entorno-demo.ps1`)

- Parámetros: `-RutaDelEnv` (default `../../.env`), `-RutaClaves`, `-OmitirKeycloak`, `-OmitirAreas45`, `-SoloVerificar` y `SupportsShouldProcess` (`-WhatIf`).
- Orden estricto (fail-fast ante cualquier exit code `!= 0`):
  1. `deploy/keycloak/aprovisionar-demo.ps1` *(si no `-OmitirKeycloak`)*
  2. `deploy/keycloak/sembrar-area7-demo.ps1`
  3. `deploy/demo/sembrar-areas6-7-demo.ps1 -DemoLocal -SoloCalendario`
  4. `deploy/demo/sembrar-areas1-2-3-demo.ps1 -DemoLocal`
  5. `deploy/demo/sembrar-areas4-5-demo.ps1 -DemoLocal` *(si no `-OmitirAreas45`; pasa `-RutaClaves` si se indica)*
  6. `deploy/demo/sembrar-areas6-7-demo.ps1 -DemoLocal`
  7. Verificadores: `verificar-areas1-2-3-demo.ps1`, `verificar-areas4-5-demo.ps1` *(si no `-OmitirAreas45`)* y `verificar-areas6-7-demo.ps1`.

### 5. Pruebas automatizadas

- `deploy/demo/herramientas/Ascenso.Demo.Areas67.Tests` (xUnit + FluentAssertions + Testcontainers PostgreSQL 16, patrón AAA y nombres de 3 segmentos `Unidad_Escenario_ResultadoEsperado`).

## Risks / Trade-offs

- **Duplicación de periodo `Actual`:** si la semilla creara un segundo periodo `Actual`, rompería las semillas de Áreas 1–3 y 4–5. Mitigación: consultar primero `administracion.periodo_academico` por estado `Actual` y reutilizarlo si existe (cubierto por prueba específica).
- **Cadena de bitácora inválida:** insertar filas con hashes fijos falsos haría fallar la verificación de integridad `CA-70.5`. Mitigación: usar el cálculo de sello real del dominio de Reportería y verificar la cadena completa en `-Verificar` y tests.
