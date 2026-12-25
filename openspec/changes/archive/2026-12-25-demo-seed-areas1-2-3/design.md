## Context

La herramienta existente `deploy/demo/herramientas/Ascenso.Demo.Areas45/` estableció el estándar del proyecto para semillas de demostración: consola `.NET 8` independiente (fuera de `src/*/*.sln`), `Testcontainers.PostgreSql 3.10.0`, manifiesto JSON en `deploy/demo/datos/` y lanzadores PowerShell con modos `-Aislado`, `-DemoLocal` (`-WhatIf`) y `-Verificar`. Este cambio replica exactamente ese patrón para las Áreas 3, 1 y 2.

## Goals / Non-Goals

**Goals:**
- Proveer datos coherentes e idempotentes entre Área 3 (`ascenso_programas`), Área 1 (`ascenso_postulacion`) y Área 2 (`ascenso_evaluacion`), alineados con `KEYCLOAK_DEMO_PROGRAMAS` y los usuarios reales sembrados por Área 7.
- Garantizar que los datos socioeconómicos de Área 1 se cifran con `CifradorAesGcm` real (compatibles con `Ascenso.Postulaciones.Api`).
- Validar idempotencia mediante doble ejecución y comprobaciones automatizadas en `-Aislado`.

**Non-Goals:**
- No modificar código de producción (`src/`), migraciones EF Core ni soluciones `.sln`.
- No escribir en `ascenso_identidad`, `ascenso_desembolsos` ni `ascenso_seguimiento`.
- No implementar todavía el orquestador maestro ni el seed de Área 6 (corresponden al Change 3) ni el Excel maestro de 80 HU (paso 4).

## Decisions

### 1. Identificadores deterministas y continuidad entre áreas

- **Programa principal:** primer UUID de `KEYCLOAK_DEMO_PROGRAMAS` (en `-Aislado`: `8a2c5d10-3b4e-4f61-8c70-00000000c0a1`), idéntico al que usan `sembrar-area7-demo.ps1`, `sembrar-areas4-5-demo.ps1` y `usuariosDePrueba.ts`.
- **UUIDs reservados sin colisión:** `123d0000-0000-4000-8000-{n:D12}` (separado del prefijo `45de0000-...` de Áreas 4 y 5).

### 2. Configuración exacta de los 3 `DbContext` (verificada en código real)

- **Área 3 (`BecasDbContext`, BD `ascenso_programas`, esquema `programas`):** usar `BecasDbContext.Opciones(opts, cadena)` (`MigrationsHistoryTable("__ef_migrations_history", "programas")` + `.UseSnakeCaseNamingConvention()`).
- **Área 1 (`PostulacionesDbContext`, BD `ascenso_postulacion`, esquema `postulaciones`):** `UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema)).UseSnakeCaseNamingConvention()`. Cifrar `IngresoFamiliarCifrado` e `IntegrantesCifrado` con `CifradorAesGcm.DesdeConfiguracion(cfg, permitirClaveDeCifradoEfimera: aislado)`. En `-DemoLocal` exigir la clave real de `.env` para que la API pueda descifrar.
- **Área 2 (`EvaluacionDbContext`, BD `ascenso_evaluacion`, esquema `evaluacion`):** `UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", EvaluacionDbContext.Esquema)).UseSnakeCaseNamingConvention()` (**crítico:** Evaluación usa `__historial_migraciones`, no `__ef_migrations_history`).

### 3. Resolución de identidades en `-DemoLocal` (solo lectura de `ascenso_identidad`)

- Desde `administracion.usuario`: `direccion.demo@ascenso.test`, `coordinador.demo@ascenso.test` (validando que `programa` esté en `programas`), `finanzas.demo@ascenso.test`, `evaluador1.demo@ascenso.test` y `evaluador2.demo@ascenso.test`.
- Desde `administracion.cuenta`: `postulante.demo@ascenso.test` y `becario.demo@ascenso.test`.
- Desde `administracion.periodo_academico`: periodo único con `lower(estado) = 'actual'` (`id`, `codigo`).
- En `-Aislado` se usan UUIDs sintéticos deterministas.
- Parser de `.env`: tolera claves duplicadas (última gana, sin lanzar excepción), comentarios `#`, comillas simples/dobles y espacios.

### 4. Idempotencia, transacciones y seguridad

- Orden estricto de siembra: **Área 3 → Área 1 → Área 2**, con una transacción por base de datos.
- Verifica existencia por ID reservado (o clave única natural) antes de insertar; nunca borra ni sobrescribe registros modificados durante la demostración.
- En `-Aislado`: crea las 3 bases en PostgreSQL 16 desechable, aplica `MigrateAsync()`, ejecuta `Sembrar` **dos veces consecutivas** y ejecuta `Verificar` comprobando conteos, estados oficiales, suma de pesos de rúbrica (`100`) y descifrado AES-GCM de datos socioeconómicos.
- Nunca imprime contraseñas, claves de cifrado ni cadenas de conexión con credenciales.

### 5. Pruebas automatizadas

- Proyecto independiente `deploy/demo/herramientas/Ascenso.Demo.Areas123.Tests` (xUnit + FluentAssertions, patrón AAA y nombres de 3 segmentos `Unidad_Escenario_ResultadoEsperado`).

## Risks / Trade-offs

- **Desajuste de tabla de migraciones en Evaluación:** usar `__ef_migrations_history` en lugar de `__historial_migraciones` causaría error al migrar o consultar. Mitigación: replicar exactamente la configuración de `DependencyInjection.cs` de Evaluación.
- **Claves de cifrado en `-DemoLocal`:** si la clave de cifrado difiere de la usada por `Ascenso.Postulaciones.Api`, el perfil no podrá descifrarse. Mitigación: exigir `POSTULACIONES_CLAVE_CIFRADO` (o la variable exacta que lea `CifradorAesGcm.DesdeConfiguracion`) en `-DemoLocal` y validar descifrado en `-Verificar`.
- **Contaminación de soluciones de producción:** mantener `Ascenso.Demo.Areas123` y sus tests fuera de `src/*/*.sln`.
