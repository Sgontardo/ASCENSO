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
| 4 | **Contrato de presupuesto con el Área 3.** `IPresupuestoProgramaPort` expone `ReservarMontoDeRenovacion` y `LiberarComprometido` (incluye cupo). Mismo puerto que usa el Área 4. | — | **Alto. Confirmar con el responsable del Área 3.** |
| 5 | **Atomicidad entre áreas.** Suspender, reactivar y revocar cambian la beca (aquí) y sus desembolsos (Área 4) en **una transacción**, porque HU-45, HU-48, RD-13 y CA-48.5 así lo exigen. Esto supone que las Áreas 4 y 5 corren en el mismo servicio y la misma base de datos. | Un microservicio por área: no hay transacción compartida; se usa una saga con eventos de integración y compensación, y un pago confirmado justo antes de que llegue una revocación exige conciliación. | **Alto. Confirmar el despliegue con el equipo antes de implementar.** |
| 6 | **Una sola suspensión `Vigente` por beca.** Se deriva de que solo se suspende desde `Activa`/`Renovada`; los documentos no la enuncian. | — | Bajo |
| 7 | **Escalamiento a Dirección** (HU-46 FA-3) y **plazo de gracia de 5 días** antes de cancelar desembolsos al concluir (HU-58 FA-4): son políticas de `Application`, parametrizables, no invariantes de dominio. | — | Bajo |
| 8 | **Conflicto de interés** verificado en `Application` por `IConflictoDeInteresPort`; el agregado recibe un actor ya autorizado. Depende del registro de conflictos (RF-39, Área 7). | Verificarlo dentro del agregado | Medio |
| 9 | **Mecanismo de intercambio con universidades.** Se modela el automatizado (API simulada en Postman) y se mantiene la vía manual del becario (HU-51) como respaldo. | Solo vía manual | Bajo |
| 10 | **`Dinero`, `PeriodoAcademico`, `ContextoDeDecision` y `ComprobanteOtp` como Shared Kernel** con las Áreas 3 y 4. | Duplicarlos por área | Medio |
| 11 | **Hora del servidor y zona horaria** fijadas por configuración y accedidas por `IReloj` (ventanas, fechas límite, inicio de pausas). | — | Bajo |
| 12 | **Lista de espera:** `BecaRevocada` propone al siguiente solo si la lista del ciclo de origen sigue vigente; la consume el Área 2 (HU-24). | — | Bajo |