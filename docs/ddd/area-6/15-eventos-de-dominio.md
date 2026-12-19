# 15 · Eventos de dominio y de integración

Los eventos se nombran **en pasado** y en el lenguaje del negocio (Event Storming, Clase 08). Son los mismos nombres de la línea "Bitácora" de cada HU, para que bitácora, código y documentos hablen igual.

- **Evento de dominio:** ocurre dentro de un agregado; lo maneja el mismo contexto.
- **Evento de integración:** se publica para otros contextos (por *outbox*, después de confirmar la transacción). Es el **lenguaje publicado** del context map.

## 1. Sobre de los eventos de integración

Contrato común a todas las áreas (el Área 7 usa el mismo):

```json
{
  "eventoId": "8f8b…",               // único; clave de idempotencia de los consumidores
  "nombre": "OfertaDeBecaEmitida",
  "version": 1,
  "ocurridoEn": "2026-12-01T14:03:00-04:00",
  "actor": { "tipo": "Usuario", "usuarioId": "…", "rol": "Coordinador de programa" },
  "programaId": "…",                 // si aplica
  "personaId": "…",                  // persona afectada, si aplica
  "datos": { /* propios del evento; nunca datos socioeconómicos */ }
}
```

Reglas: los consumidores son **idempotentes** por `eventoId`; un cambio incompatible sube `version`; los datos nunca llevan ingreso ni composición familiar, números de cuenta completos ni secretos.

## 2. Eventos que publica el Área 6

| Evento | BC | Datos principales | Bitácora | Lo consumen |
|---|---|---|---|---|
| `NotificacionEnviada` | Comunicaciones | notificacionId, tipo, destinatario, canal | Técnico | — |
| `NotificacionFallida` | Comunicaciones | notificacionId, canal, intentos, error | Técnico | Comunicaciones (aviso al Coordinador si no hay correo) |
| `NotificacionLeida` | Comunicaciones | notificacionId | No | — |
| `RecordatorioEnviado` | Comunicaciones | plazoId, tipo de plazo, antelación, destinatario | Sí | — |
| `RecordatorioAlComiteEnviado` | Comunicaciones | evaluador, ciclo, pendientes, urgente (bool) | Sí | — |
| `PoliticaDeComunicacionCambiada` | Comunicaciones | programa, antelaciones, canales, tiempo sin respuesta | Sí | — |
| `ConsultaAbierta` | Comunicaciones | consultaId, expediente, programa, solicitante | Sí | Comunicaciones (aviso), Reportería (opcional) |
| `MensajeDeConsultaEnviado` | Comunicaciones | consultaId, mensajeId, autor | No (es contenido) | Tiempo real |
| `ConsultaReabierta` | Comunicaciones | consultaId | Sí | — |
| `ConsultaRespondida` | Comunicaciones | consultaId, quién respondió | Sí | Comunicaciones (aviso al solicitante) |
| `ConsultaDerivada` | Comunicaciones | consultaId, rol | Sí | Comunicaciones (aviso a finanzas) |
| `ConsultaCerrada` | Comunicaciones | consultaId, quién cerró | Sí | — |
| `ConsultaSinRespuestaDetectada` | Comunicaciones | consultaId, días hábiles | No | Comunicaciones (aviso) |
| `ConsentimientoOtorgado` | Reportería | becaId, becario, datos autorizados | Sí | Comunicaciones (confirmación) |
| `ConsentimientoRetirado` | Reportería | becaId, becario | Sí | Comunicaciones (confirmación) |
| `ReporteDeImpactoGenerado` | Reportería | reporteId, donante, programas, periodo, fecha de corte | Sí | — |
| `ReporteDeImpactoEnviado` | Reportería | reporteId, donante, correo, archivo | Sí | Comunicaciones (correo con PDF) |
| `ReporteDeImpactoProgramado` | Reportería | donante, programas | Sí | — |
| `ReporteInstitucionalExportado` | Reportería | usuario, filtros, formato | Sí | Comunicaciones (aviso si fue en segundo plano) |
| `IntentoDeAlteracionDeBitacora` | Auditoría | actor, registro objetivo, operación | Sí | Comunicaciones (alerta a Dirección) |
| `IntegridadDeBitacoraVerificada` | Auditoría | último registro verificado | No | — |
| `IntegridadDeBitacoraComprometida` | Auditoría | secuencia afectada, sello esperado y encontrado | Sí | Comunicaciones (alerta a Dirección) |
| `BitacoraExportada` | Auditoría | usuario, filtros, formato | Sí | — |
| `ExportacionParaAuditoriaSolicitada` | Auditoría | exportacionId, filtros, solicitante | Sí | — |
| `ExportacionParaAuditoriaGenerada` | Auditoría | exportacionId, filtros, faltantes, vence | Sí | Comunicaciones (archivo listo) |
| `ExportacionParaAuditoriaSinDatos` | Auditoría | exportacionId, filtros | Sí | Comunicaciones |
| `DocumentoFaltanteEnExportacion` | Auditoría | exportacionId, documento | Sí | Comunicaciones (aviso) |

## 3. Eventos que consume el Área 6 (de las Áreas 1–5)

Columnas: **Notif.** = genera notificación (catálogo de HU-62) · **Plazo** = abre (A), cumple (C) o anula (X) un plazo · **Rep.** = actualiza proyecciones de Reportería.

| Evento | Área | Notif. (destinatario · acción esperada) | Plazo | Rep. |
|---|---|---|---|---|
| `PostulacionIniciada` ⚠️ | 1 | — | A CierreDeCiclo | — |
| `PostulacionRecibida` | 1 | Postulante · ninguna, esperar cierre | C CierreDeCiclo | ✓ |
| `CicloDePostulacionCerrado` | 1 | Coordinador (resumen) | X CierreDeCiclo | — |
| `PostulacionEnVerificacion` | 1 | Postulante · atender rechazos antes de la fecha de subsanación | — | ✓ |
| `DocumentoRechazado` | 1 | Postulante · reemplazarlo antes de la fecha límite | A Subsanacion | — |
| `DocumentoReemplazado` | 1 | Coordinador · documento por revisar | C Subsanacion | — |
| `PostulacionNoElegible` | 1 | Postulante · ninguna (o consultar) | X Subsanacion | ✓ |
| `PostulacionEnEvaluacion` | 1 | Postulante · ninguna | — | ✓ |
| `ResultadoNoElegibleAnulado` | 1 | Postulante · nuevo estado y acción | A Subsanacion (si nueva fecha) | ✓ |
| `PostulacionRetirada` | 1 | Postulante (confirmación); Coordinador si estaba En verificación | X todos los de la postulación | ✓ |
| `EvaluadorAsignado` | 2 | Miembro del comité · evaluar (agrupado, HU-64) | A/+1 RevisionDelComite | — |
| `EvaluacionEnviada` | 2 | — | −1 RevisionDelComite | — |
| `EvaluacionAnulada` | 2 | — | −1 RevisionDelComite | — |
| `EvaluacionAdicionalSolicitada` | 2 | Miembro · evaluar antes de su fecha | A RevisionDelComite (fecha propia) | — |
| `EvaluacionAdicionalVencida` | 2 | Coordinador responsable · pedir otra evaluación adicional o confirmar el puntaje con justificación (HU-22 FA-4, RD-94) | — | — |
| `RankingConsolidado` | 2 | Coordinador responsable · resolver las discrepancias antes de emitir el ranking (solo si `Discrepancias` no está vacía; una alerta única con la lista, HU-21 CA-21.4, RD-88) | — | — |
| `ListaDeEsperaConformada` | 2 | Postulante · ninguna, puede ser llamado (posición y vigencia, HU-24 CA-24.6) | — | — |
| `PostulanteDeListaDeEsperaPropuesto` | 2 | Coordinador responsable · emitir carta de otorgamiento en Área 3 para esa postulación (HU-24 CA-24.3/CA-24.4, D-06) | — | — |
| `CupoReintegradoPorListaVacia` | 2 | Coordinador responsable · cupo y presupuesto reintegrados al programa por lista de espera vacía (HU-24 FA-1) | — | — |
| `PresupuestoLiberadoInsuficienteParaListaDeEspera` | 2 | Coordinador responsable · evaluar caso límite por monto liberado menor que primera en espera (HU-24 FA-2) | — | — |
| `ListaDeEsperaCerrada` | 2 | Coordinador responsable · resumen del cierre automático y cantidad de postulaciones rechazadas (HU-25) | — | — |
| `PostulacionRechazada` | 2, 3 | Postulante · resultado y motivo (`"Puntaje consolidado por debajo del puntaje mínimo de aprobación"` en HU-20 o `"No otorgada por falta de cupo o presupuesto"` en HU-25, CA-25.2) | — | ✓ |
| `OfertaDeBecaEmitida` | 3 | Postulante · aceptar o rechazar antes de la fecha | A RespuestaAOferta | ✓ (comprometido) |
| `OfertaDeBecaAceptada` / `OfertaDeBecaRechazada` | 3 | Postulante (confirmación), Coordinador | C RespuestaAOferta | — |
| `OfertaDeBecaExpirada` | 3 | Postulante, Coordinador | X RespuestaAOferta | ✓ |
| `PostulacionOtorgada` | 3 | — | — | ✓ |
| `CompromisoRequerido` / `CompromisoRechazado` | 3 | Becario · cargarlo antes de la fecha | A Compromiso | — |
| `CompromisoCargado` | 3 | Coordinador · revisar | C Compromiso | — |
| `CompromisoNoEntregadoATiempo` | 3 | Coordinador | — | ✓ (riesgo) |
| `BecaActivada` | 3 | Becario · registrar datos de pago | — | ✓ |
| `AporteRegistrado` / `AporteAjustado` | 3 | — | — | ✓ (gestionado) |
| `PresupuestoReservado` / `PresupuestoLiberado` | 3 | — | — | ✓ (comprometido) |
| `CalendarioDeDesembolsosProgramado` | 4 | Becario · ninguna | — | — |
| `BecarioDebeRegistrarDatosDePago` | 4 | Becario · registrar datos de pago (HU-42 FA-3) | — | — |
| `DesembolsoPagado` | 4 | Becario · ninguna | — | ✓ (desembolsado) |
| `DesembolsoFallido` / `DesembolsoDevuelto` | 4 | Becario · verificar datos de pago | — | ✓ |
| `DatosDePagoModificados` | 4 | Becario · avisar si no lo hizo él | — | — |
| `BecaSuspendida` | 4, 5 | Becario · lo que debe resolver para reanudar | X ReporteAcademico si es pausa | ✓ |
| `RevisionDeSuspensionVencida` | 4 | Coordinador por ID y Dirección por rol desde el aviso configurado · becario, programa, motivo, días suspendida y enlace | — | ✓ |
| `BecaReactivada` | 5 | Becario · reactivación y periodo vigente | — | ✓ |
| `DesembolsosReanudadosPorReactivacion` | 4 | Administrador financiero · lista de pagos reanudados con fechas, importes y monedas | — | ✓ |
| `BecaRevocada` | 5 | Becario con motivo, Dirección con causa y Administrador financiero con el aviso legal de cese de pagos | X todos de la beca | ✓ |
| `DesembolsoCancelado` | 4 | Trazabilidad individual. Las cancelaciones terminales se notifican agrupadas | — | — |
| `DesembolsosCanceladosPorFinDeBeca` | 4 | Administrador financiero recibe una lista por `eventoDeFinDeBecaId` si hubo cancelaciones | — | — |
| `PagoPosteriorAlCambioDeEstado` | 4 | Administrador financiero recibe una alerta de conciliación por `desembolsoId` con ambos instantes | — | — |
| `PeriodoDeReporteAbierto` ⚠️ | 5 | — | A ReporteAcademico | — |
| `ReporteAcademicoRecibido` / `ReporteAcademicoCertificadoPorUniversidad` | 5 | Becario (confirmación) | C ReporteAcademico | ✓ (promedio) |
| `ReporteAcademicoNoEntregado` | 5 | Becario, Coordinador | — | ✓ (riesgo) |
| `PermanenciaIncumplida` / `LlamadoDeAtencionRegistrado` | 5 | Becario · qué debe lograr | — | ✓ (riesgo) |
| `PermanenciaCumplida` | 5 | — | — | ✓ (sale de riesgo) |
| `VentanaDeRenovacionAbierta` ⚠️ | 5 | — | A VentanaDeRenovacion | — |
| `RenovacionSolicitada` | 5 | Becario (confirmación), Coordinador | C VentanaDeRenovacion | — |
| `RenovacionAprobada` / `RenovacionRechazada` | 5 | Becario · según el caso | — | ✓ |
| `BecaRenovada` | 5 | — | — | ✓ |
| `BecaConcluida` | 5 | Becario | X todos de la beca | ✓ |

**Del Área 7** se consumen: `UsuarioDesactivado` (anular plazos de comité y avisar), `CuentaBloqueada`, `ContrasenaRestablecida`, `VerificacionEnDosPasosFallida`, `UsuarioInternoCreado`, `PermisosDeUsuarioCambiados`, `AccesosDenegadosRepetidos`, `ConflictoDeInteresDeclarado`, `ResponsableReasignado`, `PeriodoSiguienteFaltante` (todos generan avisos) y `PeriodoActualCambiado` (dispara los reportes de impacto programados). Ver [`area-7/14-eventos-de-dominio.md`](../area-7/14-eventos-de-dominio.md).

Además, **todos** los eventos con decisión o cambio de estado de las Áreas 1–5 y 7 se escriben en la bitácora por el núcleo compartido (no por suscripción).

## 4. Eventos que faltan en las HU de otras áreas (pedir a sus dueños)

| Evento | Área | Para qué lo necesitamos | Alternativa si no se agrega |
|---|---|---|---|
| `PostulacionIniciada` (postulación en borrador, con ciclo y fecha de cierre) | 1 | Abrir el plazo "cierre del ciclo con postulación en preparación" (HU-63) | Consultar al Área 1 las postulaciones en borrador cada día (Cliente/Proveedor) |
| `PeriodoDeReporteAbierto` (beca, periodo, fecha límite del reporte) | 5 | Abrir el plazo del reporte académico (HU-63) | Derivarlo de `BecaActivada`/`BecaRenovada` + fecha límite configurada por programa |
| `VentanaDeRenovacionAbierta` (beca, cierre de la ventana) | 5 | Abrir el plazo de renovación (HU-63) | Consultar al Área 5 las becas con ventana abierta |
| Fecha límite en `DocumentoRechazado`, `OfertaDeBecaEmitida`, `CompromisoRequerido`, `EvaluadorAsignado` | 1, 2, 3 | Calcular la antelación de cada recordatorio | Ninguna: es imprescindible que el evento la lleve |
| `ProgramaId` y `PersonaId` en todos los eventos | 1–5 | Alcance de la bitácora y proyecciones por programa/persona | Ninguna |
| Universidad y carrera en eventos de postulación y beca | 1, 3 | Agrupar el consolidado institucional y el reporte de impacto (HU-69, HU-68) | Consultar el perfil (Área 1) al proyectar |

## 5. Garantías de entrega

- **Al menos una vez** desde el outbox; los consumidores deduplican por `eventoId` (I-N2 en Comunicaciones).
- **Orden por agregado de origen** (misma entidad), no global.
- Un consumidor que falla reintenta con espera creciente; tras N fallos va a una tabla de eventos fallidos visible para soporte.
- La bitácora **no** depende de esta entrega: se escribe en la transacción de origen.
