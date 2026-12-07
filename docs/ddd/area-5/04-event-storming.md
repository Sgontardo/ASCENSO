# 04 · Event storming

## Comandos, eventos y políticas

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| Emitir oferta | Coordinador | `OfertaEmitida` | Reserva por HTTP, guarda carta y oferta, publica tras confirmar |
| Aceptar oferta | Postulante | `OfertaAceptada`, `BecaOtorgada` | Revalida doble beneficio, habilita al becario, coordina la vinculación de la reserva y otorga localmente |
| Rechazar o expirar oferta | Postulante o sistema | `OfertaRechazada`, `OfertaExpirada` | Programas libera recursos y Evaluación actualiza la lista de espera |
| Cargar compromiso | Becario | `CompromisoCargado` | Conserva la versión para revisión |
| Revisar compromiso | Coordinador | `CompromisoAprobado` o `CompromisoRechazado` | Al aprobar inicia la activación local. Al rechazar registra el motivo |
| Activar beca | Sistema | `BecaActivada` | Activa al aprobar el compromiso o inmediatamente al aceptar si el programa lo define como opcional. La coordinación es idempotente |
| `SuspenderBeca` *(expuesto; ejecutado en Gestión de la Beca, HU-45)* | Coordinador | `BecaSuspendida` | Detiene los desembolsos (Área 4); notifica a becario y finanzas (asíncrono). |
| `PosponerRevisionDeSuspension` *(expuesto; ejecutado en Gestión de la Beca, HU-46)* | Coordinador | `FechaDeRevisionModificada` | Desembolsos recibe la fecha actualizada. Acordar la política de alertas en D11. |
| `ReactivarBeca` *(expuesto; ejecutado en Gestión de la Beca, HU-47)* | Coordinador | `BecaReactivada` | Reanuda los desembolsos detenidos (asíncrono). |
| `RevocarBeca` *(expuesto; ejecutado en Gestión de la Beca, HU-48)* | Coordinador (con OTP) | `BecaRevocada` | El Área 4 cancela los pendientes y el Área 3 libera presupuesto y cupo, ambos al recibir `BecaRevocada` (asíncrono); el Área 2 propone al siguiente de la lista de espera. |
| `SolicitarRenovacion` | Becario | `RenovacionSolicitada` | Conserva la solicitud aunque falte monto o presupuesto. Se propone iniciar aquí el intento HTTP y registrar su resultado (D6) |
| `AprobarRenovacion` | Coordinador | `RenovacionAprobada`, `BecaRenovada` | Habilita programar los pagos del nuevo periodo. |
| `RechazarRenovacion` | Coordinador | `RenovacionRechazada` | Registra la obligación de liberar la reserva y notifica el rechazo. El mecanismo de liberación queda en D6. |
| *(reacción a `VentanaDeRenovacionAbierta`)* [#20] | Sistema | — | Guarda la ventana de renovación del programa y periodo. |
| *(proceso al cierre de la ventana)* | Sistema | `RenovacionNoSolicitada` | Marca la beca y avisa. |
| *(proceso al fin del periodo)* | Sistema | `BecaConcluida` | El Área 4 cancela pendientes y el Área 3 libera presupuesto y cupo (asíncrono). |
| `AutorizarSolicitudTardia` | Coordinador | `SolicitudTardiaAutorizada` | Retira la marca "sin solicitud". |
| `SolicitarPausa` / `RetirarSolicitudDePausa` | Becario | `PausaSolicitada` / `SolicitudDePausaRetirada` | Notifica al coordinador. |
| `AprobarPausa` / `RechazarPausa` | Coordinador | `PausaAprobada` / `PausaRechazada` | En la fecha de inicio, suspende la beca con tipo pausa. |
| *(reacción a `PeriodoDeReporteAbierto`)* [#20] | Sistema | — | Abre el `SeguimientoAcademico` de cada beca que cubre el periodo. |
| `EntregarReporteAcademico` | Becario | `ReporteAcademicoRecibido` (y `ReporteAcademicoTardio`) | Dispara la evaluación de permanencia. |
| *(proceso al terminar el periodo)* | Sistema | `ReporteAcademicoCertificadoPorUniversidad`, `DiscrepanciaDeReporteDetectada` | Notifica al becario; evalúa; alerta si hay discrepancia. |
| *(proceso al vencer la fecha límite)* | Sistema | `ReporteAcademicoNoEntregado` | Alerta a becario y coordinador. |
| `EvaluarPermanencia` | Sistema | `PermanenciaCumplida` / `PermanenciaIncumplida` / `LlamadoDeAtencionRegistrado` | Aplica el llamado solo; propone suspensión o revocación. |
| `ConfirmarConsecuencia` / `AjustarConsecuencia` / `DescartarConsecuencia` | Coordinador | `ConsecuenciaConfirmada` / `Ajustada` / `Descartada` | Confirmada → ejecuta `Beca.Suspender` o `Beca.Revocar` internamente en la misma unidad de trabajo (HU-55). |

## Dudas resueltas

| Duda | Resolución | Fuente |
|---|---|---|
| ¿Qué es un "estado activo"? | Todo estado no final: `Otorgada`, `Activa`, `Suspendida`, `Renovada`. Por eso una beca `Otorgada` puede revocarse. | RD-15 |
| ¿Qué significa `Renovada`? | Estado activo de un periodo renovado; recibe desembolsos y admite `Renovada → Suspendida`, `→ Concluida`, `→ Renovada`. | RD-16 |
| ¿A qué estado vuelve una beca `Renovada` que se suspende? | A `Activa` (el PRD solo permite `Suspendida → Activa`); el historial conserva que fue renovada. | RD-16 |
| ¿Cuándo se renueva? | Mientras los periodos cubiertos sean menos que la duración del programa. | RD-18 |
| ¿Qué reporte vale si hay dos? | El de la universidad; el del becario se conserva y el caso se marca para el coordinador. | RD-17 |
| ¿Quién aplica la consecuencia? | El sistema aplica solo el llamado; la suspensión y la revocación las confirma el coordinador. | RD-19 |
| ¿Se puede concluir una beca `Suspendida`? | No (el PRD no permite `Suspendida → Concluida`); el coordinador debe reactivarla o revocarla. | HU-58 FA-3 |
| ¿Qué pasa con una renovación `Pendiente` al terminar el periodo? | La beca no se concluye ni se interrumpe; cambiar de periodo no interrumpe renovaciones en curso. | RN-24, RF-38 |
| ¿Pausa y suspensión son lo mismo? | No. La pausa la pide el becario; se aprueba y se ejecuta como suspensión de tipo pausa. | RN-21 |
| ¿Quién crea y activa la beca? | Gestión de la Beca: la crea al aceptar la oferta y la activa al aprobar el compromiso (o de inmediato si el programa no exige compromiso). | #14, #16 |
| ¿Cómo se reserva el presupuesto de una renovación? | Por HTTP a Programas; el momento del primer intento, su reintento y la liberación se precisan en D6. | #17 |

Las dudas que las HU dejan abiertas están en [15](15-decisiones-y-supuestos.md).
