## 1. Pruebas primero (TDD — fase roja)

- [x] 1.1 Añadir pruebas unitarias y de integración (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`) para `ProyeccionesDeImpacto`: normalización de `escalaMaxima` (`100`, `5`, `20`), `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad` (con nota y con `promedio = null`), compatibilidad del reetiquetado universitario (`origen = "Universidad"` sin `escalaMaxima` ni `reporteId`), rechazo `Validacion.EventoIncompleto` sin escala o fuera de rango, orden cronológico, trazabilidad (`PromedioOriginal`, `EscalaMaxima`) y redondeo solo al presentar en perfil individual/agregado.
- [x] 1.2 Añadir pruebas para `ProyeccionesDeRiesgo` verificando que `ReporteAcademicoTardio` y `ReporteAcademicoCertificadoPorUniversidad` apagan `ReporteVencido = false` respetando la guarda cronológica.
- [x] 1.3 Añadir pruebas para el PDF institucional de impacto verificando encabezado `FUNDACIÓN ASCENSO`, operadores vectoriales de logotipo, secciones estructuradas, escala `0–20`, numeración de páginas, flujos sin compresión legibles en `Latin1` y ausencia de datos sensibles/grupos menores al umbral.
- [x] 1.4 Añadir pruebas unitarias y de integración para `AlmacenDeArchivosEnMemoria`, fallos `503` sin confirmar cambios en impacto, consolidado institucional (síncrono y segundo plano) y auditoría externa (guardar, descargar, `404`/`410` por ausencia y purga de vencidos vía `EliminarAsync`), rechazo de `AlmacenDeArchivos:UsarSimulado=true` fuera de `Development`, y verificación en PostgreSQL de que las 3 tablas `bytea` (`archivo_de_reporte_institucional`, `pdf_de_reporte_de_impacto`, `paquete_de_auditoria`) NO existen tras migrar.
- [x] 1.5 Ejecutar `dotnet test src/Reporteria/Ascenso.Reporteria.sln` y confirmar la fase roja antes de implementar.

## 2. Proyección de promedios del Área 5 y PDF institucional (Tarea 3.4 · HU-68)

- [x] 2.1 Ampliar `PromedioProyectado` con `PromedioOriginal` y `EscalaMaxima` (precisión `(8,4)` en `ReporteriaDbContext`) y actualizar `ProyeccionesDeImpacto` según las reglas del contrato §2.5 y §2.6.
- [x] 2.2 Actualizar `ProyeccionesDeRiesgo` (`AdaptadoresDelPanel.cs`) para atender `ReporteAcademicoTardio` y `ReporteAcademicoCertificadoPorUniversidad`.
- [x] 2.3 Redondear el promedio en `ReporteDeImpacto.Perfil` a 2 decimales al presentar, manteniendo sin redondeo prematuro el cálculo de `PoliticaDeAnonimizacion.PromedioAgregado`.
- [x] 2.4 Implementar el diseño PDF 1.4 institucional con logotipo vectorial, resumen ejecutivo, bloques por programa, perfiles, pie de privacidad y paginación automática en `GeneradorDePdfDeImpacto` (sin dependencias externas ni compresión).

## 3. Firebase Storage y eliminación de las 3 tablas bytea (Tareas 5.1, 5.2 y C7)

- [x] 3.1 Agregar `Google.Cloud.Storage.V1` versión `4.10.0` en `Ascenso.Reporteria.Infrastructure.csproj`.
- [x] 3.2 Definir `IAlmacenDeArchivos` (`Application/Abstracciones/AlmacenDeArchivos.cs`) e implementar `AlmacenDeArchivosFirebase`, `AlmacenDeArchivosEnMemoria` y `AlmacenDeArchivosNoDisponible` (`Infrastructure/Almacenamiento/AlmacenDeArchivos.cs`); registrar en `DependencyInjection.cs`.
- [x] 3.3 Añadir `"AlmacenDeArchivos:UsarSimulado"` a `clavesSimuladas` en `Program.cs` y habilitarlo en `appsettings.Development.json` y `ApiDePrueba.cs`.
- [x] 3.4 Reemplazar `ArchivosDeImpactoEnBase` por `ArchivosDeImpactoEnAlmacen` (`reporteria/impacto/{reporteId:D}.pdf`) y actualizar `IArchivosDeImpacto` y `CasosDeImpacto` (guardar antes de agregar, propagar `503` y `404`/`410`).
- [x] 3.5 Reemplazar `ArchivosInstitucionalesEnBase` por `ArchivosInstitucionalesEnAlmacen` (`reporteria/institucional/{exportacionId:D}`, **C7**) y actualizar `IArchivosInstitucionales` y `CasosInstitucionales` (guardar antes de `Completar`, propagar `503` y `404`).
- [x] 3.6 Reemplazar `AlmacenDePaquetesEnBase` por `AlmacenDePaquetesEnAlmacen` (`reporteria/auditoria/{exportacionId:D}.zip`), actualizar `IAlmacenDePaquetes` (incluido `EliminarAsync`), `CasosDeExportacion`, `GeneracionDePaquetes` y `TrabajoGenerarPaquetesDeAuditoria.PurgarVencidos` (sin `db.Paquetes`).
- [x] 3.7 Eliminar `PdfDeReporte`, `ArchivoInstitucionalGuardado`, `PaqueteGuardado` (`DbSet<PaqueteGuardado> Paquetes`) y sus mapeos de `ReporteriaDbContext.cs`.

## 4. Migración EF Core, overlay Firebase y .env.example

- [x] 4.1 Generar la migración EF Core única `Hu68Hu69Hu72ImpactoYFirebase` eliminando `archivo_de_reporte_institucional`, `pdf_de_reporte_de_impacto` y `paquete_de_auditoria`, y actualizando `promedio_proyectado` (`promedio` `numeric(8,4)`, `promedio_original`, `escala_maxima`).
- [x] 4.2 Crear `src/Reporteria/compose.firebase.yml` siguiendo el patrón exacto de `src/Comunicaciones/compose.firebase.yml` y añadir vacía `REPORTERIA_FIREBASE_ARCHIVO=` en `.env.example` (0 secretos).

## 5. Verificación y archivado OpenSpec

- [x] 5.1 Ejecutar `dotnet test src/Reporteria/Ascenso.Reporteria.sln` y verificar 0 fallos; verificar ausencia de secretos y de nuevas referencias a `Moq`.
- [x] 5.2 Validar `docker compose -f docker-compose.yml -f src/Reporteria/compose.firebase.yml config --quiet` (usando variables placeholder temporales si Compose exige `:?`) y ejecutar `openspec validate area6-reporteria-impacto-y-firebase --strict`.
- [x] 5.3 Sincronizar los deltas en `openspec/specs/reporte-de-impacto/spec.md`, `openspec/specs/reporte-institucional/spec.md` y `openspec/specs/exportacion-para-auditoria/spec.md` (conservando `## Purpose` y sin `## ADDED Requirements`).
- [x] 5.4 Marcar todos los checkboxes `[x]`, mover el change a `openspec/changes/archive/2026-12-20-area6-reporteria-impacto-y-firebase/`, ejecutar `openspec validate --specs` y no ejecutar `git commit` ni `git push`.
