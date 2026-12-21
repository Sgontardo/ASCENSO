## Why

Faltan por cerrar las **Tareas `3.2` y `3.3`** y las **notificaciones del Área 5** congeladas en `docs/acuerdos/contratos-interareas-areas6-7.md` (§2.2, §2.3 y §2.5):

1. **Tarea 3.3 (revocación/conclusión):** `BecaRevocada` y `BecaConcluida` no anulan todavía los plazos pendientes del becario (`Compromiso`, `ReporteAcademico`, `VentanaDeRenovacion`), por lo que el proceso diario seguiría enviando recordatorios sobre becas terminadas.
2. **Tarea 3.2 (CA-63.4 y CA-63.5):** `CatalogoDePlazos` no conoce `PeriodoDeReporteAbierto`, `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `VentanaDeRenovacionAbierta` ni `RenovacionSolicitada`, y `Plazo` no almacena el código de periodo requerido para mostrar `"Reporte académico AAAA-N"` (CA-63.4).
3. **Notificaciones del Área 5 (§2.5):** `CatalogoDeNotificaciones` carece de plantillas para `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada` y `ReservaDePresupuestoRechazada`, debiendo omitir siempre `promedio`.

## What Changes

- **Proyección local de becas vigentes (`beca_vigente_para_plazos`):** añadir entidad/tabla `BecaVigenteParaPlazos`, puerto `IBecasVigentesParaPlazos` y manejador `ProyeccionDeBecasParaPlazos` (registrado antes de `AplicarPlazosAlRecibirEvento`) que mantiene becas vigentes (`OfertaAceptada`, `BecaOtorgada`, `BecaActivada`, `BecaRenovada`, `BecaReactivada`, `BecaSuspendida`) y marca como no vigentes `BecaRevocada` y `BecaConcluida`.
- **Plazos del Área 5 y revocación (`Plazo`, `CatalogoDePlazos`, `ComandosDeRecordatorios`, `ContenidoDeRecordatorios`, `IPlazosRepository`, `IHorarioDeLaFundacion`):**
  - Añadir `Periodo` opcional (`varchar(20)`) a `Plazo` para enriquecer los textos de `ContenidoDeRecordatorios` (CA-63.4: `"Reporte académico {Periodo}"` y ventana de renovación con periodo).
  - Añadir `FinDelDiaLocal(DateOnly fecha)` en `IHorarioDeLaFundacion` / `HorarioDeLaFundacion` para resolver `fechaLimiteDeEntrega` (`YYYY-MM-DD`) a las `23:59` en la zona horaria de la Fundación (`America/Caracas`).
  - Añadir referencias determinísticas SHA-256 `ReferenciaDeReporteAcademico(becaId, periodoAcademicoId)` y `ReferenciaDeVentanaDeRenovacion(becaId, periodoAcademicoId)`.
  - Soportar `PeriodoDeReporteAbierto` (por programa o global si `programaId` es nulo; rechazar `Guid.Empty`), `VentanaDeRenovacionAbierta` (por programa, reprogramable sin reabrir plazos cumplidos vía `ExisteCumplidoAsync`), cumplimiento por `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad` (CA-63.5) y `RenovacionSolicitada`, y anulación masiva por becario (`AnularPorBecario` / `PendientesDelBecarioAsync`) ante `BecaRevocada` y `BecaConcluida`.
- **Notificaciones del Área 5 (`CatalogoDeNotificaciones.cs`):** añadir las 6 plantillas acordadas en §2.5 (sin incluir nunca `promedio`; `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` no generan notificación directa).
- **Migración EF Core aditiva (`Hu63PlazosArea5YRevocacion`):** añade columna `periodo` (`varchar(20)`, nullable) en `comunicaciones.plazo` y tabla `comunicaciones.beca_vigente_para_plazos`.
- **Alcance excluido explícito:** NO implementar SMS, feriados ni Firebase Storage (Change `08`). NO modificar `src/GestionDeBecas`, `src/Programas`, `src/Reporteria` ni `docker-compose.yml`. NO añadir `Moq` ni secretos.

## Capabilities

### New Capabilities

_(Ninguna; las capacidades amplían `recordatorios` y `notificaciones`.)_

### Modified Capabilities

- `recordatorios`: apertura, reprogramación, cumplimiento y anulación de plazos del Área 5 y anulación de plazos del becario ante `BecaRevocada` y `BecaConcluida` (CA-63.4, CA-63.5).
- `notificaciones`: seis plantillas de seguimiento académico y renovación del Área 5 sin exponer `promedio`.

## Impact

- Código en `src/Comunicaciones/Ascenso.Comunicaciones.{Domain,Application,Infrastructure}/`.
- Migración aditiva `Hu63PlazosArea5YRevocacion` en `Persistencia/Migraciones/` y snapshot actualizado.
- Pruebas en `Domain.Tests`, `Application.Tests` e `Integration.Tests` (`xUnit + NSubstitute + FluentAssertions`, sin `Moq`).
- Specs sincronizadas en `openspec/specs/{recordatorios,notificaciones}/spec.md` al archivar.
- Sin cambios fuera de `src/Comunicaciones/` y `openspec/`.
