## 1. Contratos

- [x] 1.1 Especificar el límite entre Gestión de la Beca y Programas, la compatibilidad de eventos y las condiciones de corte.
- [ ] 1.2 Validar el inventario de rutas, trabajos y consumidores con las pruebas de los dos contextos.

## 2. Presupuesto remoto

- [x] 2.1 Implementar y probar los contratos de Programas para vincular la reserva idempotentemente y recuperar el monto liberado tras un timeout.
- [x] 2.2 Implementar en una ruta aislada de ensayo el intento persistente, la reserva HTTP y la compensación de una emisión duplicada. Verificar timeout después de confirmar la reserva, reintento y reversión en Compose.
- [x] 2.2.1 Recuperar automáticamente en el ensayo una emisión sin respuesta y una compensación sin respuesta, incluso si la oferta ganadora se revierte antes del reintento.
- [x] 2.3.1 Registrar la referencia a la carta, la bitácora y `OfertaEmitida` en el outbox en la misma transacción de confirmación en la ruta de ensayo. Mantener la entrega deshabilitada antes del corte.
- [ ] 2.3.2 Integrar las reglas completas de emisión, generación y almacenamiento de la carta, y la entrega autenticada a los consumidores desde el escritor definitivo.
  - [x] Verificar en Compose la generación del PDF de ensayo mediante una cuenta de servicio de Keycloak, la referencia en bitácora y outbox, el reintento y el borrado del archivo al revertir la reserva.

## 3. Ensayo de traslado

- [x] 3.0 Restaurar una copia de Programas y comprobar el inventario de origen. La copia del ensayo contiene una oferta Emitida y una Rechazada, ambas vinculadas a sus reservas, y no tiene eventos de Otorgamiento pendientes de despacho.
- [x] 3.0.1 Verificar la reversión presupuestaria de una emisión aislada con JWT real. Véase [resultado del ensayo](ensayo-de-emision.md).
- [x] 3.0.2 Copiar ofertas, compromisos, versiones y reservas a tablas temporales en la base de ensayo de Gestión, comparar las filas completas y comprobar la reversión de la transacción.
- [x] 3.0.3 Confirmar un lote de importación en el esquema de ensayo, validar su contenido desde otra conexión y revertir ese lote.
- [x] 3.1 Importar en una base aislada a las tablas de ofertas, compromisos y versiones de Gestión. Comparar filas completas y validar las referencias a las reservas del origen. Verificar un reintento y la reversión de una transacción con datos divergentes.
- [ ] 3.2 Ensayar el cambio a un único escritor y la reversión, con pruebas de aceptación, expiración y reemplazo en Compose.
  - [x] Verificar en una sola corrida de Compose la aceptación y el vencimiento sobre ofertas importadas, la emisión de reemplazo para un candidato de ensayo y la reversión del reemplazo. Conservar los sobres en el outbox de ensayo.
  - [x] Verificar en una sola corrida aislada de Compose que el outbox de Gestión entregue el vencimiento y la emisión del reemplazo con JWT, y que Evaluación cambie la misma postulación de `EnEspera` a `Propuesta` y luego a `Llamada`.
  - [x] Descargar la carta con el JWT del titular y revertir el reemplazo ya entregado, verificando que Evaluación restaure la propuesta por outbox y que Programas libere la reserva.
