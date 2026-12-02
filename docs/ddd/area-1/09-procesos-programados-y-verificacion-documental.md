# 09 – Procesos programados y verificación documental

No hay un agregado separado de «verificación de elegibilidad»: en las HU el resultado se decide por **completitud documental**.

## Proceso 1: Abrir y cerrar ciclo (HU-03, HU-07)
| Paso | Acción |
|---|---|
| Apertura | Programado → Abierto → `CicloDePostulacionAbierto`. |
| Cierre | Abierto → Cerrado. HU-03 registra el cambio en bitácora y Hangfire encola el procesamiento de las postulaciones. |
| Paso a verificación | Cada postulación Recibida → En verificación (`PostulacionEnVerificacion`) y notificación con fecha de subsanación. |
| No enviadas | En preparación → Sin efecto. Se registra `PostulacionSinEfecto` con actor Sistema. |
| Resumen | Una vez procesadas todas, el ciclo guarda los totales y publica `CicloDePostulacionCerrado`. Solo indica que no hubo envíos cuando el total recibido es cero. |

Hangfire reencola ciclos Cerrados pendientes cada minuto. Se toman lotes de hasta 200 postulaciones con una transacción y un bloqueo de fila por postulación (RD-124). Retiradas no cambian. Al reanudar, el resumen cuenta las transiciones ya registradas, incluso si una postulación avanzó a otra etapa. El flag `cierreProcesado` y el evento de resumen se confirman juntos (RD-131).

## Proceso 2: Vencimiento de subsanación (HU-10)
Se ejecuta cuando vence la fecha límite del ciclo, sobre cada postulación En verificación.

| Condición | Resultado |
|---|---|
| Cada obligatorio con versión vigente Cargada o Aprobada | **En evaluación** (`PostulacionEnEvaluacion`), notifica al postulante. |
| Algún obligatorio falta o está Rechazado sin reemplazo | **No elegible** con motivo «Documentación incompleta» y lista de documentos (`PostulacionNoElegible`). |
| Obligatorio Cargado sin revisar | Cuenta como presente; se avisa al coordinador cuáles pasaron sin revisión. |
| Retirada | No se procesa. |

No se verifica promedio, ingreso ni otro criterio; eso lo considera el comité. Al final se notifica al coordinador cuántas pasaron y cuántas quedaron No elegibles.

## Proceso 3: Subsanación reabierta (HU-11 FA-1)
Al reabrir con fecha propia, se programa la misma verificación de completitud solo para esa postulación al vencer su fecha.

## Política de dominio
`PoliticaCompletitudDocumental.evaluar(Postulacion, DocumentosRequeridos)` es pura y devuelve `Completa` o `Incompleta(lista)`.

## Garantías
- Cada ejecución es reanudable y procesa solo lo pendiente.
- Una por una, con el mismo bloqueo de fila del envío y del retiro (HU-13). Una confirmación de retiro desde Recibida comprueba el estado de origen bajo ese bloqueo.
- Nunca cambia una postulación Recibida a En evaluación (RN-26).
