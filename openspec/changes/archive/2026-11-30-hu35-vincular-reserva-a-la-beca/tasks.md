## 1. Regresiones

- [x] 1.1 Cubrir el cambio de origen y el desglose de la vista al aceptar. Antes de la corrección, la reserva conservaba el origen Oferta.
- [x] 1.2 Cubrir el rechazo al aceptar una oferta cuya reserva ya se liberó. Antes de la corrección, la API devolvía 200.

## 2. Implementación

- [x] 2.1 Reasignar la reserva en el agregado bajo el bloqueo del programa.
- [x] 2.2 Actualizar la vista y reparar las reservas anteriores. Verificar que la reparación puede repetirse.

## 3. Verificación

- [x] 3.1 Ejecutar la solución completa de Programas y actualizar la trazabilidad. `dotnet test src/Programas/Ascenso.Programas.sln --no-restore` pasó 1071 casos, incluidos 216 de integración con PostgreSQL.
- [x] 3.2 Validar el cambio con `openspec validate hu35-vincular-reserva-a-la-beca --strict`.
