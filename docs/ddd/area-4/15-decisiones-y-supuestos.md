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
| 5 | **Consistencia entre áreas.** Cada área es un microservicio: no hay transacción compartida. Suspender, reactivar, revocar y concluir llegan como eventos asíncronos e idempotentes. La ventana residual del pago se cubre con una consulta previa de estado (falla cerrado) y la conciliación `PagoPosteriorAlCambioDeEstado`. | Un solo servicio para las Áreas 4 y 5 (transacción única) | **Alto. Confirmado: un microservicio por área.** |
| 6 | **Formato de cuenta por banco** como tabla configurable (banco → longitud y formato). El PRD no la entrega. | Reglas fijas en código | Bajo |
| 7 | **Resolución de datos al pagar.** El desembolso guarda el `Destinatario`; los datos bancarios se resuelven al confirmar y el evento guarda solo los últimos 4 dígitos. | Copia al programar | Medio (CA-41.6) |
| 8 | **Parámetros del OTP** (vigencia, intentos) vienen de las convenciones del proyecto; los CA usan 5 minutos y 3 intentos como ejemplo. | — | Bajo |
| 9 | **`Dinero`, `PeriodoAcademico` y `ComprobanteOtp` (con `Huella`) como Shared Kernel** con las Áreas 3 y 5. `ContextoDeDecision` aún no se implementa como VO en `Ascenso.Desembolsos`. | Duplicarlos por área | Medio |
| 10 | **Presupuesto (HU-47 y HU-48).** Programas contabiliza pagos y devoluciones. Solo `DesembolsoCancelado` por `PeriodoCerrado` libera parcialmente. El evento terminal cierra el remanente por reserva. La hora de confirmación del pago se lee del contenido del evento. | Liberar también por cada cancelación terminal duplicaría el movimiento. | Acordado con Área 3 |
| 11 | **Hora del servidor y zona horaria** fijadas por configuración y accedidas por `IReloj`. | — | Bajo |
| 12 | **`PresupuestoLiberado` deja de publicarse** (cruce #12). | — | Bajo |
| 13 | **La réplica de la beca se alimenta del Área 5** (`BecaOtorgada`, `BecaActivada`, `BecaRenovada`, cambios de estado). Este servicio ya no consume `CompromisoAprobado`: deduce el compromiso aprobado de `BecaActivada` y el exigido de `BecaOtorgada`. | Seguir consumiendo `CompromisoAprobado` del Área 3 | Medio. Confirmar con el Área 5 |
| 14 | **La consulta `EstadoParaPagos` a Seguimiento se mantiene** (lectura, no reacción), con falla cerrada. | Pagar solo con la réplica | Medio. Confirmar con el cruce |
| 15 | **HU-45 a HU-48 pertenecen al Área 4 y quedan fuera de los 11 changes del Área 5 (`hu51`–`hu61`).** El lado financiero (`CalendarioDeDesembolsos`, `RevisionDeSuspension` y alertas) vive en `Ascenso.Desembolsos`, y los comandos/endpoints directos del Coordinador (`SuspenderBeca`, `PosponerRevisionDeSuspension`, `ReactivarBeca`, `RevocarBeca`) se agregan como tareas de `hu45`–`hu48` sobre `Ascenso.GestionDeBecas` reutilizando `EstadoBeca` (`hu51`) y `Suspender`/`Revocar` (`hu55`/`hu60`). | Implementar HU-45 a HU-48 completas como changes del Área 5 | **Alto. Confirmado (A1/A2).** |
| 16 | **Claims de Keycloak (`becarioId`, `identificacion`, `amr`) provisionales**, aislados en `ClaimsDeAscenso.cs`; pendientes de confirmar con el Área 7 (ver [`area-7/19-decisiones-y-supuestos.md`](../area-7/19-decisiones-y-supuestos.md), §3). Nota: `amr = "otp"` representa 2FA de sesión en Keycloak, distinto al `ComprobanteOtp` de operaciones sensibles. | Usar directamente `sub` (= `UsuarioId`) y resolver `BecarioId`/identificación aparte | Alto. **Confirmar con el Área 7.** |
| 17 | **Contratos con Seguimiento para HU-42 y HU-58.** `GET /api/seguimiento/becas/{becaId}` (`IBecaOtorgadaPort`, contrato provisional de HU-42) lo implementa `hu51` en Área 5. Adicionalmente, `hu58` necesita consultar si una beca tiene desembolsos `Programado`s en el periodo (`IConsultaDeDesembolsosPendientes`, plazo de gracia). | Sin respaldo en HU-42 / sin consulta de gracia en HU-58 | Medio. **[CONFIRMAR contrato de desembolsos pendientes con el Área 5.]** |

## HU-48 · Cierre y conciliación

La réplica se bloquea por beca antes de procesar el evento. Si falta el otorgamiento o el predecesor financiero, se responde 409 y el emisor reintenta. Se ignoran versiones obsoletas y la réplica final no vuelve a abrirse. Los cambios de fecha de revisión no avanzan el cursor financiero.

El conciliador de HU-43 usa la confirmación estrictamente posterior al cambio y deduplica por desembolso. La lista de cancelaciones y las alertas se publican mediante outbox tras confirmar la bitácora. La resolución manual con nota queda fuera de HU-48.
