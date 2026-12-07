## Context

El rechazo y el trabajo de expiración invocan `ProgramaDeBeca.Liberar`. La reserva de una oferta tiene un monto positivo y los desembolsos únicamente se imputan a reservas vinculadas a becas. Para una oferta, un resultado de cero indica que esta operación no liberó cupo y presupuesto.

## Decisions

- Completar los eventos de oferta al publicarlos con el resultado de `Liberar`. Un programa o reserva faltante, o una reserva ya liberada, conserva la transición y la bitácora de la oferta e informa un monto de cero.
- Guardar el evento completo en el outbox junto con el cierre de la oferta y los cambios de la reserva. Usar el identificador de oferta para la liberación y conservar el `eventoId` del mensaje en cada reenvío.
- Evaluación acepta el cero en rechazo y expiración como evento ignorado. Los montos positivos siguen la ruta idempotente de HU-24. Se conserva el JWT y la política del endpoint de integración.
- El importe es aditivo para los mensajes nuevos. Los registros históricos del outbox conservan su JSON. La conciliación de liberaciones históricas con datos faltantes queda fuera del cambio.
