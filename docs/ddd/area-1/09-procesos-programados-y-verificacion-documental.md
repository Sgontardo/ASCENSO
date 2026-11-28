# 09 – Procesos programados y verificación documental

No hay un agregado separado de «verificación de elegibilidad»: en las HU el resultado se decide por **completitud documental**.

## Proceso 1: Abrir y cerrar ciclo (HU-03, HU-07)
| Paso | Acción |
|---|---|
| Apertura | Programado → Abierto → `CicloDePostulacionAbierto`. |
| Cierre | Abierto → Cerrado → `CicloDePostulacionCerrado`. |
| Paso a verificación | Cada postulación Recibida → En verificación (`PostulacionEnVerificacion`) y notificación con fecha de subsanación. |
| No enviadas | Las en preparación quedan sin efecto. |
| Resumen | Se notifica al coordinador el total (o que no hubo postulaciones). |

Retiradas no cambian. Es idempotente por `(cicloId, postulacionId)`: reintentar no duplica eventos ni notificaciones.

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
- Una por una, con bloqueo optimista, para no pisar retiros ni acciones del coordinador.
- Nunca cambia una postulación Recibida a En evaluación (RN-26).
