# 14 · Servicios, fábricas y repositorios

## Servicios de dominio

| Servicio | BC | Responsabilidad |
|---|---|---|
| `TraductorDeEventosANotificaciones` (ACL) | Comunicaciones | Con el `CatalogoDeNotificaciones`, convierte un evento de integración en una o más solicitudes de notificación (destinatarios, qué ocurrió, acción esperada, fecha límite, enlace) |
| `ResolutorDeDestinatarios` | Comunicaciones | Obtiene correo y nombre del destinatario; para "Coordinador del programa" consulta al Área 3 (responsable) y al Área 7 (responsable alterno si hay conflicto) |
| `ProgramadorDeRecordatorios` | Comunicaciones | Cada día: por cada `Plazo` Pendiente, con la `PoliticaDeComunicacion` de su programa, decide qué recordatorio corresponde (I-P1 a I-P4) |
| `DetectorDeConsultasSinRespuesta` | Comunicaciones | Cada hora hábil: consultas Abiertas por más del tiempo máximo (días hábiles) → `ConsultaSinRespuestaDetectada` |
| `CalendarioDeDiasHabiles` | Comunicaciones | Cuenta días hábiles (lunes a viernes, feriados configurables) |
| `PoliticaDeAnonimizacion` | Reportería | Aplica I-RI1 e I-RI3 sobre cualquier conjunto agregado (reporte de impacto, consolidado exportado, exportación para auditoría) |
| `SelladorDeBitacora` | Auditoría | Asigna `Secuencia` y calcula el `Hash` encadenado, con candado al insertar |
| `VerificadorDeIntegridad` | Auditoría | Recorre la cadena a diario y detecta alteraciones |
| `PoliticaDeEnmascaramiento` | Auditoría | Enmascara y excluye datos sensibles antes de guardar o exportar |

## Fábricas

| Fábrica | Qué garantiza |
|---|---|
| `Notificacion.Crear(...)` | Nace Pendiente con contenido completo (I-N1) y sin entrega de Correo si no hay correo válido (I-N4) |
| `Plazo.Abrir(...)` | Un solo plazo abierto por referencia y tipo: si existe, actualiza la fecha |
| `Consulta.Abrir(...)` | Nace Abierta con su primer mensaje y ligada a un expediente propio (verificado antes por el Área 7) |
| `ReporteDeImpacto.Generar(...)` | Nace con la anonimización aplicada y solo con los perfiles cuyo consentimiento aplica (I-RI1 a I-RI3) |
| `RegistroDeBitacora.Crear(...)` | Actor, acción conocida, justificación cuando se exige y datos enmascarados |
| `ExportacionParaAuditoria.Solicitar(...)` | Filtros válidos (periodo **o** rango de fechas) |

## Repositorios

| Interfaz | Esquema PostgreSQL |
|---|---|
| `INotificacionRepository`, `IPlazoRepository`, `IConsultaRepository`, `IPoliticaDeComunicacionRepository`, `IPlantillaRepository` | `comunicaciones` |
| `IConsentimientoRepository`, `IReporteDeImpactoRepository`, `IProgramacionRepository`, `IExportacionDeReporteRepository` | `reporteria` |
| `IProyeccionStore` | `reporteria_lectura` (o réplica de lectura) |
| `IRegistroDeBitacoraStore` | `auditoria.registro_bitacora`: el usuario de la aplicación solo tiene `INSERT` y `SELECT`; un disparador rechaza `UPDATE` y `DELETE` |
| `IExportacionRepository` | `auditoria` |

## Puertos de salida

| Puerto | Tipo | Implementación prevista | Lo usan |
|---|---|---|---|
| `ICanalDeCorreo` | ACL | Proveedor SMTP/API de correo | Comunicaciones |
| `ICanalSms` | ACL | Opcional por programa | Comunicaciones |
| `IEmisorEnTiempoReal` | Salida | WebSocket (SignalR): centro de notificaciones y consultas | Comunicaciones, Reportería |
| `IColaDeTrabajos` | Salida | Trabajos en segundo plano (Hangfire): envíos, lotes, exportaciones | Comunicaciones, Auditoría |
| `IAlmacenDeArchivos` | ACL | Firebase Storage (adjuntos, PDF de impacto, ZIP de auditoría, enlace temporal) | los tres |
| `IGeneradorDePdf` | Salida | Librería de PDF | Reportería |
| `IConsultaDeProgramas` | Cliente/Proveedor | Área 3: responsable del programa | Comunicaciones |
| `IConsultaDeDonantes` | Cliente/Proveedor | Área 3: donantes, programas que financia, correo del contacto | Reportería |
| `IConsultaFinanciera` | Cliente/Proveedor | Áreas 3 y 4: resumen financiero, desembolsos, aportes | Auditoría |
| `IConsultaDeDocumentos` | Cliente/Proveedor | Áreas 2, 3, 4: cartas, convenios, comprobantes, actas | Auditoría |
| `INotificador` | Interno | Comunicaciones (PDF al donante, archivo listo, alertas de integridad) | Reportería, Auditoría |
| `IServicioDeAutorizacion` | OHS | Área 7: propiedad del expediente, alcance, conflicto, responsable alterno | los tres |
| `IReloj` | Salida | Hora del servidor (para pruebas: reloj fijo) | los tres |
| `IBitacora` | Shared Kernel | Auditoría | los tres y todas las áreas |
