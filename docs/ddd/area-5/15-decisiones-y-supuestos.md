# 15 · Decisiones y supuestos

## Supuestos heredados del PRD y de las HU

| # | Supuesto | Fuente |
|---|---|---|
| H1 | La evaluación de mérito sigue siendo humana; la permanencia solo propone suspensión o revocación. | PRD (supuestos), RD-19 |
| H2 | Las universidades aliadas comparten información académica; el mecanismo (manual o automatizado) no está definido. | PRD (supuestos) |
| H3 | Una beca `Otorgada` puede revocarse (compromiso nunca entregado, información falsa). | RD-15 |
| H4 | Una beca `Renovada` que se suspende vuelve a `Activa` al reactivarse. | RD-16 |
| H5 | Concluida y Revocada son finales; continuar exige postular de nuevo. | PRD, RN-19 |

## Decisiones nuevas (a confirmar)

| # | Decisión | Alternativa | Impacto |
|---|---|---|---|
| 1 | **Las HU-45, HU-47 y HU-48 se modelan aquí**, aunque están redactadas en el Área 4, porque son operaciones del agregado `Beca`. | Modelarlas en el Área 4 con una `Beca` financiera | Medio. Confirmar con el profesor si espera esas HU dentro del Área 4. |
| 2 | **Orden de severidad:** `Revocación > Suspensión > Llamado de atención`. El PRD solo lo declara en HU-54. | — | Bajo |
| 3 | **Contrato de configuración del programa con el Área 3.** `IConfiguracionDelPrograma` expone: condiciones de permanencia y consecuencias, mínimo de renovación, ventana, duración, pausa máxima, compromiso exigido y excepción de conclusión. Hay que acordar nombres y firmas con quien modele HU-27. | — | **Alto. Confirmar con el responsable del Área 3.** |
| 4 | **Eventos de presupuesto con el Área 3.** Este servicio publica `RenovacionSolicitada`, `RenovacionRechazada`, `BecaRevocada` y `BecaConcluida`; el Área 3 responde `PresupuestoReservado` o `ReservaDePresupuestoRechazada`. Acordar nombres y payload. | — | **Alto. Confirmar con el responsable del Área 3.** |
| 5 | **Consistencia entre áreas.** Cada área es un microservicio: no hay transacción compartida. Suspender, reactivar, revocar y concluir llegan como eventos asíncronos e idempotentes. La ventana residual del pago se cubre con una consulta previa de estado en el Área 4 (falla cerrado) y la conciliación `PagoPosteriorAlCambioDeEstado`. | Un solo servicio para las Áreas 4 y 5 (transacción única) | **Alto. Confirmado: un microservicio por área.** |
| 6 | **Una sola suspensión `Vigente` por beca.** Se deriva de que solo se suspende desde `Activa`/`Renovada`; los documentos no la enuncian. | — | Bajo |
| 7 | **Plazo de gracia de 5 días** antes de cancelar desembolsos al concluir (HU-58 FA-4): política de `Application`, parametrizable, no invariante de dominio (el escalamiento a Dirección de HU-46 FA-3 vive en el Área 4). | — | Bajo |
| 8 | **Conflicto de interés** verificado en `Application` por `IConflictoDeInteresPort`; el agregado recibe un actor ya autorizado. Depende del registro de conflictos (RF-39, Área 7). | Verificarlo dentro del agregado | Medio |
| 9 | **Mecanismo de intercambio con universidades.** Se modela el automatizado (API simulada en Postman) y se mantiene la vía manual del becario (HU-51) como respaldo. | Solo vía manual | Bajo |
| 10 | **`Dinero`, `PeriodoAcademico`, `ContextoDeDecision` y `ComprobanteOtp` como Shared Kernel** con las Áreas 3 y 4. | Duplicarlos por área | Medio |
| 11 | **Hora del servidor y zona horaria** fijadas por configuración y accedidas por `IReloj` (ventanas, fechas límite, inicio de pausas). | — | Bajo |
| 12 | **Lista de espera:** `BecaRevocada` propone al siguiente solo si la lista del ciclo de origen sigue vigente; la consume el Área 2 (HU-24). | — | Bajo |
| 13 | **Seguimiento crea y activa la beca** con `OfertaAceptada` y `CompromisoAprobado`, y publica `BecaOtorgada` y `BecaActivada` (#14, #16). | La activación la hace el Área 3 | **Alto. Confirmar con el Área 3** |
| 14 | **Programa sin compromiso:** `Otorgar` y `Activar` en el mismo manejador. | Esperar un evento de activación | Medio. Confirmar con el Área 3 |
| 15 | **`PeriodosCubiertos = 1` al activar** (propuesta nuestra; el documento no lo dice). | Empezar en 0 | Medio. Confirmar con el profesor |
| 16 | **Reserva asíncrona de la renovación** (#17). Aprobar con la reserva aún pendiente devuelve "reserva en curso" y reintenta la reserva (HU-57 FA-2). | Reserva por llamada síncrona | Alto |
| 17 | **Emisor de `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta`** (#20): Área 3 o Área 7 (calendario académico, RF-38). | Procesos programados propios | Medio. Confirmar con el cruce |
| 18 | **Consulta `EstadoParaPagos` expuesta a Área 4** (lectura). | — | Medio |