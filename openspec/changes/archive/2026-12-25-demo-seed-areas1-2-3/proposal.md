## Why

Ya existen las semillas de demostración para el Área 7 (`deploy/keycloak/sembrar-area7-demo.ps1`) y las Áreas 4 y 5 (`deploy/demo/sembrar-areas4-5-demo.ps1`), pero faltan los datos semilla de negocio para las **Áreas 1, 2 y 3**, imprescindibles para la certificación en vivo y el ensayo end-to-end de la defensa.

**Trazabilidad:**
- **Punto crítico #3 de la auditoría integral:** Seed data de negocio completo e idempotente para las Áreas 1, 2 y 3, cubriendo escenarios base de `RF-01..RF-18` (`HU-01..HU-39`).
- **Microservicio(s) afectado(s):** Ningún microservicio de producción es modificado. Se añade la herramienta independiente `deploy/demo/herramientas/Ascenso.Demo.Areas123/` (siguiendo el mismo patrón de `Ascenso.Demo.Areas45`), su manifiesto JSON, pruebas automatizadas y lanzadores PowerShell.

## What Changes

- Creación de la consola `.NET 8` independiente `deploy/demo/herramientas/Ascenso.Demo.Areas123` (fuera de las soluciones de producción `src/*/*.sln`) que siembra en orden de dependencias:
  1. **Área 3 (`ascenso_programas`):** programa `Vigente` alineado con el primer UUID de `KEYCLOAK_DEMO_PROGRAMAS`, configuración aprobada, presupuesto y cupo, donante con aporte, universidad aliada con convenio vigente y costo de matrícula, oferta `Emitida`, compromiso `PendienteDeRevision` y beca activa cancelable que permite demostrar liberación de cupo y presupuesto.
  2. **Área 1 (`ascenso_postulacion`):** perfil de `postulante.demo` (vinculado al `sub` real de `ascenso_identidad`) con datos socioeconómicos cifrados con `CifradorAesGcm`, ciclo abierto asociado al programa y periodo actual, postulaciones en `EnPreparacion`, `Recibida`, `EnVerificacion`, `EnEvaluacion` y `NoElegible`, y documentos aprobados/rechazados.
  3. **Área 2 (`ascenso_evaluacion`):** comité evaluador del programa con `evaluador1.demo` (Jefatura) y `evaluador2.demo` (evaluador externo), ciclo en curso con rúbrica cuyos pesos suman 100 %, evaluaciones asignadas/enviadas incluyendo un caso con discrepancia, y un segundo ciclo consolidado con `Ranking` emitido y `ListaDeEspera` en estado `Vigente`.
- Manifiesto declarativo `deploy/demo/datos/areas1-2-3-demo.json` con todos los datos base reutilizables.
- Tres modos de ejecución idénticos a `Ascenso.Demo.Areas45`: `-Aislado` (PostgreSQL 16 desechable con Testcontainers, migra, siembra dos veces y verifica), `-DemoLocal` (siembra idempotente sobre PostgreSQL local leyendo `.env` y `ascenso_identidad`, sin imprimir secretos) y `-Verificar` (comprueba todos los registros sin mutar datos).
- Lanzadores PowerShell `deploy/demo/sembrar-areas1-2-3-demo.ps1` y `deploy/demo/verificaciones/verificar-areas1-2-3-demo.ps1`.
- Proyecto de pruebas independiente `deploy/demo/herramientas/Ascenso.Demo.Areas123.Tests` (xUnit + FluentAssertions, patrón AAA, nombres de 3 segmentos).

## Capabilities

### New Capabilities

- `demo-seed-negocio`: Sembrado idempotente y verificable de datos de negocio para demostración y certificación en vivo de las áreas del sistema.

### Modified Capabilities

*(Ninguna)*

## Impact

- Nuevos archivos únicamente bajo `deploy/demo/` y `openspec/`.
- Cero modificaciones en `src/`, migraciones EF Core, `docker-compose.yml`, `.env.example` ni `deploy/keycloak/realm-ascenso.json`.
- Sin secretos ni credenciales reales en el repositorio.
