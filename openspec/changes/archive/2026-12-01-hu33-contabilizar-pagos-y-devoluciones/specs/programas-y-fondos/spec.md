## ADDED Requirements

### Requirement: Pagos y devoluciones en el presupuesto del programa

El agregado de Programa MUST imputar pagos sobre reservas vigentes de beca hasta el saldo pendiente y revertir devoluciones hasta el saldo neto del pago original. MUST conservar los identificadores de operación y rechazar su reutilización con datos diferentes (RN-04, HU-32, HU-33).

#### Scenario: Pago y devolución parcial en una reserva vigente

- **GIVEN** una reserva de beca por 1.200
- **WHEN** se imputa un pago de 600 y se devuelve 150 de ese pago
- **THEN** quedan 750 comprometidos y 450 desembolsados
- **AND** repetir cualquiera de las operaciones conserva los saldos

#### Scenario: Devolución de un pago sobre una reserva liberada

- **WHEN** se registra una devolución válida después de liberar la reserva
- **THEN** baja el desembolsado y sube el disponible por el mismo monto
- **AND** no se restablece el comprometido ni se vuelve a ocupar el cupo
