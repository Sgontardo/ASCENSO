# 15 · Decisiones y supuestos

## Supuestos heredados del PRD y de las HU

| # | Supuesto | Fuente |
|---|---|---|
| H1 | La transferencia bancaria queda fuera: aquí solo se registra el desembolso. | PRD, alcance |
| H2 | Programar no consume presupuesto nuevo; el monto del periodo ya está comprometido. | HU-42 (nota) |
| H3 | El primer registro de datos de pago no exige OTP; la modificación sí. | HU-40 (nota) |
| H4 | El administrador financiero también puede modificar los datos de pago (con su propio OTP). | HU-41 FA-4 |
| H5 | Los datos bancarios de la universidad aliada se registran con su convenio (Área 3, HU-30). | HU-40 (nota) |

## Decisiones nuevas (a confirmar)

| # | Decisión | Alternativa | Impacto |
|---|---|---|---|
| 1 | **Moneda.** `Dinero` lleva `Moneda`; se asume una moneda única configurable por la Fundación. El PRD no la define. | Moneda por programa | Bajo |
| 2 | **Devolución parcial.** Si el monto devuelto es menor al pagado, el desembolso queda `Devuelto` por el monto devuelto y el remanente se conserva como pagado. HU-44 no define el estado del resto. | Dividir en dos desembolsos | Medio. **Confirmar con el profesor.** |
| 3 | **`Detenido` cuenta en el tope.** INV-CAL-01 suma `Programado + Detenido + Pagado`; HU-42 solo menciona "Programados y Pagados". | Contar solo `Programado + Pagado` | Medio. Sin esto, tras reactivar podría superarse el monto aprobado. |
| 4 | **Datos de pago por becario**, no por beca. Una segunda beca reutiliza los datos vigentes. | Por beca | Bajo |
| 5 | **Atomicidad entre áreas.** Suspender, reactivar y revocar cambian la beca (Área 5) y sus desembolsos (Área 4) en **una transacción**, porque HU-45, HU-48, RD-13 y CA-48.5 así lo exigen. Esto supone que las Áreas 4 y 5 corren en el mismo servicio y la misma base de datos. | Un microservicio por área: no hay transacción compartida; se usa una saga con eventos de integración y compensación, y un pago confirmado justo antes de que llegue una revocación exige conciliación. | **Alto. Confirmar el despliegue con el equipo antes de implementar.** |
| 6 | **Formato de cuenta por banco** como tabla configurable (banco → longitud y formato). El PRD no la entrega. | Reglas fijas en código | Bajo |
| 7 | **Resolución de datos al pagar.** El desembolso guarda el `Destinatario`; los datos bancarios se resuelven al confirmar y el evento guarda solo los últimos 4 dígitos. | Copia al programar | Medio (CA-41.6) |
| 8 | **Parámetros del OTP** (vigencia, intentos) vienen de las convenciones del proyecto; los CA usan 5 minutos y 3 intentos como ejemplo. | — | Bajo |
| 9 | **`Dinero`, `PeriodoAcademico`, `ContextoDeDecision` y `ComprobanteOtp` como Shared Kernel** con las Áreas 3 y 5. | Duplicarlos por área | Medio |
| 10 | **Contrato del presupuesto con el Área 3.** `IPresupuestoProgramaPort` expone `ConfirmarDesembolso`, `RevertirDesembolso` y `LiberarComprometido`. Hay que acordar nombres y firmas con quien modele HU-33. | — | **Alto. Confirmar con el responsable del Área 3.** |
| 11 | **Hora del servidor y zona horaria** fijadas por configuración y accedidas por `IReloj`. | — | Bajo |