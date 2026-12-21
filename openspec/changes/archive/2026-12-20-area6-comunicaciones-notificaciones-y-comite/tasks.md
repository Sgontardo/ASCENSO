## 1. Fase roja TDD — Pruebas nuevas antes de implementar

- [x] 1.1 Agregar pruebas unitarias en `CatalogoDeNotificacionesTests.cs` para `IntegridadDeBitacoraComprometida` (incluida `secuencia` > `int.MaxValue` y `registroAfectadoId` opcional), `UsuarioDesactivado`, `PermisosDeUsuarioCambiados` (`Todos` y lista de programas), `DatosDePagoRegistrados` (propio vs `titularTerceroConfirmado = true`, solo últimos 4 dígitos), `ReporteFinancieroListo` (con y sin archivo, sin URL firmada) y `DesembolsoReprogramado`.
- [x] 1.2 Agregar pruebas de dominio en `Ascenso.Comunicaciones.Domain.Tests/Recordatorios/RecordatoriosTests.cs` para agrupación por `loteId` (mismo `loteId`, dos lotes distintos sin mezclar ni reiniciar temporizadores, respaldo `loteId == null`, `QuitarEvaluacion` descontando del lote, y fila legada con `AsignacionesSinAvisar > 0`).
- [x] 1.3 Agregar pruebas de aplicación (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`) en `CatalogoDePlazosTests` / `ComiteTests` verificando lectura de `loteId` opcional en `EvaluadorAsignado`, propagación en `AplicarEventoDePlazos` y generación de avisos separados por `loteId` con claves determinísticas.
- [x] 1.4 Agregar pruebas de integración en `src/Comunicaciones/tests/Ascenso.Comunicaciones.Integration.Tests/` verificando: (a) recepción y notificación en PostgreSQL real de los 6 eventos nuevos (incluyendo coexistencia de `UsuarioDesactivado` con anulación de plazos), y (b) persistencia `jsonb` de `lotes_sin_avisar` con dos `loteId` distintos generando dos notificaciones separadas más el caso sin `loteId`.
- [x] 1.5 Confirmar que las pruebas nuevas fallan antes de implementar (fase roja TDD).

## 2. Catálogo de notificaciones (C6 + Área 4 §3.1)

- [x] 2.1 Añadir `EnteroLargo(string campo)` en `CatalogoDeNotificaciones.Lector`.
- [x] 2.2 Implementar en `src/Comunicaciones/Ascenso.Comunicaciones.Application/Notificaciones/CatalogoDeNotificaciones.cs` las 6 traducciones (`IntegridadDeBitacoraComprometida`, `UsuarioDesactivado`, `PermisosDeUsuarioCambiados`, `DatosDePagoRegistrados`, `ReporteFinancieroListo`, `DesembolsoReprogramado`) con sus payloads reales y reglas RD-25.

## 3. Agrupación por `loteId` con respaldo de 1 minuto (Tarea 2.3 · HU-64)

- [x] 3.1 Añadir `LoteDeAvisoPendiente` y `AvisoDeLoteListo` en `ValoresDeRecordatorios.cs`, y ampliar `AsignacionesAvisadasAlComite` con `Guid? LoteId = null` en `EventosDeRecordatorios.cs`.
- [x] 3.2 Actualizar `Plazo.cs` con `_lotesPendientes`, `AgregarEvaluacion(..., Guid? loteId = null)`, `QuitarEvaluacion` descontando del lote, `LotesListosParaAvisar`, `AvisoPendiente` (retrocompatible), `RegistrarAvisoDeLote` y `RegistrarAviso` (retrocompatible), manteniendo sincronizado `AsignacionesSinAvisar` y `Plazo.UltimaAsignacionEn` para el respaldo `loteId == null`.
- [x] 3.3 Actualizar `AccionSobrePlazo` y `"EvaluadorAsignado"` en `CatalogoDePlazos.cs` para leer `loteId` opcional, y actualizar `AplicarEventoDePlazos` y `AvisarAsignacionesAlComite` en `ComandosDeRecordatorios.cs` para procesar todos los lotes listos con referencias determinísticas por `loteId`.
- [x] 3.4 Mapear `_lotesPendientes` en `ComunicacionesDbContext.MapearPlazo` como columna `lotes_sin_avisar` (`jsonb`) con `ValueConverter` y `ValueComparer` explícito, y generar la migración aditiva EF Core `Hu64LotesDeAvisoAlComite` (`defaultValueSql: "'[]'::jsonb"`) actualizando `ComunicacionesDbContextModelSnapshot.cs`.

## 4. Verificación, sincronización y archivado OpenSpec

- [x] 4.1 Ejecutar `dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln` y confirmar 0 fallos (Domain, Application, Architecture, Integration).
- [x] 4.2 Ejecutar `openspec validate area6-comunicaciones-notificaciones-y-comite --strict`.
- [x] 4.3 Verificar que no hay secretos, no hay referencias nuevas a `Moq`, y no hay cambios fuera de `src/Comunicaciones/` y `openspec/`.
- [x] 4.4 Sincronizar el delta en `openspec/specs/notificaciones/spec.md` (conservando `## Purpose` y sin encabezados `## ADDED Requirements`).
- [x] 4.5 Marcar todos los checkboxes de `tasks.md` en `[x]`, mover el change a `openspec/changes/archive/2026-12-20-area6-comunicaciones-notificaciones-y-comite/` y ejecutar `openspec validate --specs` (sin ejecutar `git commit` ni `git push`).
