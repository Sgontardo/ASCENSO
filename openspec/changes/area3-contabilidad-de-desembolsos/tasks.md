## 1. Movimientos de la reserva inicial

- [x] 1.1 Enviar pagos y devoluciones a Programas con un cliente de servicio.
- [x] 1.2 Imputar y revertir, y liberar el pendiente por revocación o conclusión en la transacción del receptor.
- [x] 1.3 Probar los saldos y la deduplicación a través de la API de Programas y el enrutamiento autenticado de Desembolsos.
- [x] 1.3.1 Verificar el publicador de Desembolsos contra Programas en Compose con Keycloak real y mensajes de prueba.
- [x] 1.4 Verificar en pruebas de API que la confirmación y la devolución publican el periodo, y auditar la conciliación de la base local de Compose.
- [x] 1.5 Vincular la reserva de renovación a la beca y verificar con Keycloak y Calendario reales la imputación en la reserva del periodo.
- [x] 1.6 Ejecutar confirmación y devolución desde la API de Desembolsos y observar su despacho automático y su saldo neto en Programas en Compose.
- [x] 1.6.1 Confirmar y registrar para conciliación los movimientos que Programas no puede asentar, y entregar a los demás destinos de Desembolsos aunque Programas los rechace de forma permanente.
- [x] 1.7.1 Integrar el productor de renovaciones de Gestión de la Beca. `DependencyInjection` registra `ReservaDeRenovacionHttp` como `IReservaDeRenovacion`. El adaptador envía `becaDeRenovacionId`, periodo y operación a Programas y consulta la operación al recuperar una respuesta incierta.
- [ ] 1.7.2 Conciliar el histórico del entorno de destino antes de desplegar. Verificar por beca y periodo las reservas, pagos netos y liberaciones pendientes. Registrar las diferencias y su resolución.
