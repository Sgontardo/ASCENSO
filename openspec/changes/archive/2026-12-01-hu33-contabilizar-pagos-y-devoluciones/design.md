## Context

El dominio calcula el comprometido a partir del saldo pendiente de las reservas vigentes. El desembolsado suma el monto pagado neto de todas las reservas.

## Decisions

- El pago identifica una reserva vigente de beca. La devolución identifica el pago original y puede ser parcial. Así se evita imputar a la reserva incorrecta y devolver más de lo pagado en una operación.
- La devolución de una reserva vigente repone el comprometido. Si la reserva se liberó, el monto vuelve al disponible y el cupo queda libre.
- Cada operación válida se guarda con sus datos en el agregado. Un reintento idéntico conserva los saldos, la versión y los eventos. Reutilizar el identificador con datos diferentes produce un error.
- EF Core guarda los movimientos junto con el cambio de saldo. Los programas existentes comienzan con el registro de movimientos vacío. Los eventos de estos movimientos se mantienen dentro del dominio en este cambio.
