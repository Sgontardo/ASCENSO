## ADDED Requirements

### Requirement: Desembolsos netos en el historial

El historial MUST descontar el monto efectivamente devuelto de cada desembolso. Las devoluciones MUST aplicarse una sola vez por evento, independientemente del orden de llegada.

#### Scenario: Devolución parcial

- **GIVEN** un desembolso pagado de 600 y una devolución parcial de 150
- **WHEN** se consulta la beca
- **THEN** el historial refleja un desembolso neto de 450

#### Scenario: Devolución recibida antes del pago

- **WHEN** la devolución se procesa antes del pago asociado
- **THEN** queda registrada y se descuenta cuando llega el pago

#### Scenario: Eventos concurrentes y reentregados

- **WHEN** llegan devoluciones distintas para el mismo desembolso y una se reentrega
- **THEN** cada devolución distinta se aplica una vez y el desembolso neto es como mínimo cero

#### Scenario: Datos anteriores

- **WHEN** se migra un desembolso que ya estaba marcado como devuelto
- **THEN** conserva su importe neto previo
