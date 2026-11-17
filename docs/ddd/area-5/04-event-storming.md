# 04 · Event storming

## Comandos, eventos y políticas

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `SuspenderBeca` | Coordinador | `BecaSuspendida` | Detiene los desembolsos (Área 4); notifica a becario y finanzas. |
| *(proceso diario)* | Sistema | `RevisionDeSuspensionVencida` | Alerta al coordinador; repite cada 7 días; escala a Dirección desde la tercera. |
| `PosponerRevisionDeSuspension` | Coordinador | `FechaDeRevisionModificada` | — |
| `ReactivarBeca` | Coordinador | `BecaReactivada` | Reanuda los desembolsos detenidos. |
| `RevocarBeca` | Coordinador (con OTP) | `BecaRevocada` | Cancela pendientes; libera presupuesto y cupo; propone al siguiente en la lista de espera. |
| `SolicitarRenovacion` | Becario | `RenovacionSolicitada` | Reserva el presupuesto del siguiente periodo; notifica al coordinador. |
| `AprobarRenovacion` | Coordinador | `RenovacionAprobada`, `BecaRenovada` | Habilita programar los pagos del nuevo periodo. |
| `RechazarRenovacion` | Coordinador | `RenovacionRechazada` | Libera la reserva; la beca queda encaminada a `Concluida`. |
| *(proceso al cierre de la ventana)* | Sistema | `RenovacionNoSolicitada` | Marca la beca y avisa. |
| *(proceso al fin del periodo)* | Sistema | `BecaConcluida` | Cancela pendientes; libera presupuesto y cupo. |
| `AutorizarSolicitudTardia` | Coordinador | `SolicitudTardiaAutorizada` | Retira la marca "sin solicitud". |
| `SolicitarPausa` / `RetirarSolicitudDePausa` | Becario | `PausaSolicitada` / `SolicitudDePausaRetirada` | Notifica al coordinador. |
| `AprobarPausa` / `RechazarPausa` | Coordinador | `PausaAprobada` / `PausaRechazada` | En la fecha de inicio, suspende la beca con tipo pausa. |
| `EntregarReporteAcademico` | Becario | `ReporteAcademicoRecibido` (y `ReporteAcademicoTardio`) | Dispara la evaluación de permanencia. |
| *(proceso al terminar el periodo)* | Sistema | `ReporteAcademicoCertificadoPorUniversidad`, `DiscrepanciaDeReporteDetectada` | Notifica al becario; evalúa; alerta si hay discrepancia. |
| *(proceso al vencer la fecha límite)* | Sistema | `ReporteAcademicoNoEntregado` | Alerta a becario y coordinador. |
| `EvaluarPermanencia` | Sistema | `PermanenciaCumplida` / `PermanenciaIncumplida` / `LlamadoDeAtencionRegistrado` | Aplica el llamado solo; propone suspensión o revocación. |
| `ConfirmarConsecuencia` / `AjustarConsecuencia` / `DescartarConsecuencia` | Coordinador | `ConsecuenciaConfirmada` / `Ajustada` / `Descartada` | Confirmada → ejecuta `SuspenderBeca` o `RevocarBeca`. |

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

Las dudas que las HU dejan abiertas están en [15](15-decisiones-y-supuestos.md).