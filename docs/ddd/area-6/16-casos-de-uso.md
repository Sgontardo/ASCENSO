# 16 · Casos de uso y trazabilidad

Cadena completa: **RF del PRD → HU del equipo → caso de uso (comando) → agregado / bounded context → capability de OpenSpec → requisitos**. Si una fila no tiene requisito, falta algo; si un requisito no tiene fila, sobra algo.

Los casos de uso viven en la capa de aplicación de cada módulo; solo orquestan: autorizan (Área 7), cargan agregados, llaman a sus métodos, registran en la bitácora y guardan. Ninguna regla de negocio vive aquí.

Ruta de los specs: los specs de OpenSpec se suben con un change por historia de usuario (HU-62 a HU-72), cada uno en su rama `feature/huNN-...` (como en el Área 2), en `openspec/changes/<change-de-la-HU>/specs/<capability>/spec.md`.

## 1. RF → HU → caso de uso → capability

| RF | HU | Casos de uso (comandos / consultas) | Agregado · BC | Capability | Requisitos |
|---|---|---|---|---|---|
| RF-29 | HU-62 | `NotificarHito`, `EnviarNotificacion`, `MarcarNotificacionLeida` | `Notificacion` · Comunicaciones | `notificaciones` | Notificación por cada hito del catálogo; Contenido de la notificación; Canales de entrega; Envío en segundo plano; Falla de envío sin reversión; Destinatario sin correo válido; Sin notificaciones duplicadas; Notificación en tiempo real; Estado de la notificación |
| RF-30 | HU-63 | `AbrirPlazo`, `CumplirPlazo`, `AnularPlazo`, `EnviarRecordatoriosDelDia`, `ConfigurarPoliticaDeComunicacion` | `Plazo`, `PoliticaDeComunicacion` · Comunicaciones | `recordatorios` | Plazos cubiertos por recordatorios; Antelación configurable por programa; Configuración de la antelación; Sin recordatorio de tareas cumplidas; Contenido del recordatorio; Recordatorios solo hacia el futuro; Sin recordatorios repetidos |
| RF-31 | HU-64 | `AvisarAsignacionesAlComite`, `EnviarRecordatoriosDelDia` (comité) | `Notificacion`, `Plazo` · Comunicaciones | `notificaciones`, `recordatorios` | Aviso de asignaciones al comité; Recordatorios al comité con pendientes |
| RF-32 | HU-65 | `AbrirConsulta`, `EscribirEnConsulta`, `CerrarConsulta` | `Consulta` · Comunicaciones | `consultas` | Consulta ligada a un expediente propio; Estados de la consulta; Reabrir al escribir de nuevo; Cierre de la consulta; Mensajes no vacíos y adjuntos; Mensajes en tiempo real; Mensaje enviado sin conexión |
| RF-32 | HU-66 | `ResponderConsulta`, `DerivarConsulta`, `CerrarConsulta`, consulta "Bandeja" | `Consulta` · Comunicaciones | `consultas` | Bandeja del Coordinador; Consulta sin respuesta; Derivar una consulta sobre pagos; Consulta y conflicto de interés; Cierre de la consulta |
| RF-33 | HU-67 | `OtorgarConsentimiento`, `RetirarConsentimiento` | `ConsentimientoDePresentacion` · Reportería | `consentimiento-de-presentacion` | Sin consentimiento por defecto; Otorgar el consentimiento; Datos que nunca se comparten; Retirar el consentimiento; Consentimiento de una beca que terminó; Historial del consentimiento |
| RF-33 | HU-68 | `GenerarReporteDeImpacto`, `EnviarReporteDeImpacto`, `ProgramarReporteDeImpacto` | `ReporteDeImpacto`, `ProgramacionDeReporteDeImpacto` · Reportería | `reporte-de-impacto` | Contenido agregado del reporte; Sin datos sensibles individuales; Protección de grupos pequeños; Perfiles individuales con consentimiento; Vista previa con fecha de corte; Exportar y enviar al donante; Sin datos para el periodo; Generación rápida; Envío periódico programado; Acceso al reporte de impacto |
| RF-34 | HU-69 | `ConsultarConsolidadoInstitucional`, `ExportarConsolidadoInstitucional` | `ProyeccionInstitucional`, `ExportacionDeReporte` · Reportería | `reporte-institucional` | Totales consolidados; Filtros y agrupaciones; Sin afectar las operaciones diarias; Fecha de actualización visible; Sin datos para los filtros; Exportación del consolidado; Acceso solo para Dirección |
| RF-35 | HU-70 | `IBitacora.Registrar`, `VerificarIntegridadDeBitacora` | `RegistroDeBitacora` · Auditoría (núcleo compartido) | `bitacora-de-auditoria` | Registro de cada decisión; Acciones del sistema; Justificación obligatoria; Decisión y registro juntos; Bitácora inmutable; Integridad verificable; Datos sensibles en la bitácora |
| RF-35 | HU-71 | `ConsultarBitacora`, `ExportarBitacora` | consulta · Auditoría | `bitacora-de-auditoria` | Búsqueda en la bitácora; Alcance de la consulta de la bitácora; Exportar la bitácora |
| RF-36 | HU-72 | `SolicitarExportacionParaAuditoria`, `GenerarPaqueteDeAuditoria` | `ExportacionParaAuditoria` · Auditoría | `exportacion-para-auditoria` | Contenido del paquete de auditoría; Vista previa antes de confirmar; Generación en segundo plano; Sin datos para los filtros; Datos protegidos en el paquete; Documento no disponible; Enlace de descarga temporal; Trazabilidad y acceso de la exportación |

## 2. Comandos: actor, agregado y eventos

| Comando | Actor | Agregado | Eventos |
|---|---|---|---|
| `NotificarHito(evento)` | Sistema (manejador de eventos) | Notificacion | `NotificacionCreada` (interno) |
| `EnviarNotificacion(id, canal)` | Sistema (trabajo en segundo plano) | Notificacion | `NotificacionEnviada` / `NotificacionFallida` |
| `MarcarNotificacionLeida(id)` | Destinatario | Notificacion | `NotificacionLeida` |
| `AbrirPlazo` / `CumplirPlazo` / `AnularPlazo` | Sistema (manejadores) | Plazo | `PlazoAbierto`, `PlazoCumplido`, `PlazoAnulado` (internos) |
| `EnviarRecordatoriosDelDia(fecha)` | Sistema (proceso diario) | Plazo | `RecordatorioEnviado`, `RecordatorioAlComiteEnviado` |
| `AvisarAsignacionesAlComite(ciclo, asignaciones)` | Sistema | Notificacion (agrupada por evaluador) | `NotificacionCreada` |
| `ConfigurarPoliticaDeComunicacion(programa, …)` | Coordinador responsable / Dirección | PoliticaDeComunicacion | `PoliticaDeComunicacionCambiada` |
| `AbrirConsulta` | Postulante / Becario | Consulta | `ConsultaAbierta` |
| `EscribirEnConsulta` | Solicitante | Consulta | `MensajeDeConsultaEnviado`, `ConsultaReabierta` |
| `ResponderConsulta` | Coordinador / Adm. financiero (derivada) | Consulta | `ConsultaRespondida` |
| `DerivarConsulta` | Coordinador | Consulta | `ConsultaDerivada` |
| `CerrarConsulta` | Solicitante / Coordinador | Consulta | `ConsultaCerrada` |
| `OtorgarConsentimiento(beca, datos, testimonio?)` | Becario | ConsentimientoDePresentacion | `ConsentimientoOtorgado` |
| `RetirarConsentimiento(beca)` | Becario | ConsentimientoDePresentacion | `ConsentimientoRetirado` |
| `GenerarReporteDeImpacto(donante, programas, periodo)` | Dirección | ReporteDeImpacto | `ReporteDeImpactoGenerado` |
| `EnviarReporteDeImpacto(reporte)` | Dirección | ReporteDeImpacto | `ReporteDeImpactoEnviado` |
| `ProgramarReporteDeImpacto(donante, programas)` | Dirección | ProgramacionDeReporteDeImpacto | `ReporteDeImpactoProgramado` |
| `ExportarConsolidadoInstitucional(filtros, formato)` | Dirección | ExportacionDeReporte | `ReporteInstitucionalExportado` |
| `RegistrarEnBitacora(entrada)` (puerto del núcleo compartido) | Cualquier caso de uso que decide | RegistroDeBitacora | — (el propio registro) |
| `VerificarIntegridadDeBitacora()` | Sistema (diario) | — | `IntegridadDeBitacoraVerificada`, `IntegridadDeBitacoraComprometida` |
| `ExportarBitacora(filtros, formato)` | Dirección / Coordinador | — | `BitacoraExportada` |
| `SolicitarExportacionParaAuditoria(filtros)` | Administrador financiero / Dirección | ExportacionParaAuditoria | `ExportacionParaAuditoriaSolicitada` |
| `GenerarPaqueteDeAuditoria(id)` | Sistema (segundo plano) | ExportacionParaAuditoria | `ExportacionParaAuditoriaGenerada`, `ExportacionParaAuditoriaSinDatos`, `DocumentoFaltanteEnExportacion` |

## 3. Cobertura de criterios de aceptación

Todos los criterios de aceptación de las HU-62 a HU-72 tienen al menos un escenario en los specs. Ejemplos de correspondencia:

| CA | Escenario |
|---|---|
| CA-62.2 | `notificaciones` › Envío en segundo plano › Cierre de ciclo masivo |
| CA-63.1 / CA-63.2 | `recordatorios` › Antelación por defecto / Oferta respondida antes del segundo recordatorio |
| CA-65.5 | `consultas` › Consulta ligada a un expediente propio › Expediente ajeno |
| CA-67.3 | `consentimiento-de-presentacion` › Retirar el consentimiento › Retiro antes de un reporte |
| CA-68.4 | `reporte-de-impacto` › Protección de grupos pequeños › Carrera con dos becarios |
| CA-69.3 | `reporte-institucional` › Sin afectar las operaciones diarias › Consulta grande en horario pico |
| CA-70.4 | `bitacora-de-auditoria` › Decisión y registro juntos › Falla al guardar el registro |
| CA-72.4 | `exportacion-para-auditoria` › Datos protegidos en el paquete › Revisión del paquete |

## 4. Totales

| Elemento | Cantidad |
|---|---|
| RF cubiertos | 8 (RF-29 a RF-36) |
| HU cubiertas | 11 (HU-62 a HU-72) |
| Bounded contexts | 3 |
| Capabilities de OpenSpec | 8 |
| Requisitos | 70 |
| Escenarios GIVEN/WHEN/THEN | 99 |
