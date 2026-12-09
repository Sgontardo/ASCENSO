# 02 · Lenguaje ubicuo

## Glosario → clase → tabla

| Término de negocio | Clase / método (C#) | Tabla (PostgreSQL) |
|---|---|---|
| Oferta de beca | `OfertaDeBeca` | `ofertas` |
| Compromiso del becario | `CompromisoDelBecario` | Versiones y estado del compromiso |
| Becario | `Becario` | `becarios` |
| Historial | Proyección de HU-39 | Antecedentes, becas, desembolsos y reportes |
| Beca | `Beca` | `becas` |
| Suspensión | `Suspension` | `suspensiones` |
| Pausa solicitada | `SolicitudDePausa` | `solicitudes_de_pausa` |
| Renovación | `Renovacion` | `renovaciones` |
| Seguimiento académico del periodo | `SeguimientoAcademico` | `seguimientos_academicos` |
| Reporte académico | `ReporteAcademico` | `reportes_academicos` |
| Evaluación de permanencia | `EvaluacionPermanencia` | `evaluaciones_permanencia` |
| Consecuencia por incumplimiento | `ConsecuenciaPropuesta` | `consecuencias_propuestas` |
| Condición de permanencia | `CondicionDePermanencia` (VO, viene del programa) | — (Área 3) |
| Llamado de atención | `Consecuencia.LlamadoDeAtencion` · `LlamadoDeAtencionRegistrado` | `bitacora` |
| Suspender / Reactivar / Revocar / Concluir | `Beca.Suspender` / `Reactivar` / `Revocar` / `Concluir` | `becas.estado` |
| Solicitar / aprobar / rechazar renovación | `Beca.SolicitarRenovacion` / `AprobarRenovacion` / `RechazarRenovacion` | `renovaciones.estado` |
| Reporte vigente | `SeguimientoAcademico.ReporteVigente` | `reportes_academicos.es_vigente` |
| Otorgar / Activar la beca | `Beca.Otorgar` / `Beca.Activar` | `becas.estado` |
| Oferta de origen | `OfertaId` | `becas.oferta_id` |
| Ventana de renovación [#20] | `VentanaDeRenovacion` | `ventanas_de_renovacion` |
| Periodo de reporte [#20] | `PeriodoDeReporte` | `periodos_de_reporte` |
| Bitácora | `IBitacoraDeAuditoria` | `bitacora` (solo inserción) |

## Términos de negocio

| Término | Definición |
|---|---|
| **Estado activo** | Todo estado no final: `Otorgada`, `Activa`, `Suspendida`, `Renovada` (RD-15). |
| **Estado final** | `Concluida` y `Revocada`; irreversibles (RN-19). Continuar exige postular de nuevo. |
| **Renovada** | Beca extendida a un nuevo periodo a pedido del becario; funciona como estado activo de ese periodo y recibe desembolsos (RD-16). |
| **Periodo cubierto** | Periodo académico ya financiado; se renueva mientras `periodosCubiertos < duración` (RD-18). |
| **Origen del reporte** | `Becario` o `Universidad`; el de la universidad prevalece (RD-17). |
| **Reporte vigente** | El que se usa para evaluar. |
| **Discrepancia de reporte** | Caso marcado cuando los reportes de ambos orígenes difieren. |
| **Entrega tardía** | Reporte aceptado después de la fecha límite, con marca y alerta; nunca se rechaza por la fecha. |
| **Consecuencia** | `Llamado de atención` < `Suspensión` < `Revocación`; se aplica la más severa entre las incumplidas. |
| **Suspensión** | Pausa del beneficio con motivo, acción esperada y fecha de revisión o marca indefinida. |
| **Pausa** | Suspensión pedida por el becario; distinta de la suspensión por incumplimiento (RN-21). |
| **Ventana de renovación** | Intervalo antes del fin del periodo en que se puede solicitar la renovación. |
| **Reserva de presupuesto** | Monto y cupo apartados por Programas para una oferta o renovación. La respuesta confirmada acredita la reserva. `origenId` identifica la oferta o renovación y `OperacionId` identifica el intento. |

## Palabras prohibidas

| No usar | Usar | Por qué |
|---|---|---|
| Cancelada, Dada de baja (para una beca) | `Revocada` o `Concluida` | Son dos finales distintos: revocación = definitiva por causa; conclusión = fin normal. |
| Pausa y suspensión como sinónimos | `SolicitudDePausa` (la pide el becario) y `Suspension` (la impone la Fundación) | RN-21. |
| "Activo" / "Activa" mezclados | `Activa` (estado) y "estado activo" (conjunto no final) | RD-15. |
| Nota, calificación | `Promedio` | Es el término del reporte. |
| Aprobada (de una beca o compromiso) | `Aprobada` solo para `Renovacion`; el compromiso se llama `Aprobado` | Evita confundir dos "aprobados". |
| Reactivar una `Concluida` o `Revocada` | No existe; se postula de nuevo | RN-19. |
| Penalización, sanción | `Consecuencia` | Es el término del PRD. |

La **oferta aceptada** expresa la decisión del postulante. La **beca otorgada** registra el nacimiento del beneficio. La **beca activa** habilita la programación de pagos según el contrato con Desembolsos. La carta documenta los términos ofrecidos y las versiones del compromiso conservan la evidencia de entrega y revisión.
