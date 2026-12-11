# Ensayo de emisión y reversión en Compose

Gestión de la Beca usó una base PostgreSQL aparte. El solicitante y el servicio de Gestión de la Beca obtuvieron JWT de Keycloak para sus llamadas. Se creó un programa sintético de 2.000 con dos cupos.

| Operación | Resultado observado |
|---|---|
| Emitir por 500 | Gestión confirmó la reserva `0a976454-a846-44ad-b262-ee45756471fe`. |
| Reintentar la emisión | Devolvió la misma reserva y mantuvo 500 comprometidos. |
| Emitir otra oferta para la misma postulación | La segunda reserva se compensó y el programa mantuvo un solo cupo ocupado. |
| Revertir y repetir la reversión | Quedaron 2.000 disponibles, 0 comprometidos y los dos cupos libres. Las dos reservas quedaron Liberadas. |

La prueba ejercitó la reversión presupuestaria de la ruta aislada. El ensayo del corte de las rutas públicas y de la migración histórica sigue abierto.

En una segunda ejecución, un proxy de prueba retuvo la primera respuesta después de confirmar la reserva remota. Gestión devolvió 503 y Programas mantuvo 500 comprometidos. El reintento confirmó la misma reserva y la reversión repuso los 2.000 y los dos cupos.

En una tercera ejecución, Hangfire recuperó la emisión sin otro PUT. También recuperó una compensación cuya respuesta se perdió después de liberar la reserva. Entre ambos intentos se revirtió la oferta ganadora. La oferta duplicada permaneció compensada, con 0 comprometidos, 2.000 disponibles y dos cupos libres.

## Copia temporal de datos

El [ensayo de datos](ensayar-datos.py) importó en una transacción temporal 5 ofertas, 5 reservas, 1 compromiso aprobado y 1 versión de su documento. Comparó las filas completas, comprobó las referencias y verificó que la reversión eliminara las tablas temporales. El SHA-256 de la instantánea sintética fue `36906b43b5884e83158b3fe982d9a9a6f57e503b9475e72a1c0c65bd3b58574c`.

La copia conserva identificadores, estados y referencias a documentos. El cambio de las rutas públicas queda pendiente.

Al repetir el ensayo con un respaldo restaurado de Programas, el lote persistido incluyó dos ofertas aceptadas, dos emitidas, una rechazada, cinco reservas, un compromiso aprobado y una versión. La lectura desde otra conexión coincidió con la instantánea y la reversión dejó el lote vacío. El inventario no detectó referencias incoherentes. Encontró seis mensajes pendientes en Programas: tres `OfertaEmitida` cuyo último intento falló al resolver `postulacion:8080`, y dos `OfertaAceptada` y un `CompromisoAprobado` que registraron configuración o credenciales faltantes de `PROGRAMAS_GESTION_BECAS`. Hay que conciliar su entrega por identificador con cada consumidor antes de habilitar el nuevo escritor.

Al levantar Postulaciones y configurar la cuenta local de Programas en Keycloak, el outbox entregó automáticamente una de las dos aceptaciones. La otra quedó pendiente porque Gestión no pudo resolver el periodo académico y devolvió 503. El compromiso relacionado quedó pendiente porque la beca aún no existía en Gestión. Las tres emisiones antiguas recibieron 404 de Postulaciones. Se conservaron los cinco mensajes pendientes para su conciliación.

Se verificó que los tres programas correspondían a ensayos, que las tres postulaciones no existían en Postulaciones y que el periodo de la aceptación tampoco existía en Calendario. Los cinco mensajes sintéticos se archivaron íntegros en `conciliacion_de_ensayo.eventos` de la base local, con su motivo. El outbox quedó sin pendientes de esos tipos. El archivo conserva el identificador, la carga y los metadatos originales para una eventual restauración y mantiene el campo de envío sin confirmar.

Con `--exigir-outbox-conciliado`, el importador rechazó el respaldo anterior y aceptó el respaldo conciliado. En el esquema de ensayo verificó las mismas cinco ofertas, cinco reservas, un compromiso y una versión, y revirtió el lote. La opción consulta el outbox y las filas en la misma instantánea.

La migración `OfertasYCompromisos` creó las tablas relacionales de Gestión. Con `--tablas-de-dominio` se importaron en una base aislada dos ofertas aceptadas, dos emitidas, una rechazada, un compromiso aprobado y una versión de documento. Las cinco reservas se contrastaron en el origen, donde siguen contabilizadas. Repetir la importación conservó los conteos. Un lote con una versión divergente y una oferta adicional falló y se revirtió completo. Las rutas públicas de escritura siguen en Programas.

## Ensayo con un escritor por vez

En el programa de prueba `ba3a167e-4383-41f3-86e6-d2756e89aade`, Gestión de la Beca registró la emisión de ensayo `3fdf9dfa-da14-48e1-9054-92a017ec0441`. El clon de Programas retomó la escritura después de la compensación y quedó con una oferta. En la base de Gestión, la emisión de ensayo quedó `Compensada`, con su bitácora histórica y el mensaje pendiente retirado.

Se repitió en Compose el ensayo de emisión con carta, compensación y reanudación de Programas. En la copia conciliada también se verificó que repetir una reserva de renovación de 100 conserva su identificador y que repetirla con 101 devuelve 409. El productor de solicitudes y aprobaciones de renovación sigue pendiente en HU-56 y HU-57.

## Respuestas y reemplazo sobre las tablas importadas

En la corrida del 11 de diciembre se verificó la descarga del PDF por el titular y el 404 para otro postulante. Evaluación llevó al candidato de 900 de `Propuesta` a `Llamada` tras la emisión del reemplazo. Gestión revirtió el reemplazo, liberó sus 900 y despachó `OfertaRevertida` por JWT. Evaluación devolvió al mismo candidato a `Propuesta` y conservó el presupuesto de 1.200 que justificaba esa propuesta. Se repitió el comando de reversión y el outbox registró una sola entrega del evento `af1a7330-7ddb-4a29-9a1b-2f76cba5935d`.

Una corrida de Compose importó cinco ofertas en una base aislada de Gestión. Al aceptar una oferta importada, Programas vinculó su reserva al mismo `becaId` en el reintento y Gestión rechazó un intento con otro becario. Para el caso de vencimiento se adelantó la fecha límite de otra oferta exclusivamente en el clon. Gestión liberó 1.200 una sola vez y rechazó una aceptación posterior. La ruta de reemplazo usó un candidato sintético del mismo ciclo, guardó un PDF y reservó 900 en el clon de Programas. La reversión retiró el reemplazo y su mensaje pendiente y liberó sus 900 en forma idempotente. Los sobres de aceptación y vencimiento quedaron pendientes de despacho.

En una corrida posterior se activó el destino JWT para una copia de Evaluación. En el ciclo `96c3778e-c72d-48af-8469-a06eb9fd7cf6`, Hangfire entregó el vencimiento `6e298f0f-3381-4468-b84a-8a857a922a20` con una liberación de 1.200. La postulación de 900 pasó a `Propuesta` y la de 1.350 siguió `EnEspera`. Tras emitir el reemplazo mediante el comando de Gestión, Hangfire entregó `8f9874c2-ba70-472b-ac80-e3972a19fdd8` y la misma postulación de 900 pasó a `Llamada`. Los dos sobres quedaron confirmados en el outbox. No se llamó directamente al receptor de Evaluación desde el ejecutor de pruebas.

En otro arranque aislado, la tarea de Gestión detectó la oferta vencida y el outbox entregó `24c7fa9a-75ec-4148-8da4-9df1b62531c6` sin invocar la ruta de vencimiento. El reemplazo de ensayo produjo `05b2a401-c038-41fe-aa79-d251c458a7a8` y la postulación pasó a `Llamada`. En la misma corrida, el titular consultó y rechazó otra oferta por las rutas públicas de Gestión y recuperó 1.200 al repetir el rechazo. Un postulante distinto recibió 404. La reversión local del reemplazo ya entregado respondió 409 para conservar la coherencia con Evaluación.
