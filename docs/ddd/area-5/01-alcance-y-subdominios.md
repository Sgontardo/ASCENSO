# 01 · Alcance y subdominios

## Qué cubre

| HU | Título | RF | Prioridad | Dónde se resuelve |
|---|---|---|---|---|
| HU-51 | Entregar el reporte académico | RF-24 | Debe tener | `SeguimientoAcademico.RecibirReporteDelBecario` |
| HU-52 | Recibir el reporte desde la universidad aliada | RF-24 | Debe tener | `RecibirReporteCertificado` (vía ACL) |
| HU-53 | Alertar el reporte no entregado | RF-24 | Debe tener | Proceso diario |
| HU-54 | Evaluar las condiciones de permanencia | RF-25 | Debe tener | `SeguimientoAcademico.Evaluar` |
| HU-55 | Aplicar la consecuencia por incumplimiento | RF-25 | Debe tener | `Confirmar`/`Ajustar`/`DescartarConsecuencia`; si confirma suspensión o revocación, ejecuta `Beca.Suspender` / `Beca.Revocar` internamente |
| HU-56 | Solicitar la renovación | RF-26 | Debe tener | `Beca.SolicitarRenovacion` |
| HU-57 | Evaluar la solicitud de renovación | RF-26 | Debe tener | `Beca.AprobarRenovacion` / `RechazarRenovacion` |
| HU-58 | Concluir becas sin renovación o con duración cumplida | RF-26 | Debe tener | Proceso programado + `Beca.Concluir` |
| HU-59 | Solicitar una pausa | RF-27 | Debería tener | `Beca.SolicitarPausa` |
| HU-60 | Evaluar la solicitud de pausa | RF-27 | Debería tener | `Beca.AprobarPausa` / `RechazarPausa` / `AplicarPausa` (ejecuta `Beca.Suspender` con tipo pausa) |
| HU-61 | Consultar la línea de tiempo de la beca | RF-28 | Debe tener | Consulta (proyección de la bitácora) |

En esta área, `Beca.Suspender` se ejecuta únicamente desde HU-55 (consecuencia) y HU-60 (pausa), y `Beca.Revocar` únicamente desde HU-55 (consecuencia).

Además, el Área 5 crea y activa la beca a partir de eventos del Área 3, sin HU propia: `OfertaAceptada` → `BecaOtorgada`; `CompromisoAprobado` → `BecaActivada`.

## Fuera de esta área (operaciones sobre `Beca` asignadas al Área 4)

| HU | Título | RF | Dueño | Operaciones del modelo involucradas |
|---|---|---|---|---|
| HU-45 | Suspender una beca | RF-21 | Área 4 | Comando directo del Coordinador (`Beca.Suspender`) + detención de desembolsos en Área 4 |
| HU-46 | Alertar la fecha de revisión de una suspensión | RF-21 | Área 4 | Alerta diaria en Área 4 + comando `Beca.PosponerRevisionDeSuspension` (`FechaDeRevisionModificada`) |
| HU-47 | Reactivar una beca suspendida | RF-21, RF-27 | Área 4 | Comando directo del Coordinador (`Beca.Reactivar`) + reanudación de desembolsos en Área 4 |
| HU-48 | Revocar una beca (OTP) | RF-22 | Área 4 | Comando directo del Coordinador (`Beca.Revocar`) + cancelación de pendientes en Área 4 |

## Subdominios

| Subdominio | Tipo | Justificación |
|---|---|---|
| Otorgamiento y activación de la beca desde eventos | **Core** | Es el origen del estado legal de la beca. |
| Seguimiento académico, permanencia y consecuencias | **Core** | Es lo que diferencia a la Fundación: que cada beca produzca impacto académico real y que ningún caso se pierda (objetivo de negocio 4 y problema de seguimiento manual). |
| Ciclo de vida de la beca (suspensión, reactivación, revocación, renovación, pausa, conclusión) | **Core** | Es el estado legal de la beca; sus reglas son las más restrictivas del sistema. |
| Línea de tiempo (HU-61) | Soporte | Proyección de la bitácora. |
| Notificaciones, OTP, 2FA, Firebase, bitácora | **Genérico** | Se consumen por puertos. |
| Presupuesto y configuración del programa (Área 3) | Soporte, fuera de este documento | Condiciones de permanencia, ventana, duración, reserva de presupuesto. |
| Desembolsos (Área 4) | Soporte, fuera de este documento | Reacciona a los eventos de la beca y ejecuta las alertas de HU-46. |

## Fuera de alcance

- Integración automática en tiempo real con los sistemas académicos de las universidades: se modela una API simulada (Postman) con adaptador por universidad, y se mantiene la vía manual del becario como respaldo.
- Aplicación móvil nativa y portal de donantes.
- Reporte de impacto con resultados académicos (RF-33, Área 6).
- Recordatorios antes del vencimiento (RF-30, Área 6).

## Dependencias de otras áreas

| Área | Qué se necesita |
|---|---|
| Área 3 | **Eventos que consume:** `OfertaEmitida` (**[CONFIRMAR D1]**), `OfertaAceptada`, `CompromisoAprobado`, `PresupuestoReservado`, `ReservaDePresupuestoRechazada`, `PeriodoDeReporteAbierto` [#20], `VentanaDeRenovacionAbierta` [#20]. **Consulta:** condiciones de permanencia y consecuencias, mínimo de renovación, pausa máxima, compromiso exigido, excepción de conclusión (`IConfiguracionDelPrograma`, ver D5). |
| Área 4 | Recibe los eventos de la beca (`BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `BecaRevocada`, `BecaConcluida`, `BecaRenovada` desde `hu51`–`hu61`; `FechaDeRevisionModificada` y `BecaReactivada` corresponden a HU-46/HU-47) y consulta `EstadoParaPagos` (`GET /api/seguimiento/becas/{becaId}/estado-para-pagos`) y `GET /api/seguimiento/becas/{becaId}`. Seguimiento consulta `IConsultaDeDesembolsosPendientes` para el plazo de gracia de HU-58. |
| Área 2 | Lista de espera al liberarse un cupo por revocación (HU-24), al recibir `BecaRevocada`. |
| Área 7 | `IConsultaDePeriodos` (fechas de fin de periodo y código `"AAAA-N"`), OTP y claims de Keycloak. |
| Área 6 | `IFuenteDeLineaDeTiempo` (bitácora consolidada para HU-61). |