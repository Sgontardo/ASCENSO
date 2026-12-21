## ADDED Requirements

### Requirement: Notificaciones de seguimiento académico y renovación del Área 5
`CatalogoDeNotificaciones` MUST traducir `ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada` y `ReservaDePresupuestoRechazada` hacia el becario, coordinador o Dirección según corresponda, omitiendo siempre `promedio`. `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` MUST NOT generar notificación directa. (RF-29, HU-62, RD-25)

#### Scenario: Eventos de reporte académico notifican sin exponer promedio
- **GIVEN** eventos `ReporteAcademicoRecibido` y `ReporteAcademicoTardio` que traen un campo `promedio`
- **WHEN** `CatalogoDeNotificaciones` los traduce
- **THEN** notifica al becario (recibido) y al coordinador (tardío) sin incluir el valor ni el texto del promedio en la notificación

#### Scenario: ReporteAcademicoCertificadoPorUniversidad informa condiciones pendientes si existen
- **GIVEN** un evento `ReporteAcademicoCertificadoPorUniversidad` con lista `pendientes` no vacía y con `pendientes` vacía
- **WHEN** `CatalogoDeNotificaciones` lo traduce
- **THEN** notifica al becario la certificación universitaria sin `promedio` y solo solicita revisar condiciones pendientes cuando la lista no está vacía

#### Scenario: RenovacionSolicitada, RenovacionAprobada y ReservaDePresupuestoRechazada notifican a sus destinatarios
- **GIVEN** eventos `RenovacionSolicitada` (con `informarADireccion`), `RenovacionAprobada` y `ReservaDePresupuestoRechazada`
- **WHEN** `CatalogoDeNotificaciones` los traduce
- **THEN** notifica al becario, coordinador y/o Dirección según los indicadores del evento, incluyendo el motivo en el rechazo presupuestario

#### Scenario: Aperturas de reporte y ventana de renovación no generan notificación directa
- **GIVEN** eventos `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`
- **WHEN** se consulta `CatalogoDeNotificaciones.Conoce` y `Traducir`
- **THEN** ambos eventos devuelven no conocidos y no generan notificaciones directas
