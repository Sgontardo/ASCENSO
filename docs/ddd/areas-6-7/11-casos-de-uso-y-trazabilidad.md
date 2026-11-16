# 11 · Casos de uso y trazabilidad

Cadena completa: **RF del PRD → HU del equipo → caso de uso (comando) → agregado / bounded context → capability de OpenSpec → requisitos**. Si una fila no tiene requisito, falta algo; si un requisito no tiene fila, sobra algo.

Ruta de los specs: `openspec/changes/areas-6-7-comunicaciones-y-administracion/specs/<capability>/spec.md`

## 1. Área 6 — Comunicaciones, Reportería y Cumplimiento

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

## 2. Área 7 — Administración General

| RF | HU | Casos de uso (comandos / consultas) | Agregado · BC | Capability | Requisitos |
|---|---|---|---|---|---|
| RF-37 (+RF-01) | HU-73 | `CrearCuentaDePostulante`, `VerificarCorreo`, `RestablecerContrasena`, `AsignarRolBecario` | `Usuario` · Identidad y Acceso | `cuentas-y-autenticacion` | Crear cuenta de postulante; Correo ya registrado; Verificación del correo; Bloqueo por intentos fallidos; Recuperar la contraseña; Una sola cuenta para postulante y becario |
| Restricción 2FA, RF-37 | HU-74 | `CompletarSegundoFactor`, `ConfigurarSegundoFactor` | `Usuario` · Identidad y Acceso (+ proveedor) | `cuentas-y-autenticacion` | Segundo factor obligatorio para el personal; Sesión sin segundo factor no opera; Configuración del segundo factor en el primer ingreso; Bloqueo por códigos inválidos |
| RF-37 | HU-75 | `CrearUsuarioInterno`, `CambiarTipoYAlcance`, `DesactivarUsuario`, `ReactivarUsuario`, `RestablecerSegundoFactor` | `Usuario` · Identidad y Acceso | `usuarios-internos` | Alta de usuario interno; Correo de postulante o becario; Evaluador externo con alcance limitado; Sin permisos incompatibles al asignar tipo; Cambio de tipo o alcance inmediato; Desactivar sin borrar; Desactivar a un evaluador con pendientes; Siempre una Dirección activa; Restablecer el segundo factor; Reactivar un usuario |
| RF-37 | HU-76 | `CrearTipoDeUsuario`, `CambiarPermisosDeTipo`, `EliminarTipoDeUsuario` | `TipoDeUsuario`, `CatalogoDeIncompatibilidades` · Identidad y Acceso | `tipos-de-usuario` | Catálogo de tipos de usuario; Permisos incompatibles; Cambio de permisos con confirmación; Aplicación inmediata a los usuarios del tipo; Tipo en uso; Permisos protegidos de la Dirección; Segundo factor en todo tipo interno; Roles externos fijos |
| RF-37 | HU-77 | `Autorizar` (servicio abierto usado por todos) | `ServicioDeAutorizacion` · Identidad y Acceso | `control-de-acceso` | Verificación en el servidor en cada operación; Solo datos propios para postulantes y becarios; Respuesta uniforme al denegar; Datos socioeconómicos protegidos; Puntuaciones de otros evaluadores; Finanzas no modifica rúbricas; Conflicto de interés como fuera de alcance; Alerta por intentos repetidos |
| RF-38 | HU-78 | `CrearPeriodoAcademico`, `EditarPeriodoAcademico`, `EliminarPeriodoAcademico`, `ActivarPeriodoAnticipadamente`, `CambiarPeriodoSegunFecha`, `VerificarPeriodoSiguiente` | `CalendarioAcademico` · Calendario | `calendario-academico` | Crear un periodo académico; Un único periodo actual; Cambio anticipado; Sin interrumpir el trabajo en curso; Periodos anteriores consultables; Editar fechas; Eliminar un periodo; Aviso de periodo siguiente faltante; Primer periodo del calendario |
| RF-39 | HU-79 (+HU-17) | `DeclararConflictoDeInteres`, `AsignarResponsableAlterno` | `ConflictoDeInteres`, `ResponsableAlterno` · Identidad y Acceso | `conflictos-de-interes` | Declarar un conflicto; Exclusión de decisiones; Reasignación del responsable; Declaración de la Dirección; Decisiones en curso al declarar; Declaración irreversible y permanente; Sin declaraciones duplicadas; Registro único compartido con el comité |
| RF-40 | HU-80 | `ConsultarPanelDeIndicadores`, `VerDetalleDeIndicador` | `ProyeccionDeIndicadores` · Reportería | `panel-de-indicadores` | Cuatro indicadores clave; Postulantes activos por ciclo; Tasa de aprobación; Presupuesto ejecutado versus disponible; Becarios en riesgo; Actualización en tiempo real; Aislamiento de las operaciones; Reconexión; Filtros y detalle; Acceso al panel |

## 3. Cobertura de criterios de aceptación

Todos los criterios de aceptación de las HU-62 a HU-80 tienen al menos un escenario en los specs. Ejemplos de correspondencia:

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
| CA-74.4 | `cuentas-y-autenticacion` › Sesión sin segundo factor no opera › Llamada directa al servidor |
| CA-75.7 | `usuarios-internos` › Siempre una Dirección activa › Último usuario de Dirección |
| CA-76.2 | `tipos-de-usuario` › Permisos incompatibles › Evaluar y emitir ranking |
| CA-77.4 | `control-de-acceso` › Respuesta uniforme al denegar › Inexistente y fuera de alcance |
| CA-78.4 | `calendario-academico` › Sin interrumpir el trabajo en curso › Renovación pendiente |
| CA-79.5 | `conflictos-de-interes` › Declaración irreversible y permanente › Ciclo siguiente |
| CA-80.3 | `panel-de-indicadores` › Tasa de aprobación › Cuatro de diez |

## 4. Totales

| Elemento | Cantidad |
|---|---|
| RF cubiertos | 12 (RF-29 a RF-40) |
| HU cubiertas | 19 (HU-62 a HU-80) |
| Bounded contexts | 5 |
| Capabilities de OpenSpec | 15 |
| Requisitos | 133 |
| Escenarios GIVEN/WHEN/THEN | 182 |
