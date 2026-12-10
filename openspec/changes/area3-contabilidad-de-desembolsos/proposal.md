## Por qué

Los pagos y las devoluciones alimentan el historial de Programas. El saldo del programa también debe reflejar esos movimientos desde el mismo evento de Desembolsos.

## Qué cambia

- Desembolsos entrega `DesembolsoPagado` y `DesembolsoDevuelto` a Programas con JWT de servicio.
- Programas contabiliza el pago y su devolución en la reserva inicial de la beca, junto con la actualización del historial.
- Programas libera el pendiente y el cupo de la reserva inicial al recibir una revocación o conclusión.

## Impacto

HU-33, HU-39, HU-43 y HU-44. Programas también suma la reserva de renovación vinculada a la beca y usa el periodo emitido por Desembolsos. La solicitud desde el flujo definitivo de renovación de Gestión de la Beca queda pendiente.
