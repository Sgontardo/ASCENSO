# 09 · Eventos de dominio y de integración

Los eventos se nombran **en pasado** y en el lenguaje del negocio (Event Storming, Clase 08). Son los mismos nombres de la línea "Bitácora" de cada HU, para que bitácora, código y documentos hablen igual.

- **Evento de dominio:** ocurre dentro de un agregado; lo maneja el mismo contexto.
- **Evento de integración:** se publica para otros contextos (por *outbox*, después de confirmar la transacción). Es el **lenguaje publicado** del context map.

## 1. Sobre de los eventos de integración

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

## 2. Eventos que publican las Áreas 6 y 7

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
| `ReporteInstitucionalExportado` | Reportería | usuario, filtros, formato | Sí | Comunicaciones (aviso si fue en segundo plano) |
| `IndicadoresActualizados` | Reportería | indicadores cambiados | No (técnico) | Tiempo real (panel) |
| `IntentoDeAlteracionDeBitacora` | Auditoría | actor, registro objetivo, operación | Sí | Comunicaciones (alerta a Dirección) |
| `IntegridadDeBitacoraComprometida` | Auditoría | secuencia afectada, sello esperado y encontrado | Sí | Comunicaciones (alerta a Dirección) |
| `BitacoraExportada` | Auditoría | usuario, filtros, formato | Sí | — |
| `ExportacionParaAuditoriaGenerada` | Auditoría | exportacionId, filtros, faltantes, vence | Sí | Comunicaciones (archivo listo) |
| `ExportacionParaAuditoriaSinDatos` | Auditoría | exportacionId, filtros | Sí | Comunicaciones |
| `CuentaCreada` | Identidad | usuarioId, correo | Sí | Comunicaciones (enlace de verificación — lo envía el proveedor) |
| `CorreoVerificado` | Identidad | usuarioId | Sí | — |
| `CuentaBloqueada` | Identidad | usuarioId, hasta | Sí | Comunicaciones (aviso al titular) |
| `ContrasenaRestablecida` | Identidad | usuarioId | Sí | Comunicaciones (aviso) |
| `RolBecarioAsignado` | Identidad | usuarioId, personaId | Sí | — |
| `SesionIniciadaConDosPasos` | Identidad | usuarioId | Sí | — |
| `SegundoFactorConfigurado` | Identidad | usuarioId | Sí | — |
| `VerificacionEnDosPasosFallida` | Identidad | usuarioId, intentos, bloqueado | Sí | Comunicaciones (aviso si bloquea) |
| `UsuarioInternoCreado` | Identidad | usuarioId, tipo, alcance, externo | Sí | Comunicaciones (invitación) |
| `PermisosDeUsuarioCambiados` | Identidad | usuarioId, anterior, nuevo | Sí | Comunicaciones (aviso), caché de autorización |
| `UsuarioDesactivado` | Identidad | usuarioId, motivo | Sí | Evaluación (anular evaluaciones), Comunicaciones (anular plazos, aviso) |
| `UsuarioReactivado` | Identidad | usuarioId | Sí | — |
| `SegundoFactorRestablecido` | Identidad | usuarioId | Sí | — |
| `TipoDeUsuarioCreado` | Identidad | tipoId, nombre, permisos | Sí | — |
| `PermisosDeTipoCambiados` | Identidad | tipoId, anterior, nuevo | Sí | Caché de autorización |
| `TipoDeUsuarioEliminado` | Identidad | tipoId | Sí | — |
| `AccesoDenegado` | Identidad | usuarioId, operación, recurso | Sí (solo sensibles) | Detector de accesos repetidos |
| `AccesosDenegadosRepetidos` | Identidad | usuarioId, cantidad, ventana | Sí | Comunicaciones (alerta a Dirección) |
| `ConflictoDeInteresDeclarado` | Identidad | conflictoId, declarante, rol, postulante, causa | Sí | Evaluación (anular evaluación), Programas/Desembolsos/Seguimiento (bandejas), Comunicaciones (aviso a Dirección o Coordinador) |
| `ResponsableReasignado` | Identidad | postulante, programa, original, alterno | Sí | Comunicaciones (aviso al alterno) |
| `PeriodoAcademicoCreado` | Calendario | código, inicio, fin | Sí | — |
| `PeriodoAcademicoModificado` | Calendario | código, antes, después | Sí | — |
| `PeriodoAcademicoEliminado` | Calendario | código | Sí | — |
| `PeriodoActualCambiado` | Calendario | anterior, actual, actor | Sí | Todos (sin interrumpir trabajo en curso), Reportería (programación de reportes) |
| `PeriodoSiguienteFaltante` | Calendario | actual, fin | No | Comunicaciones (aviso a Dirección) |

## 3. Eventos que consumen las Áreas 6 y 7 (de las Áreas 1–5)

Columnas: **Notif.** = genera notificación (catálogo de HU-62) · **Plazo** = abre (A), cumple (C) o anula (X) un plazo · **Rep.** = actualiza proyecciones · **Acc.** = efecto en Identidad y Acceso.

| Evento | Área | Notif. (destinatario · acción esperada) | Plazo | Rep. | Acc. |
|---|---|---|---|---|---|
| `PostulacionIniciada` ⚠️ | 1 | — | A CierreDeCiclo | — | — |
| `PostulacionRecibida` | 1 | Postulante · ninguna, esperar cierre | C CierreDeCiclo | ✓ | — |
| `CicloDePostulacionCerrado` | 1 | Coordinador (resumen) | X CierreDeCiclo | — | — |
| `PostulacionEnVerificacion` | 1 | Postulante · atender rechazos antes de la fecha de subsanación | — | ✓ | — |
| `DocumentoRechazado` | 1 | Postulante · reemplazarlo antes de la fecha límite | A Subsanacion | — | — |
| `DocumentoReemplazado` | 1 | Coordinador · documento por revisar | C Subsanacion | — | — |
| `PostulacionNoElegible` | 1 | Postulante · ninguna (o consultar) | X Subsanacion | ✓ | — |
| `PostulacionEnEvaluacion` | 1 | Postulante · ninguna | — | ✓ | — |
| `ResultadoNoElegibleAnulado` | 1 | Postulante · nuevo estado y acción | A Subsanacion (si nueva fecha) | ✓ | — |
| `PostulacionRetirada` | 1 | Postulante (confirmación); Coordinador si estaba En verificación | X todos los de la postulación | ✓ | — |
| `EvaluadorAsignado` | 2 | Miembro del comité · evaluar (agrupado, HU-64) | A/+1 RevisionDelComite | — | — |
| `EvaluacionEnviada` | 2 | — | −1 RevisionDelComite | — | — |
| `EvaluacionAnulada` | 2 | — | −1 RevisionDelComite | — | — |
| `EvaluacionAdicionalSolicitada` | 2 | Miembro · evaluar antes de su fecha | A RevisionDelComite (fecha propia) | — | — |
| `ListaDeEsperaConformada` | 2 | Postulante · ninguna, puede ser llamado | — | — | — |
| `PostulacionRechazada` | 2, 3 | Postulante · ninguna | — | ✓ | — |
| `OfertaDeBecaEmitida` | 3 | Postulante · aceptar o rechazar antes de la fecha | A RespuestaAOferta | ✓ (comprometido) | — |
| `OfertaDeBecaAceptada` / `OfertaDeBecaRechazada` | 3 | Postulante (confirmación), Coordinador | C RespuestaAOferta | — | Aceptada → `AsignarRolBecario` |
| `OfertaDeBecaExpirada` | 3 | Postulante, Coordinador | X RespuestaAOferta | ✓ | — |
| `PostulacionOtorgada` | 3 | — | — | ✓ | — |
| `CompromisoRequerido` / `CompromisoRechazado` | 3 | Becario · cargarlo antes de la fecha | A Compromiso | — | — |
| `CompromisoCargado` | 3 | Coordinador · revisar | C Compromiso | — | — |
| `CompromisoNoEntregadoATiempo` | 3 | Coordinador | — | ✓ (riesgo) | — |
| `BecaActivada` | 3 | Becario · registrar datos de pago | — | ✓ | — |
| `AporteRegistrado` / `AporteAjustado` | 3 | — | — | ✓ (gestionado) | — |
| `PresupuestoReservado` / `PresupuestoLiberado` | 3 | — | — | ✓ (comprometido) | — |
| `CalendarioDeDesembolsosProgramado` | 4 | Becario · ninguna | — | — | — |
| `DesembolsoPagado` | 4 | Becario · ninguna | — | ✓ (desembolsado) | — |
| `DesembolsoFallido` / `DesembolsoDevuelto` | 4 | Becario · verificar datos de pago | — | ✓ | — |
| `DatosDePagoModificados` | 4 | Becario · avisar si no lo hizo él | — | — | — |
| `BecaSuspendida` | 4, 5 | Becario · lo que debe resolver para reanudar | X ReporteAcademico si es pausa | ✓ | — |
| `BecaReactivada` | 4 | Becario | — | ✓ | — |
| `BecaRevocada` | 4 | Becario, Administrador financiero, Dirección | X todos de la beca | ✓ | — |
| `PeriodoDeReporteAbierto` ⚠️ | 5 | — | A ReporteAcademico | — | — |
| `ReporteAcademicoRecibido` / `ReporteAcademicoCertificadoPorUniversidad` | 5 | Becario (confirmación) | C ReporteAcademico | ✓ (promedio) | — |
| `ReporteAcademicoNoEntregado` | 5 | Becario, Coordinador | — | ✓ (riesgo) | — |
| `PermanenciaIncumplida` / `LlamadoDeAtencionRegistrado` | 5 | Becario · qué debe lograr | — | ✓ (riesgo) | — |
| `PermanenciaCumplida` | 5 | — | — | ✓ (sale de riesgo) | — |
| `VentanaDeRenovacionAbierta` ⚠️ | 5 | — | A VentanaDeRenovacion | — | — |
| `RenovacionSolicitada` | 5 | Becario (confirmación), Coordinador | C VentanaDeRenovacion | — | — |
| `RenovacionAprobada` / `RenovacionRechazada` | 5 | Becario · según el caso | — | ✓ | — |
| `BecaRenovada` | 5 | — | — | ✓ | — |
| `BecaConcluida` | 5 | Becario | X todos de la beca | ✓ | — |

Además, **todos** los eventos con decisión o cambio de estado de las Áreas 1–5 se escriben en la bitácora por el núcleo compartido (no por suscripción).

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
