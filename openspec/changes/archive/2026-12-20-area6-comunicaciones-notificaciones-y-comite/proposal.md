## Why

Quedan dos brechas P0 en `Ascenso.Comunicaciones` (Área 6A) antes de pasar a los plazos y eventos del Área 5:

1. **C6 + `src/Desembolsos/CONTRATOS-PENDIENTES.md` §3.1:** `CatalogoDeNotificaciones` no tiene plantillas para seis eventos reales que ya emiten Reportería, Administración y Desembolsos: `IntegridadDeBitacoraComprometida` (HU-70 CA-70.5), `UsuarioDesactivado` y `PermisosDeUsuarioCambiados` (HU-75), y `DatosDePagoRegistrados`, `ReporteFinancieroListo` y `DesembolsoReprogramado` (HU-40, HU-44 y HU-50).
2. **Tarea 2.3 (HU-64 CA-64.1):** `Ascenso.Evaluacion` ya incluye `loteId` en `EvaluadorAsignado`, pero `Comunicaciones` aún agrupa las asignaciones usando un único contador y una ventana de 1 minuto, mezclando lotes distintos que llegan seguidos.

## What Changes

- **Catálogo de notificaciones (`CatalogoDeNotificaciones.cs`):**
  - Añadir `Lector.EnteroLargo(string campo)` para leer `secuencia` (`long`) en `IntegridadDeBitacoraComprometida`.
  - Incorporar los 6 eventos con los payloads reales verificados en `src/Reporteria`, `src/Administracion` y `src/Desembolsos`, respetando RD-25 (sin datos socioeconómicos, sin números de cuenta completos y sin URLs firmadas).
- **Agrupación de avisos al comité por `loteId` con respaldo de 1 minuto (`Plazo`, `CatalogoDePlazos`, `ComandosDeRecordatorios`, `ComunicacionesDbContext` y migración EF Core aditiva):**
  - Leer `loteId` opcional en `EvaluadorAsignado`.
  - Agrupar las evaluaciones pendientes de aviso por `loteId` dentro de `Plazo` (persistido en columna `jsonb` `lotes_sin_avisar` con `ValueConverter` y `ValueComparer` explícito).
  - Emitir un aviso independiente por cada `loteId` listo sin mezclar lotes distintos y mantener el respaldo por ventana de 1 minuto cuando `loteId` es `null`.
  - Descontar evaluaciones quitadas antes del aviso del lote pendiente correspondiente.
- **Alcance excluido explícito:** NO se agregan eventos ni plazos del Área 5 (`ReporteAcademico*`, `Renovacion*`, `BecaRevocada` en plazos — corresponden al Change `07`). NO se modifican `src/Evaluacion`, `src/Reporteria`, `src/Administracion` ni `src/Desembolsos`. NO se introduce `Moq` ni secretos.

## Capabilities

### New Capabilities

_(Ninguna; las capacidades amplían el spec `notificaciones`.)_

### Modified Capabilities

- `notificaciones`: seis nuevos hitos del catálogo (C6 + Área 4 §3.1) y agrupación de avisos al comité por `loteId` con respaldo de ventana de 1 minuto (HU-64 CA-64.1).

## Impact

- Código en `src/Comunicaciones/Ascenso.Comunicaciones.{Domain,Application,Infrastructure}/`.
- Migración aditiva `Hu64LotesDeAvisoAlComite` en `src/Comunicaciones/Ascenso.Comunicaciones.Infrastructure/Persistencia/Migraciones/` y snapshot actualizado.
- Pruebas en `Domain.Tests`, `Application.Tests` e `Integration.Tests` (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`).
- Spec sincronizada en `openspec/specs/notificaciones/spec.md` al archivar.
- Sin cambios fuera de `src/Comunicaciones/` y `openspec/`.
