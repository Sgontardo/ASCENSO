# Ensayo del corte y el retorno en el clon

Ensayo del 28 de diciembre de 2026 en el Compose aislado `ascenso-corte-28dic`, con bases propias.

Este registro se escribió después del ensayo. Procede de consultas de solo lectura a las bases `ascenso_seguimiento` (Gestión) y `ascenso_programas` del clon. Describe el estado que quedó guardado. No sustituye las capturas ni los registros de la corrida. Las horas son UTC del 29 de diciembre.

## Escrituras en Gestión durante el corte

Ciclo del ensayo: `c20cc74b-9f27-515e-9c76-a29fae2ac284`. La oferta `170a8626-0b60-4f07-8038-82bb73f777dc` se emitió en Programas a las 01:13 y se aceptó en Gestión a las 01:25. Su beca `bc5e8166-b12b-4bed-8221-319f76845cf3` quedó Activa.

Gestión emitió otras cuatro ofertas, con la carta en `cartas/gestion/`:

| Oferta | Emitida | Resultado en Gestión |
|---|---|---|
| `c1bc6418-9a62-4e4e-87bd-9f3acffdbe4c` | 01:25:37 | Rechazada, reserva liberada |
| `e545c6ad-3f78-4590-bc25-0413394f7a5e` | 01:25:55 | Expirada, reserva liberada |
| `a801a088-5c9f-49ba-b36b-a2d8d158000d` | 01:27:37 | Emitida, sin respuesta al volver a Programas |
| `89eefbbe-a536-41c5-89dd-78c76b71a8cb` | 01:27:41 | Aceptada. Compromiso con dos versiones, un rechazo y una aprobación. Beca `5758604d-0d2a-4b1b-8409-11b3501d1263` Activa |

Todos los mensajes del outbox de Gestión figuran procesados. Las cuatro emisiones aparecen también enviadas en el outbox de Programas con el mismo identificador.

## Retorno a Programas

El retorno usa [exportar-retorno.sql](exportar-retorno.sql) y [ensayar-retorno.sql](ensayar-retorno.sql).

- Las cuatro ofertas emitidas en Gestión existen en Programas con el mismo identificador, la misma beca y la misma ruta de carta.
- El compromiso `eb608981-ee4e-4120-83ba-312743cc15cf` conserva el estado Aprobado y sus dos versiones.
- Las becas `bc5e8166` y `5758604d` figuran Activas en el historial de Programas.
- Programas volvió a escribir después: emitió `8815ba34-c395-4627-baf9-f88be6274ad0` a las 01:35 y registró el rechazo de `a801a088` a las 01:37, con su reserva liberada. Por eso `a801a088` sigue Emitida en Gestión.
- El escritor y el ensayo de Gestión quedaron deshabilitados. Programas quedó con `Otorgamiento__EscrituraPausada=False`.

## Lo que este registro no acredita

- El recorrido en el navegador ni las respuestas HTTP de cada paso.
- El reemplazo desde la lista de espera. Su evidencia está en los ensayos anteriores de [las tareas](tasks.md).
- El entorno compartido. El clon tiene datos sintéticos.
