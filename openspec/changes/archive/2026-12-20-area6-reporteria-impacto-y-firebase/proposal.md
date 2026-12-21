## Why

Cerrar el último change del Bloque A dejando `Ascenso.Reporteria` completo y alineado con el contrato congelado (`docs/acuerdos/contratos-interareas-areas6-7.md` §2.5 y §2.6): proyectar y normalizar el promedio académico real del Área 5 usando `escalaMaxima` a la escala común `0–20` con trazabilidad y entregar el diseño institucional con logotipo del PDF de reporte de impacto (Tarea `3.4`, HU-68), además de migrar los tres almacenes de archivos binarios a Firebase Storage mediante `IAlmacenDeArchivos` (`Google.Cloud.Storage.V1` `4.10.0`) y eliminar las **3** tablas `bytea` de PostgreSQL (`pdf_de_reporte_de_impacto`, `archivo_de_reporte_institucional` [**C7**] y `paquete_de_auditoria`; Tareas `5.1` y `5.2` de Reportería, RD-01 / RN-13).

## What Changes

- **Proyección de promedio académico y riesgo (Tarea `3.4`, contrato §2.5 y §2.6):**
  - `ProyeccionesDeImpacto`: aceptar los eventos reales del Área 5 (`ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, manteniendo compatibilidad con `RendimientoAcademicoRegistrado`/`ReporteAcademicoValidado`); validar `escalaMaxima > 0` y `0 <= promedio <= escalaMaxima`; aplicar escala fija `20` únicamente para `ReporteAcademicoCertificadoPorUniversidad` (y el reetiquetado universitario actual `ReporteAcademicoRecibido` con `origen == "Universidad"` sin `escalaMaxima` ni `reporteId`); rechazar con `Validacion.EventoIncompleto` cualquier promedio sin escala válida o fuera de rango sin asumir `20`; normalizar a escala `0–20` (`promedio * 20 / escalaMaxima`) y conservar `PromedioOriginal` y `EscalaMaxima` en `PromedioProyectado`; evitar que eventos tardíos o fuera de orden sobrescriban una versión más reciente (`cuando < fila.RegistradoEn`).
  - `ProyeccionesDeRiesgo`: aceptar también `ReporteAcademicoTardio` y `ReporteAcademicoCertificadoPorUniversidad` apagando `ReporteVencido = false` con guarda cronológica.
- **Diseño institucional y logotipo del PDF de impacto (Tarea `3.4`, HU-68):**
  - Reemplazar la salida de texto plano de `GeneradorDePdfDeImpacto` por un diseño PDF 1.4 institucional estructurado sin dependencias externas (A4 vertical, fuentes `/Helvetica` y `/Helvetica-Bold`, flujos sin compresión compatibles con verificación textual): encabezado con logotipo vectorial de la Fundación ASCENSO, bloque de resumen ejecutivo con escala normalizada `0–20`, secciones estructuradas por programa, perfiles individuales autorizados y pie de página con aviso de anonimización/privacidad y numeración de páginas.
- **Firebase Storage y eliminación de las 3 tablas `bytea` (Tareas `5.1` y `5.2` + C7):**
  - Paquete `Google.Cloud.Storage.V1` (`4.10.0`) en `Ascenso.Reporteria.Infrastructure.csproj`.
  - Puerto `IAlmacenDeArchivos` (`GuardarAsync`, `LeerAsync`, `EliminarAsync`) e implementaciones `AlmacenDeArchivosFirebase` (`FIREBASE_STORAGE_BUCKET` / `FIREBASE_CREDENTIALS_PATH`), `AlmacenDeArchivosEnMemoria` (solo `Development`, bloqueado fuera de `Development` en `Program.cs` mediante `AlmacenDeArchivos:UsarSimulado`) y `AlmacenDeArchivosNoDisponible` (fail-closed `Integracion.AlmacenDeArchivosNoDisponible` → HTTP `503`).
  - Reemplazar los 3 adaptadores en base (`ArchivosDeImpactoEnBase`, `ArchivosInstitucionalesEnBase`, `AlmacenDePaquetesEnBase`) por adaptadores sobre `IAlmacenDeArchivos` con claves sanitizadas (`reporteria/impacto/{reporteId:D}.pdf`, `reporteria/institucional/{exportacionId:D}`, `reporteria/auditoria/{exportacionId:D}.zip`), propagando errores `503` sin confirmar transacciones en los casos de uso y purgando paquetes de auditoría vencidos vía `IAlmacenDePaquetes.EliminarAsync`.
  - Eliminar `PdfDeReporte`, `ArchivoInstitucionalGuardado` y `PaqueteGuardado` (`DbSet<PaqueteGuardado> Paquetes`) del modelo EF Core.
  - Migración EF Core única `Hu68Hu69Hu72ImpactoYFirebase` (`DropTable` de las 3 tablas `bytea` + columnas `promedio_original` y `escala_maxima` y precisión `(8,4)` en `promedio_proyectado`).
  - Overlay `src/Reporteria/compose.firebase.yml` y variable vacía `REPORTERIA_FIREBASE_ARCHIVO=` en `.env.example` (0 secretos).

## Capabilities

### New Capabilities

Ninguna.

### Modified Capabilities

- `reporte-de-impacto`: normalización de promedios académicos del Área 5 con `escalaMaxima` a `0–20` con trazabilidad, diseño institucional del PDF con logotipo vectorial y almacenamiento externo sin tabla `bytea`.
- `reporte-institucional`: almacenamiento de exportaciones CSV/PDF en Firebase Storage sin tabla `bytea` (`archivo_de_reporte_institucional`, C7).
- `exportacion-para-auditoria`: almacenamiento y purga remota de paquetes ZIP de auditoría en Firebase Storage sin tabla `bytea` (`paquete_de_auditoria`).

## Impact

- `src/Reporteria/**`: Domain, Application, Infrastructure, Api, migración EF Core, `compose.firebase.yml` y pruebas con `xUnit + NSubstitute + FluentAssertions` (sin añadir `Moq`).
- `.env.example`: solo variable vacía `REPORTERIA_FIREBASE_ARCHIVO=`, 0 secretos.
- **Fuera de alcance:** `src/Comunicaciones`, `src/Administracion`, Áreas 1–5 (Bloque B).
