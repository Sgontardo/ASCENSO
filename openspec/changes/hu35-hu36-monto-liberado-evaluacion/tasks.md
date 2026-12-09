## 1. Pruebas

- [x] 1.1 Cubrir rechazo y expiración con el importe liberado en el outbox, incluidos los reintentos.
- [x] 1.2 Cubrir los eventos de ofertas con importe cero en el receptor de Evaluación.

## 2. Implementación

- [x] 2.1 Publicar ambos eventos de Programas con el monto real dentro del flujo transaccional y con su bitácora.
- [x] 2.2 Ignorar en Evaluación los rechazos y expiraciones con importe cero.

## 3. Verificación

- [x] 3.1 Ejecutar las pruebas de dominio y aplicación de Programas.
- [x] 3.2 Ejecutar los escenarios de rechazo y vencimiento y las pruebas del receptor de Evaluación contra PostgreSQL.
