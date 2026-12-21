## 1. Fase roja TDD — Pruebas nuevas antes de implementar

- [x] 1.1 Agregar pruebas unitarias en `CatalogoDeNotificacionesTests.cs` para `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad` (con y sin `pendientes`), `RenovacionSolicitada` (con `informarADireccion` true/false y flags de aviso), `RenovacionAprobada` y `ReservaDePresupuestoRechazada` (verificando que `promedio` nunca aparece y que `PeriodoDeReporteAbierto` / `VentanaDeRenovacionAbierta` no están en el catálogo).
- [x] 1.2 Agregar pruebas unitarias en `CatalogoDePlazosTests` y `ManejadoresDeRecordatoriosTests` (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`) cubriendo `PeriodoDeReporteAbierto` (`YYYY-MM-DD` → 23:59 hora Fundación, `programaId` nulo global, rechazo de `Guid.Empty`), `VentanaDeRenovacionAbierta`, cumplimiento por recibido/tardío/certificado/renovación, no reapertura de plazos cumplidos, `BecaRevocada`/`BecaConcluida` y contenido CA-63.4 (`"Reporte académico 2027-1"`).
- [x] 1.3 Agregar pruebas de integración en `src/Comunicaciones/tests/Ascenso.Comunicaciones.Integration.Tests/Recordatorios/` cubriendo en PostgreSQL real: proyección de becas vigentes, CA-63.4, CA-63.5 (reporte recibido, tardío y certificado), "Renovación ya solicitada", `BecaRevocada`/`BecaConcluida` anulando plazos y marcando no vigente, aislamiento respecto a otros becarios y plazos del comité, y notificaciones del Área 5 sin `promedio`.
- [x] 1.4 Confirmar que las pruebas nuevas fallan antes de implementar (fase roja TDD).

## 2. Proyección de becas vigentes, dominio y persistencia (Tareas 3.2 y 3.3)

- [x] 2.1 Añadir `Periodo` opcional (`string? periodo = null`) en `Plazo.cs` y actualizar `ContenidoDeRecordatorios.cs` para incluir el código de periodo en `ReporteAcademico` (CA-63.4: `"Reporte académico AAAA-N"`) y `VentanaDeRenovacion`.
- [x] 2.2 Ampliar `PuertosDeRecordatorios.cs` con `IBecasVigentesParaPlazos`, `BecaVigente`, `IPlazosRepository.ExisteCumplidoAsync`, `IPlazosRepository.PendientesDelBecarioAsync` e `IHorarioDeLaFundacion.FinDelDiaLocal(DateOnly fecha)`.
- [x] 2.3 Implementar `BecaVigenteParaPlazos`, `ProyeccionDeBecasParaPlazos`, `BecasVigentesParaPlazosEnBase`, los nuevos métodos de `PlazosRepository` y `HorarioDeLaFundacion.FinDelDiaLocal` en `AdaptadoresDeRecordatorios.cs` / `TrabajosDeRecordatorios.cs`.
- [x] 2.4 Mapear `Plazo.Periodo` (`varchar(20)`) y `BecaVigenteParaPlazos` (`comunicaciones.beca_vigente_para_plazos`) en `ComunicacionesDbContext.cs`, registrar `ProyeccionDeBecasParaPlazos` en `DependencyInjection.cs` **antes** de `AplicarPlazosAlRecibirEvento`, y generar la migración aditiva EF Core `Hu63PlazosArea5YRevocacion` + snapshot.

## 3. Catálogo de plazos y manejadores del Área 5 + revocación

- [x] 3.1 Actualizar `CatalogoDePlazos.cs` con `ReferenciaDeReporteAcademico`, `ReferenciaDeVentanaDeRenovacion`, operaciones `AbrirParaBecasVigentes` y `AnularPorBecario`, soporte de `FechaSoloDia`, validación `programaId == Guid.Empty` en `PeriodoDeReporteAbierto`, y las entradas de `PeriodoDeReporteAbierto`, `VentanaDeRenovacionAbierta`, `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `BecaRevocada` y `BecaConcluida`.
- [x] 3.2 Actualizar `ComandosDeRecordatorios.cs` para resolver `IBecasVigentesParaPlazos` (parámetro opcional en constructor para compatibilidad con pruebas existentes), aplicar `FinDelDiaLocal` cuando venga `FechaSoloDia`, evitar reabrir plazos ya cumplidos (`ExisteCumplidoAsync`), y anular todos los plazos pendientes del becario ante `AnularPorBecario`.

## 4. Notificaciones del Área 5 en `CatalogoDeNotificaciones` (§2.5)

- [x] 4.1 Implementar en `src/Comunicaciones/Ascenso.Comunicaciones.Application/Notificaciones/CatalogoDeNotificaciones.cs` las 6 traducciones del Área 5 (`ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada`, `ReservaDePresupuestoRechazada`) garantizando la omisión total de `promedio`.

## 5. Verificación, sincronización y archivado OpenSpec

- [x] 5.1 Ejecutar `dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln` y confirmar 0 fallos (Domain, Application, Architecture, Integration).
- [x] 5.2 Ejecutar `openspec validate area6-comunicaciones-plazos-area5-y-revocacion --strict`.
- [x] 5.3 Verificar que no hay secretos, no hay referencias nuevas a `Moq`, y no hay cambios fuera de `src/Comunicaciones/` y `openspec/`.
- [x] 5.4 Sincronizar los deltas en `openspec/specs/recordatorios/spec.md` y `openspec/specs/notificaciones/spec.md` (conservando `## Purpose` y sin encabezados `## ADDED Requirements`).
- [x] 5.5 Marcar todos los checkboxes de `tasks.md` en `[x]`, mover el change a `openspec/changes/archive/2026-12-20-area6-comunicaciones-plazos-area5-y-revocacion/` y ejecutar `openspec validate --specs` (sin ejecutar `git commit` ni `git push`).
