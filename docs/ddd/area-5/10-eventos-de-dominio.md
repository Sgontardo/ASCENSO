# 10 · Eventos de dominio

**Modo:** *Asinc.* = se publica después de guardar (outbox) y los otros servicios reaccionan de forma idempotente. *Sinc.* = se atiende dentro de este mismo servicio y su transacción. Entre áreas, todo es asíncrono.

## Sobre común de integración (`SobreDeEvento`)

Todos los microservicios implementados (`Evaluacion`, `Programas`, `Desembolsos`) envuelven los eventos de integración en el mismo sobre HTTP (acuerdo del Área 2):

```json
{
  "eventoId": "uuid",
  "tipo": "NombreDelEvento",
  "origen": "Ascenso.GestionDeBecas",
  "ocurridoEn": "2026-12-05T13:00:00+00:00",
  "correlacion": "id de correlación opcional",
  "contenido": { "...": "campos en camelCase, enums como texto, ids como uuid" }
}
```

## Ciclo de vida de la beca

> **Campos transversales:** en los eventos publicados por este servicio cuyo consumidor los requiera para auditoría, alcance, historial o proyecciones (`Area 3`, `Area 4`, `Area 6`, `Area 7`), incluir `becaId`, `becarioId`, `personaId`, `programaId`, `periodo` (código texto, ej. `"2026-1"`) y `periodoAcademicoId` (`Guid`) donde aplique.

| Evento | Publicado por | Reacción y payload mínimo | Modo |
|---|---|---|---|
| `BecaOtorgada` | `Beca` | Área 4 crea la réplica; Gestión de la Beca enlaza la oferta local. Datos: `becaId`, `ofertaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido`, `versionDeEstado`, `instante` | Asinc. |
| `BecaActivada` | `Beca` | Área 4 marca Activa y habilita programar; Gestión de la Beca actualiza historial (`Activa`); notifica al becario. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante` | Asinc. |
| `BecaSuspendida` | `Beca` | Área 4 detiene los desembolsos programados y registra la revisión de suspensión (HU-46); Gestión de la Beca actualiza historial (`Suspendida`); notifica a becario y finanzas. Datos: `becaId`, `suspensionId`, `becarioId`, `personaId`, `programaId`, `tipo`, `motivo`, `accionEsperada`, `fechaDeRevision` (`null` si indefinida), `revisionIndefinida` (bool), `versionDeEstado`, `instante` | Asinc. |
| `FechaDeRevisionModificada` | `Beca` (comando local de HU-46) | Desembolsos recibe la fecha actualizada. La política de alertas queda en D11. Datos: `becaId`, `suspensionId`, `programaId`, `nuevaFecha`, `versionDeEstado`, `instante` | Asinc. |
| `BecaReactivada` | `Beca` (comando local de HU-47) | Área 4 reanuda los desembolsos detenidos y resuelve la revisión; Gestión de la Beca actualiza historial (`Activa`); notifica. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoVigente`, `periodoAcademicoId`, `versionDeEstado`, `instante` | Asinc. |
| `BecaRevocada` | `Beca` | Área 4 cancela pendientes y resuelve la revisión; Área 3 libera presupuesto y cupo; Área 2 propone al siguiente de la lista de espera; notifica a becario, finanzas y Dirección. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `causa`, `motivo`, `versionDeEstado`, `instante` | Asinc. |
| `BecaConcluida` | `Beca` | Área 4 cancela pendientes; Programas libera presupuesto y cupo (D12); Gestión de la Beca actualiza historial; notifica. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`, `causa`, `motivo`, `versionDeEstado`, `versionFinancieraAnterior`, `instante` | Asinc. |
| `PausaSolicitada` / `SolicitudDePausaRetirada` | `Beca` | Notifica al coordinador (urgente si el inicio es en menos de 3 días). Incluye `becaId`, `solicitudId`, `becarioId`, `personaId`, `programaId` | Asinc. |
| `PausaAprobada` / `PausaRechazada` | `Beca` | `AplicarPausa` en la fecha de inicio → `BecaSuspendida` de tipo pausa | Sinc. |

## Renovación

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `RenovacionSolicitada` | `Beca` | Registra la solicitud y permite notificar al Coordinador. La reserva se solicita por HTTP con `origenId = renovacionId` (D6). Incluye `becaId`, `renovacionId`, `becarioId`, `personaId`, `programaId`, `periodo` (`periodoSiguiente`), `periodoAcademicoId`, `montoSolicitado` | Asinc. |
| `RenovacionAprobada` / `BecaRenovada` | `Beca` | `BecaRenovada` habilita programar los pagos del nuevo periodo en Área 4 (`becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante`); notifica a becario y finanzas | Asinc. |
| `RenovacionRechazada` | `Beca` | Registra el rechazo y permite notificar el motivo. La liberación se coordina según D6 (`becaId`, `renovacionId`, `becarioId`, `personaId`, `programaId`, `motivo`) | Asinc. |
| `RenovacionNoSolicitada` | Proceso (HU-58) | Marca la beca; notifica a becario y coordinador | Asinc. |
| `SolicitudTardiaAutorizada` | `Beca` | Retira la marca "sin solicitud" | Sinc. |

## Seguimiento académico

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `ReporteAcademicoRecibido` / `ReporteAcademicoTardio` | `SeguimientoAcademico` | Dispara `EvaluadorDePermanencia`; Gestión de la Beca proyecta historial por `becaId` y `periodoAcademicoId`; alerta si es tardío | Sinc. + Asinc. |
| `ReporteAcademicoCertificadoPorUniversidad` | `SeguimientoAcademico` | Notifica al becario; dispara la evaluación (o espera condiciones propias, **[CONFIRMAR D9]**); Gestión de la Beca proyecta historial (`becaId`, `periodoAcademicoId`) | Sinc. + Asinc. |
| `DiscrepanciaDeReporteDetectada` | `SeguimientoAcademico` | Alerta al coordinador | Asinc. |
| `ConsultaAUniversidadFallida` | Infraestructura (ACL) | Reintento (3, configurable); alerta a coordinador y Dirección | Asinc. |
| `ReporteAcademicoNoEntregado` | Proceso (HU-53) | Alerta a becario y coordinador; Gestión de la Beca proyecta historial (`becaId`, `periodoAcademicoId`); desde la tercera, propone consecuencia | Asinc. |
| `PermanenciaCumplida` | `SeguimientoAcademico` | Informa al becario (`becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`) | Asinc. |
| `PermanenciaIncumplida` | `SeguimientoAcademico` | Llamado automático o propuesta al coordinador (`becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`) | Sinc. + Asinc. |
| `LlamadoDeAtencionRegistrado` | `SeguimientoAcademico` | Notifica la condición incumplida y el objetivo del próximo periodo | Asinc. |
| `ConsecuenciaConfirmada` / `Ajustada` / `Descartada` | `SeguimientoAcademico` | Confirmada → ejecuta `Beca.Suspender` o `Beca.Revocar` en la misma unidad de trabajo | Sinc. |

Del servicio de OTP: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Consumidos

| Evento | De | Acción aquí |
|---|---|---|
| `RankingEmitido` | Evaluación | Proyectar postulaciones seleccionadas para el otorgamiento |
| `PeriodoDeReporteAbierto` [#20] | Área 3 o 7 **[CONFIRMAR D2]** | `SeguimientoAcademico.Abrir` por beca |
| `VentanaDeRenovacionAbierta` [#20] | Área 3 o 7 **[CONFIRMAR D2]** | Guardar la ventana del programa y periodo |

## Otorgamiento y compatibilidad

| Hecho | Origen objetivo | Uso |
|---|---|---|
| `OfertaEmitida` | Oferta de Beca | Evaluación actualiza lista de espera y Postulaciones recibe el resultado. Conservar correlación por oferta, programa, ciclo y postulación |
| `OfertaAceptada` | Oferta de Beca | Coordina internamente `Beca.Otorgar` con `ofertaId`, `becaId` y datos de la oferta. Verificar suscripciones externas durante la conmutación |
| `OfertaRechazada`, `OfertaExpirada` | Oferta de Beca | Programas libera la reserva y Evaluación actualiza la lista de espera según su vigencia |
| `CompromisoRequerido`, `CompromisoCargado`, `CompromisoRechazado`, `CompromisoNoEntregadoATiempo` | Compromiso del Becario | Hitos locales, bitácora y avisos según el caso |
| `CompromisoAprobado` | Compromiso del Becario | Coordina internamente `Beca.Activar` por `becaId`. Verificar consumidores externos durante la conmutación |
| `BecarioHabilitado` | Becario | Registra el alta. La asignación de rol se coordina con Identidad |

El contrato público de los eventos trasladados se coteja con el traductor y consumidores actuales antes de cambiar el productor. La aplicación registra los resultados HTTP de reserva en la renovación y su bitácora. Los eventos presupuestarios existentes de Programas pueden seguir atendiendo a sus otros consumidores. Comunicaciones recibe los hechos que disparan avisos y Reportería consolida las proyecciones y la auditoría.

## Reglas

- Los eventos llevan **ids y datos mínimos**, nunca entidades.
- Todo evento se registra en la bitácora con `ContextoDeDecision` (RN-03); es la fuente de la línea de tiempo (HU-61).
- Los consumidores son idempotentes (ver [12](12-consistencia-y-concurrencia.md)).

### HU-58 · Contratos de salida

`RenovacionNoSolicitada` identifica becaId, becarioId, personaId, programaId, periodoAcademicoId, periodo e instante. `SolicitudTardiaAutorizada` contiene becaId, plazo, justificacion e instante. Los tres eventos de HU-58 generan RegistroDeBitacora con registroId igual a eventoId. En BecaConcluida la causa viaja como texto y versionFinancieraAnterior identifica el predecesor financiero efectivo. Los avisos operativos de Cierre, Gracia y Suspendida se detallan en [las decisiones de HU-58](15-decisiones-y-supuestos.md).

### HU-59 · Solicitudes de pausa

`PausaSolicitada` y `SolicitudDePausaRetirada` llevan solicitudId, becaId, becarioId, personaId, programaId, coordinadorId e instante. La primera añade inicio, fin y urgente. El sobre usa solicitudId como correlación. El motivo privado, el justificante y su referencia se excluyen de ambos eventos y de RegistroDeBitacora. La solicitud y el retiro conservan las versiones de estado y financiera.
