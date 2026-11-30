## Context

El historial del Área 3 proyecta los eventos de pago y devolución del Área 4. El mensaje de devolución identifica el desembolso y trae el importe.

## Decisions

- Guardar el total devuelto por desembolso. Si el pago aún no llegó, guardar la devolución con la beca pendiente de identificar. Al llegar el pago, completar los datos y conservar lo devuelto.
- Usar operaciones atómicas de PostgreSQL sobre cada desembolso y mantenerlas en la misma transacción que el registro de deduplicación por evento. Aceptar `montoDevuelto` y conservar el atributo previo `monto`.
- Calcular el neto como el monto pagado menos lo devuelto, con mínimo cero por desembolso.
- Migrar el booleano previo como devolución total cuando estaba marcado, para conservar el saldo publicado. La proyección anterior no guardaba el importe de cada devolución.
