# 07 · Agregado `SeguimientoAcademico`

**Raíz:** `SeguimientoAcademico` · **Clave:** `BecaId` + `PeriodoAcademico` · **HU:** 51, 52, 53, 54, 55.

## Estado

`SeguimientoId`, `BecaId`, `PeriodoAcademico`, `FechaLimiteDeEntrega`, `Reportes[]` (con versiones), `Evaluaciones[]` (con historial), `Consecuencias[]`, `Version`. Se abre al recibir `PeriodoDeReporteAbierto` (con la fecha límite de entrega) [#20].

## Entidades internas

| Entidad | Campos principales | Estados |
|---|---|---|
| `ReporteAcademico` | `Origen`, `Promedio`, materias aprobadas y reprobadas, `EstadoDeMatricula`, valores de condiciones del programa, constancias (`ReferenciaDeArchivo`), `EntregaTardia`, versión | `Recibido`, `Evaluado`, `Reemplazado` |
| `EvaluacionPermanencia` | `Resultado` (`Cumple` \| `NoCumple`), `ResultadoDeCondicion[]`, consecuencia más severa | — (historial por reporte) |
| `ConsecuenciaPropuesta` | `Origen` (`Evaluacion` \| `ReporteNoEntregado`), `Consecuencia` propuesta, elegida, justificación | `Pendiente`, `Confirmada`, `Ajustada`, `Descartada`, `NoAplicable` |

## Comportamiento

| Método | Parámetros clave | Evento(s) | HU |
|---|---|---|---|
| `Abrir` (fábrica estática) [#20] | `becaId`, `periodo`, `fechaLimite` | evento `PeriodoDeReporteAbierto` | HU-51 |
| `RecibirReporteDelBecario` | datos del reporte, constancias, `condiciones`, `hoy` | `ReporteAcademicoRecibido` (y `ReporteAcademicoTardio`) | HU-51 |
| `CorregirReporte` | reporte nuevo | `ReporteAcademicoRecibido` | HU-51 FA-4 |
| `RecibirReporteCertificado` | `EstatusAcademicoNormalizado` | `ReporteAcademicoCertificadoPorUniversidad`, `DiscrepanciaDeReporteDetectada` *(espera condiciones propias del programa antes de evaluar **[CONFIRMAR D9]**)* | HU-52 |
| `RegistrarRetiroInformado` | origen universidad | `ReporteAcademicoCertificadoPorUniversidad` | HU-52 FA-5 |
| `Evaluar` | `condiciones` (del programa), `EvaluadorDePermanencia` | `PermanenciaCumplida` / `PermanenciaIncumplida` / `LlamadoDeAtencionRegistrado` | HU-54 |
| `ConfirmarConsecuencia` | `justificacion`, `ContextoDeDecision` | `ConsecuenciaConfirmada` | HU-55 |
| `AjustarConsecuencia` | `nuevaConsecuencia`, `justificacion` | `ConsecuenciaAjustada` | HU-55 FA-1 |
| `DescartarConsecuencia` | `justificacion` | `ConsecuenciaDescartada` | HU-55 FA-2 |
| `CerrarConsecuenciaNoAplicable` | — | — | HU-55 FA-4 |

## Invariantes

| ID | Invariante | Fuente |
|---|---|---|
| INV-SEG-01 | Un reporte se guarda solo si está completo: promedio dentro de su escala, materias aprobadas/reprobadas enteras ≥ 0, estado de matrícula, todas las condiciones obligatorias del programa y constancias. | HU-51 paso 4, CA-51.3, CA-51.4 |
| INV-SEG-02 | La entrega posterior a la fecha límite se acepta con la marca `EntregaTardia`; nunca se rechaza por la fecha. | CA-51.2 |
| INV-SEG-03 | Si existe reporte de la universidad, es el vigente; el del becario se conserva. Si difieren, el caso queda marcado `DiscrepanciaDeReporte`. | RD-17, CA-52.3 |
| INV-SEG-04 | El becario puede reemplazar su reporte solo antes de `Evaluado`; la versión anterior se conserva. | HU-51 FA-4 |
| INV-SEG-05 | Evaluar revisa **todas** las condiciones; el resultado es `Cumple` si y solo si todas se cumplen. | CA-54.2 |
| INV-SEG-06 | Si no cumple, la consecuencia es la más severa configurada entre las incumplidas (`Revocación` > `Suspensión` > `Llamado`). El llamado se aplica solo; suspensión y revocación quedan como propuesta y la beca no cambia. | RD-19, CA-54.3 a CA-54.5 |
| INV-SEG-07 | Si el reporte se reemplaza antes de aplicar la consecuencia, la evaluación se repite y la anterior se conserva. | HU-54 FA-5 |
| INV-SEG-08 | Confirmar, ajustar o descartar una propuesta exige justificación; el ajuste solo puede elegir consecuencias del programa; si la beca ya concluyó o fue revocada, la propuesta se cierra como no aplicable. | HU-55, CA-55.5 |
| INV-SEG-09 | Una propuesta decidida queda registrada con la original, la elegida y la justificación. | RN-03, HU-55 |
| INV-SEG-10 | Si la universidad informa que el becario se retiró, se registra y se alerta al coordinador como posible causa de revocación; la beca no cambia sola. | HU-52 FA-5, CA-52.6 |

## Notas de implementación

- **Reporte vigente:** `ReporteVigente` devuelve el de la universidad si existe; si no, el último del becario no reemplazado.
- **Orquestación con la beca:** confirmar una suspensión o revocación ejecuta `Beca.Suspender` / `Beca.Revocar` y luego `ConfirmarConsecuencia`, en una sola unidad de trabajo (HU-55 pasos 4 a 6).
- **Constancias:** se guardan en Firebase (`IAlmacenDeArchivos`) asociadas a la beca y al periodo (CA-51.5); el agregado solo guarda la `ReferenciaDeArchivo`.
- **Discrepancia:** si el caso tiene discrepancia, la evaluación usa el reporte de la universidad y advierte al coordinador (HU-54 FA-4).
- **[#20] Apertura por evento:** el manejador de `PeriodoDeReporteAbierto` abre un seguimiento por cada beca `Activa`, `Renovada` o `Suspendida` que cubre el periodo; es idempotente (uno por beca y periodo).
- **Condiciones propias en reporte certificado ([CONFIRMAR D9]):** `RecibirReporteCertificado` espera las condiciones propias del programa antes de disparar `Evaluar` si la universidad solo certifica promedio, matrícula y materias.

## Relación con el ciclo de vida

La apertura valida que el periodo esté cubierto por la beca. El calendario y las condiciones del programa se consultan por puertos. Una consecuencia confirmada se registra junto con la suspensión o revocación en la misma unidad de trabajo (HU-55). Si cambió el estado de la beca, se revalida antes de confirmar.
