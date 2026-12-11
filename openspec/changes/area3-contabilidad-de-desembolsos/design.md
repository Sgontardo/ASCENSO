## Entrega y asiento

El destino dedicado usa `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL`. El cliente de Keycloak se configura con `DESEMBOLSOS_PROGRAMAS_CLIENT_ID` y `DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET`, el rol `Integracion` y la audiencia `programas-api`.

Programas bloquea el agregado al contabilizar un pago en USD, usa el `desembolsoId` como identidad del pago y el `eventoId` como identidad de la devolución. El asiento, el historial, la actualización de la vista de presupuesto y el registro de recepción se confirman en la misma transacción. La devolución debe referenciar un pago de la misma reserva.

## Movimientos pendientes de conciliación

Un movimiento que Programas nunca podrá asentar no se rechaza. Esto incluye un pago confirmado después de concluir o revocar la beca, una beca sin reserva identificable, una moneda distinta de USD, un código de periodo que no existe en Calendario, varias reservas aplicables sin periodo y la devolución de un pago que no se asentó. Programas confirma la recepción sin modificar los saldos y registra en la bitácora la entrada `DesembolsoPendienteDeConciliacion`, con el evento, la beca, el desembolso, el monto y el motivo. La deduplicación por `eventoId` evita registrarlo dos veces. Solo los fallos transitorios, como la base de datos o Calendario no disponibles, devuelven error para que el outbox reintente.

En Desembolsos, el publicador entrega primero a Programas. Si Programas falla por red, 5xx, 401, 403, 408 o 429, propaga el error antes de publicar a los demás destinos, de modo que el reintento no los duplique. Ante cualquier otro rechazo 4xx registra el error y publica igual a los demás destinos, entre ellos el Área 6. La URL de Programas se excluye de `EVENTOS_DESTINOS` sin distinguir la barra final ni las mayúsculas del host.

Revocar o concluir libera el cupo y el saldo pendiente. Si llega una devolución después de la liberación, el dominio la descuenta de desembolsado y la devuelve a disponible. Los eventos anteriores al cambio que ya se marcaron como procesados requieren reconciliación antes de una puesta en marcha con datos históricos.

## Renovaciones

La solicitud de reserva de renovación usa `origen: Renovacion`, `origenId = renovacionId`, `becaDeRenovacionId` y `periodoAcademicoId`. Programas valida que la beca exista en el mismo programa y que el periodo tenga una sola reserva aplicable. Desembolsos emite el periodo del calendario del desembolso. Programas consulta Administración por código y selecciona la reserva de ese periodo. Al concluir o revocar libera las reservas vigentes vinculadas a la misma beca. Los eventos sin código ni ID de periodo se aceptan para una beca con una única reserva identificable o un pago ya asentado.

En el ensayo de renovación, un pago de 300 y su devolución de 150 dejaron 150 desembolsados en la reserva de renovación de 500. El cupo se conservó y la reserva inicial mantuvo su propio saldo. La auditoría de lectura [reconciliar-historial.sql](reconciliar-historial.sql) compara el historial y el asiento de cada desembolso.

## Verificación del transporte en Compose

Para la beca de prueba `0cb89ecd-3ccd-4110-a26b-ee7a5246c7f9`, el publicador de Desembolsos envió un pago sintético de 600 y una devolución de 150 a Programas usando Keycloak real. Cada mensaje se entregó dos veces. Programas quedó con 750 comprometidos, 450 desembolsados y 800 disponibles, partiendo de una reserva inicial de 1.200 sobre un presupuesto de 2.000.

Después se ejercitaron los comandos de confirmación y devolución en la API de Desembolsos, con datos de prueba, Keycloak real y el OTP de Development. Hangfire publicó ambos eventos automáticamente. Programas resolvió el periodo en Administración y contabilizó el pago de 300 y la devolución de 100, con una variación neta de 200 en desembolsado y sin cambio en disponible.
