# 04 · Event storming

Los eventos se nombran **en pasado** y en el lenguaje del negocio. Son los mismos nombres de la línea "Bitácora" de cada HU. El detalle de datos y consumidores está en [15](15-eventos-de-dominio.md).

## 1. Comunicaciones

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `NotificarHito(evento)` | Sistema (manejador de eventos) | `NotificacionCreada` (interno) | Encolar el envío; si el destinatario está conectado, empujarla a su centro de notificaciones |
| `EnviarNotificacion(id, canal)` | Sistema (segundo plano) | `NotificacionEnviada` / `NotificacionFallida` | Si falla sin correo válido, avisar al Coordinador del caso |
| `MarcarNotificacionLeida(id)` | Destinatario | `NotificacionLeida` | — |
| `AbrirPlazo` / `CumplirPlazo` / `AnularPlazo` | Sistema (manejadores) | `PlazoAbierto`, `PlazoCumplido`, `PlazoAnulado` (internos) | — |
| `EnviarRecordatoriosDelDia(fecha)` | Sistema (proceso diario) | `RecordatorioEnviado`, `RecordatorioAlComiteEnviado` | El de 24 horas al comité lleva copia al Coordinador |
| `AvisarAsignacionesAlComite(ciclo, asignaciones)` | Sistema | `NotificacionCreada` | Agrupar por evaluador: un solo aviso con cantidad y fecha límite |
| `ConfigurarPoliticaDeComunicacion(programa, …)` | Coordinador responsable / Dirección | `PoliticaDeComunicacionCambiada` | Aplica desde el día siguiente |
| `AbrirConsulta` | Postulante / Becario | `ConsultaAbierta` | Notificar al Coordinador responsable (o alterno) |
| `EscribirEnConsulta` | Solicitante | `MensajeDeConsultaEnviado`, `ConsultaReabierta` | Empujar el mensaje en tiempo real |
| `ResponderConsulta` | Coordinador / Adm. financiero (derivada) | `ConsultaRespondida` | Notificar al solicitante y empujar el mensaje en tiempo real |
| `DerivarConsulta` | Coordinador | `ConsultaDerivada` | Avisar al Administrador financiero |
| `CerrarConsulta` | Solicitante / Coordinador | `ConsultaCerrada` | — |
| *(proceso cada hora hábil)* | Sistema | `ConsultaSinRespuestaDetectada` | Resaltarla en la bandeja y notificar al Coordinador |
| *(reacción a `UsuarioDesactivado`, Área 7)* | Sistema | `PlazoAnulado` | Anular sus plazos de comité |

## 2. Reportería e Indicadores

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `OtorgarConsentimiento(beca, datos, testimonio?)` | Becario | `ConsentimientoOtorgado` | Confirmación al becario |
| `RetirarConsentimiento(beca)` | Becario | `ConsentimientoRetirado` | Confirmación al becario |
| `GenerarReporteDeImpacto(donante, programas, periodo)` | Dirección | `ReporteDeImpactoGenerado` | — |
| `EnviarReporteDeImpacto(reporte)` | Dirección | `ReporteDeImpactoEnviado` | Comunicaciones envía el correo con el PDF |
| `ProgramarReporteDeImpacto(donante, programas)` | Dirección | `ReporteDeImpactoProgramado` | Al recibir `PeriodoActualCambiado` (Área 7), generar el reporte en segundo plano |
| `ExportarConsolidadoInstitucional(filtros, formato)` | Dirección | `ReporteInstitucionalExportado` | Si fue en segundo plano, avisar que el archivo está listo |
| *(eventos de las Áreas 1–5)* | Sistema | — | Actualizar proyecciones (institucional, impacto por donante y la de indicadores del Área 7) |

## 3. Auditoría y Cumplimiento

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `IBitacora.Registrar(entrada)` | Cualquier caso de uso que decide (todas las áreas) | — (el propio registro) | — |
| `VerificarIntegridadDeBitacora()` | Sistema (diario) | `IntegridadDeBitacoraVerificada`, `IntegridadDeBitacoraComprometida` | Si está comprometida, alertar a Dirección |
| *(intento de editar o borrar un registro)* | Cualquiera | `IntentoDeAlteracionDeBitacora` | Alertar a Dirección |
| `ExportarBitacora(filtros, formato)` | Dirección / Coordinador | `BitacoraExportada` | — |
| `SolicitarExportacionParaAuditoria(filtros)` | Administrador financiero / Dirección | `ExportacionParaAuditoriaSolicitada` | Generar el paquete en segundo plano |
| `GenerarPaqueteDeAuditoria(id)` | Sistema (segundo plano) | `ExportacionParaAuditoriaGenerada`, `ExportacionParaAuditoriaSinDatos`, `DocumentoFaltanteEnExportacion` | Avisar al solicitante que el archivo está listo |

## 4. Dudas resueltas

| Duda | Resolución | Fuente |
|---|---|---|
| ¿Una falla de envío revierte el hecho que originó la notificación? | No; se reintenta en segundo plano. | RD-20 |
| ¿Qué pasa si el mismo evento llega dos veces? | No se crea otra notificación: clave única `(evento, destinatario, tipo)`. | HU-62 FA-5 |
| ¿Recordatorio y alerta son lo mismo? | No: el recordatorio es **antes** de vencer (Área 6); la alerta es **después** y pertenece a la HU de origen. | HU-63, HU-36, HU-46, HU-53 |
| ¿Se recuerda una tarea ya cumplida? | No. | RD-21 |
| ¿La bitácora se alimenta por eventos? | No: se escribe en la misma transacción de la decisión (núcleo compartido). Si falla, la decisión no se confirma. | HU-70 FA-1, D-A6-02 |
| ¿Quién puede cerrar una consulta? | El solicitante o el Coordinador. | HU-65 FA-2, HU-66 paso 6 |
| ¿El consentimiento es por persona o por beca? | Por beca. | HU-67 paso 4, D-A6-06 |
| ¿Un grupo de 2 becarios aparece en el reporte? | No: se suma en "Otras" (umbral 5, con supresión complementaria). | HU-68 FA-1, D-A6-07 |

Las dudas que las HU dejan abiertas están en [20](20-decisiones-y-supuestos.md).
