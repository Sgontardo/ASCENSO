## ADDED Requirements

### Requirement: Contabilización de desembolsos de la reserva inicial de la beca

Programas MUST confirmar movimientos de desembolso en USD en la misma transacción que el historial y la recepción del evento de Desembolsos.

#### Scenario: Pago entregado dos veces

- **WHEN** Desembolsos confirma un pago de 600 y el receptor recibe dos sobres para el mismo desembolso
- **THEN** Programas traslada 600 de comprometido a desembolsado una vez y conserva disponible y cupo

#### Scenario: Devolución parcial

- **WHEN** se recibe la devolución de 150 de un desembolso imputado a una reserva vigente
- **THEN** Programas disminuye desembolsado y repone comprometido en 150 una sola vez por evento

#### Scenario: Beca finalizada con desembolso parcial

- **WHEN** Programas recibe la revocación o conclusión de la beca con reserva inicial vigente
- **THEN** libera el saldo pendiente y el cupo y conserva el monto neto desembolsado

### Requirement: Contabilización por periodo en becas renovadas

Programas MUST vincular la reserva de renovación a su beca y aplicar el desembolso a la reserva del periodo identificado.

#### Scenario: Pago del periodo de renovación

- **WHEN** Desembolsos publica un pago con el periodo de la renovación
- **THEN** Programas aplica el movimiento a la reserva vinculada de ese periodo y mantiene el saldo de la reserva inicial

#### Scenario: Movimiento sin periodo con más de una reserva

- **WHEN** Programas recibe un nuevo pago sin periodo y existen varias reservas de la beca
- **THEN** conserva los saldos y devuelve un error para su reconciliación

#### Scenario: Finalización de la beca renovada

- **WHEN** Programas recibe la revocación o conclusión de la beca
- **THEN** libera el saldo pendiente de cada reserva vinculada y restituye el cupo de la reserva que lo ocupaba
