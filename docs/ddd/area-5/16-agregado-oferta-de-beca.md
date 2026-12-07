# 16 · Agregado Oferta de Beca

`OfertaDeBeca` representa el beneficio ofrecido a una postulación seleccionada. Conserva referencias a programa, ciclo, postulante, universidad, carrera y periodo. Guarda la cobertura y el costo aplicados, monto, duración, condiciones, plazo, exigencia de compromiso, carta y referencia de reserva.

| Operación | Condiciones y resultado |
|---|---|
| Emitir · HU-34 | Coordinador habilitado, selección vigente, doble beneficio verificado, carta guardada y reserva efectiva. Nace Emitida y publica `OfertaEmitida` |
| Aceptar · HU-35 | Titular, antes o en el límite de respuesta, revalidación de la regla B. Queda Aceptada y se coordina becario, vinculación, otorgamiento y compromiso |
| Rechazar · HU-35 | Titular y dentro del plazo. Queda Rechazada y publica el resultado |
| Expirar · HU-36 | El proceso toma una oferta Emitida después del plazo. Queda Expirada y publica el resultado una sola vez |

**INV-OFE-01 y 02.** La carta y la reserva son requisitos de emisión. Cada postulación tiene a lo sumo una oferta Emitida o Aceptada.

**INV-OFE-03 a 09.** Solo el titular responde dentro del plazo. La regla B impide aceptar y conserva el estado Emitida. Una oferta ya resuelta conserva su resultado. Expirada y Rechazada son estados distintos. El plazo se computa al cierre del día que corresponda según Programas y la hora del servidor.

Programas custodia cupo y presupuesto. La aplicación coordina la reserva y, al confirmar la oferta, guarda cambio, bitácora y outbox. Los eventos de rechazo y expiración activan las políticas de Programas y Evaluación. La aceptación conserva un `becaId` estable y coordina la vinculación según D12. Ver [consistencia](12-consistencia-y-concurrencia.md).
