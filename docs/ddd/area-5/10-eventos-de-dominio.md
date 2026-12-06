# 10 · Eventos de dominio

**Modo:** *Asinc.* = se publica después de guardar (outbox) y los otros servicios reaccionan de forma idempotente. *Sinc.* = se atiende dentro de este mismo servicio y su transacción. Entre áreas, todo es asíncrono.

## Sobre común de integración (`SobreDeEvento`)

Todos los microservicios implementados (`Evaluacion`, `Programas`, `Desembolsos`) envuelven los eventos de integración en el mismo sobre HTTP (acuerdo del Área 2):

```json
{
  "eventoId": "uuid",
  "tipo": "NombreDelEvento",
  "origen": "Ascenso.Seguimiento",
  "ocurridoEn": "2026-12-05T13:00:00+00:00",
  "correlacion": "id de correlación opcional",
  "contenido": { "...": "campos en camelCase, enums como texto, ids como uuid" }
}
```

## Ciclo de vida de la beca

> **Campos transversales:** en los eventos publicados por este servicio cuyo consumidor los requiera para auditoría, alcance, historial o proyecciones (`Area 3`, `Area 4`, `Area 6`, `Area 7`), incluir `becaId`, `becarioId`, `personaId`, `programaId`, `periodo` (código texto, ej. `"2026-1"`) y `periodoAcademicoId` (`Guid`) donde aplique.

| Evento | Publicado por | Reacción y payload mínimo | Modo |
|---|---|---|---|
| `BecaOtorgada` | `Beca` | Área 4 crea la réplica; Área 3 marca la oferta como convertida. Datos: `becaId`, `ofertaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido`, `versionDeEstado`, `instante` | Asinc. |
| `BecaActivada` | `Beca` | Área 4 marca Activa y habilita programar; Área 3 actualiza historial (`Activa`); notifica al becario. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante` | Asinc. |
| `BecaSuspendida` | `Beca` | Área 4 detiene los desembolsos programados y registra la revisión de suspensión (HU-46); Área 3 actualiza historial (`Suspendida`); notifica a becario y finanzas. Datos: `becaId`, `suspensionId`, `becarioId`, `personaId`, `programaId`, `tipo`, `motivo`, `accionEsperada`, `fechaDeRevision` (`null` si indefinida), `revisionIndefinida` (bool), `versionDeEstado`, `instante` | Asinc. |
| `FechaDeRevisionModificada` | `Beca` (expuesto para HU-46 / Área 4) | Área 4 actualiza la fecha de revisión de la alerta (HU-46). Datos: `becaId`, `suspensionId`, `programaId`, `nuevaFecha`, `versionDeEstado`, `instante` | Asinc. |
| `BecaReactivada` | `Beca` (expuesto para HU-47 / Área 4) | Área 4 reanuda los desembolsos detenidos y resuelve la revisión; Área 3 actualiza historial (`Activa`); notifica. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoVigente`, `periodoAcademicoId`, `versionDeEstado`, `instante` | Asinc. |
| `BecaRevocada` | `Beca` | Área 4 cancela pendientes y resuelve la revisión; Área 3 libera presupuesto y cupo; Área 2 propone al siguiente de la lista de espera; notifica a becario, finanzas y Dirección. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `causa`, `motivo`, `versionDeEstado`, `instante` | Asinc. |
| `BecaConcluida` | `Beca` | Área 4 cancela pendientes; Área 3 libera presupuesto/cupo y actualiza historial; notifica. Datos: `becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`, `causa`, `motivo`, `versionDeEstado`, `instante` | Asinc. |
| `PausaSolicitada` / `SolicitudDePausaRetirada` | `Beca` | Notifica al coordinador (urgente si el inicio es en menos de 3 días). Incluye `becaId`, `solicitudId`, `becarioId`, `personaId`, `programaId` | Asinc. |
| `PausaAprobada` / `PausaRechazada` | `Beca` | `AplicarPausa` en la fecha de inicio → `BecaSuspendida` de tipo pausa | Sinc. |

## Renovación

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `RenovacionSolicitada` | `Beca` | El Área 3 reserva y responde (o se acuerda llamada HTTP a `/api/programas/{id}/reservas` con `origenId = renovacionId`, ver D6); notifica al Coordinador. Incluye `becaId`, `renovacionId`, `becarioId`, `personaId`, `programaId`, `periodo` (`periodoSiguiente`), `periodoAcademicoId`, `montoSolicitado` | Asinc. |
| `RenovacionAprobada` / `BecaRenovada` | `Beca` | `BecaRenovada` habilita programar los pagos del nuevo periodo en Área 4 (`becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante`); notifica a becario y finanzas | Asinc. |
| `RenovacionRechazada` | `Beca` | El Área 3 libera la reserva (evento o HTTP); notifica el motivo (`becaId`, `renovacionId`, `becarioId`, `personaId`, `programaId`, `motivo`) | Asinc. |
| `RenovacionNoSolicitada` | Proceso (HU-58) | Marca la beca; notifica a becario y coordinador | Asinc. |
| `SolicitudTardiaAutorizada` | `Beca` | Retira la marca "sin solicitud" | Sinc. |

## Seguimiento académico

| Evento | Publicado por | Reacción | Modo |
|---|---|---|---|
| `ReporteAcademicoRecibido` / `ReporteAcademicoTardio` | `SeguimientoAcademico` | Dispara `EvaluadorDePermanencia`; Área 3 proyecta historial por `becaId` y `periodoAcademicoId`; alerta si es tardío | Sinc. + Asinc. |
| `ReporteAcademicoCertificadoPorUniversidad` | `SeguimientoAcademico` | Notifica al becario; dispara la evaluación (o espera condiciones propias, **[CONFIRMAR D9]**); Área 3 proyecta historial (`becaId`, `periodoAcademicoId`) | Sinc. + Asinc. |
| `DiscrepanciaDeReporteDetectada` | `SeguimientoAcademico` | Alerta al coordinador | Asinc. |
| `ConsultaAUniversidadFallida` | Infraestructura (ACL) | Reintento (3, configurable); alerta a coordinador y Dirección | Asinc. |
| `ReporteAcademicoNoEntregado` | Proceso (HU-53) | Alerta a becario y coordinador; Área 3 proyecta historial (`becaId`, `periodoAcademicoId`); desde la tercera, propone consecuencia | Asinc. |
| `PermanenciaCumplida` | `SeguimientoAcademico` | Informa al becario (`becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`) | Asinc. |
| `PermanenciaIncumplida` | `SeguimientoAcademico` | Llamado automático o propuesta al coordinador (`becaId`, `becarioId`, `personaId`, `programaId`, `periodo`, `periodoAcademicoId`) | Sinc. + Asinc. |
| `LlamadoDeAtencionRegistrado` | `SeguimientoAcademico` | Notifica la condición incumplida y el objetivo del próximo periodo | Asinc. |
| `ConsecuenciaConfirmada` / `Ajustada` / `Descartada` | `SeguimientoAcademico` | Confirmada → ejecuta `Beca.Suspender` o `Beca.Revocar` en la misma unidad de trabajo | Sinc. |

Del servicio de OTP: `CodigoDeVerificacionEnviado`, `VerificacionFallida`.

## Consumidos

| Evento | De | Acción aquí |
|---|---|---|
| `OfertaEmitida` **[CONFIRMAR D1]** | Área 3 | Proyección auxiliar por `ofertaId` para conservar `universidadId` (y `carreraId`) que `OfertaAceptada` no incluye |
| `OfertaAceptada` | Área 3 | `Beca.Otorgar` (idempotente por `ofertaId`/`becaId`); si `!exigeCompromiso`, `Activar` en el mismo manejador. Si falta resolver `universidadId` o periodo, reintenta sin marcar procesado |
| `CompromisoAprobado` | Área 3 | `Beca.Activar` usando `becaId`; si llega antes que `OfertaAceptada`, se reintenta sin marcar procesado hasta que exista la beca |
| `PresupuestoReservado` | Área 3 | `Beca.RegistrarResultadoDeReserva` (`Reservado`) emparejando `origen = "Renovacion"` y `origenId = renovacionId` |
| `ReservaDePresupuestoRechazada` | Área 3 | `Beca.RegistrarResultadoDeReserva` (`SinReserva`) y advertencia al Coordinador |
| `PeriodoDeReporteAbierto` [#20] | Área 3 o 7 **[CONFIRMAR D2]** | `SeguimientoAcademico.Abrir` por beca |
| `VentanaDeRenovacionAbierta` [#20] | Área 3 o 7 **[CONFIRMAR D2]** | Guardar la ventana del programa y periodo |

**Payloads reales verificados en `Ascenso.Programas` (y contratos por confirmar):**
- `OfertaEmitida` (Área 3, real): `ofertaId`, `programaId`, `cicloId`, `postulacionId`, `postulanteId`, `universidadId`, `carreraId`, `periodoAcademicoId`, `montoPorPeriodo`, `duracionEnPeriodos`, `exigeCompromiso`, `fechaLimiteDeRespuesta`, `carta`, `origen`.
- `OfertaAceptada` (Área 3, real): `ofertaId`, `programaId`, `cicloId`, `postulacionId`, `postulanteId`, `becaId`, `becarioId`, `periodoAcademicoId` (`Guid`), `montoPorPeriodo`, `duracionEnPeriodos`, `condiciones`, `exigeCompromiso`. (**No** trae `universidadId` ni el código string del periodo.)
- `CompromisoAprobado` (Área 3, real): `compromisoId`, `becaId`, `becarioId`, `programaId`, `coordinadorId`. (**No** trae `ofertaId`.)
- `PresupuestoReservado` (Área 3, real): `programaId`, `reservaId`, `origen`, `origenId`, `periodoAcademicoId`, `monto`, `disponible`, `cupoDisponible`.
- `ReservaDePresupuestoRechazada` (Área 3, real): `programaId`, `origen`, `origenId`, `montoSolicitado`, `disponible`, `cupoDisponible`, `motivo`.

## Reglas

- Los eventos llevan **ids y datos mínimos**, nunca entidades.
- Todo evento se registra en la bitácora con `ContextoDeDecision` (RN-03); es la fuente de la línea de tiempo (HU-61).
- Los consumidores son idempotentes (ver [12](12-consistencia-y-concurrencia.md)).