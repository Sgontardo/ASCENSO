## 1. Contratos

[Avance del 28 de diciembre y condiciones para repetir el corte](verificacion-traslado.md)

- [x] 1.1 Especificar el límite entre Gestión de la Beca y Programas, la compatibilidad de eventos y las condiciones de corte.
- [ ] 1.2 Validar el inventario de rutas, trabajos y consumidores con las pruebas de los dos contextos.

## 2. Presupuesto remoto

- [x] 2.1 Implementar y probar los contratos de Programas para vincular la reserva idempotentemente y recuperar el monto liberado tras un timeout.
- [x] 2.2 Implementar en una ruta aislada de ensayo el intento persistente, la reserva HTTP y la compensación de una emisión duplicada. Verificar timeout después de confirmar la reserva, reintento y reversión en Compose.
- [x] 2.2.1 Recuperar automáticamente en el ensayo una emisión sin respuesta y una compensación sin respuesta, incluso si la oferta ganadora se revierte antes del reintento.
- [x] 2.3.1 Registrar la referencia a la carta, la bitácora y `OfertaEmitida` en el outbox en la misma transacción de confirmación en la ruta de ensayo. Mantener la entrega deshabilitada antes del corte.
- [ ] 2.3.2 Integrar las reglas completas de emisión, generación y almacenamiento de la carta, y la entrega autenticada a los consumidores desde el escritor definitivo.
  - [x] Separar el PDF de Gestión de los archivos de ensayo, verificar el reintento tras un 503 y conservar actor y rol en bitácora.
  - [x] Probar la entrega autenticada de OfertaEmitida a Programas y el retiro idempotente de la bandeja con reenvío por outbox.
  - [x] Verificar en Compose la generación del PDF de ensayo mediante una cuenta de servicio de Keycloak, la referencia en bitácora y outbox, el reintento y el borrado del archivo al revertir la reserva.

## 3. Ensayo de traslado

- [x] 3.0 Restaurar una copia de Programas y comprobar el inventario de origen. La copia del ensayo contiene una oferta Emitida y una Rechazada, ambas vinculadas a sus reservas, y no tiene eventos de Otorgamiento pendientes de despacho.
- [x] 3.0.1 Verificar la reversión presupuestaria de una emisión aislada con JWT real. Véase [resultado del ensayo](ensayo-de-emision.md).
- [x] 3.0.2 Copiar ofertas, compromisos, versiones y reservas a tablas temporales en la base de ensayo de Gestión, comparar las filas completas y comprobar la reversión de la transacción.
- [x] 3.0.3 Confirmar un lote de importación en el esquema de ensayo, validar su contenido desde otra conexión y revertir ese lote.
- [x] 3.1 Importar en una base aislada a las tablas de ofertas, compromisos y versiones de Gestión. Comparar filas completas y validar las referencias a las reservas del origen. Verificar un reintento y la reversión de una transacción con datos divergentes.
- [x] 3.2 Ensayar el cambio a un único escritor y la reversión, con pruebas de aceptación, expiración y reemplazo en Compose. [Resultados del corte y el retorno en el clon](ensayo-corte-retorno.md).
  - [x] Verificar en una sola corrida de Compose la aceptación y el vencimiento sobre ofertas importadas, la emisión de reemplazo para un candidato de ensayo y la reversión del reemplazo. Conservar los sobres en el outbox de ensayo.
  - [x] Verificar en una sola corrida aislada de Compose que el outbox de Gestión entregue el vencimiento y la emisión del reemplazo con JWT, y que Evaluación cambie la misma postulación de `EnEspera` a `Propuesta` y luego a `Llamada`.
  - [x] Descargar la carta con el JWT del titular y revertir el reemplazo ya entregado, verificando que Evaluación restaure la propuesta por outbox y que Programas libere la reserva.

### Rutas públicas de Otorgamiento en Gestión

- [x] Verificar en Compose la emisión por la bandeja, la descarga de la carta y la aceptación por el titular. La beca sin compromiso nace Activa.
- [x] Verificar en Compose que la beca con compromiso nace Otorgada, que el titular carga el archivo y que el coordinador autorizado activa el mismo becaId al aprobar.
- [x] Verificar que los reintentos de aceptación y aprobación conservan el resultado y que Programas sigue como escritor en el Compose compartido.

Se usó Keycloak real, un período de Administración y dos selecciones sintéticas
en la bandeja del clon de Programas. Con la escritura antigua pausada en el clon
(HTTP 503), ambas ofertas se emitieron por la API de Gestión y sus titulares
descargaron el PDF y aceptaron la oferta.

| Caso | Beca | Resultado |
| --- | --- | --- |
| Sin compromiso | `f513d4f1-705b-49b7-9240-b469d71b1829` | Activa al aceptar, sin registro de compromiso |
| Con compromiso | `09d8f8bc-203f-4202-bad1-205c8327db9f` | Otorgada tras aceptar; Activa tras cargar y aprobar el compromiso, con el mismo ID |

Los reintentos conservaron el ID y el outbox registró una sola aceptación,
carga, aprobación y activación para el caso con compromiso. La prueba usó un
usuario de Keycloak con el rol Becario ya asignado y el almacenamiento de cartas
del ensayo en Programas. Programas siguió como escritor en el Compose compartido.

### Ensayo con rutas definitivas y alta del rol Becario

- [x] Verificar en un solo Compose el vencimiento por Hangfire, la propuesta en Evaluación, la emisión pública del reemplazo y su reversión operativa autenticada.
- [x] Verificar que Administración procese `OfertaAceptada` y que la misma cuenta de un postulante nuevo obtenga `Becario` en un JWT nuevo de Keycloak.

El despacho a Administración se configura con `GESTION_BECAS_ADMINISTRACION_EVENTOS_URL` y las variables `GESTION_BECAS_ADMINISTRACION_CLIENT_ID` y `GESTION_BECAS_ADMINISTRACION_CLIENT_SECRET`. Se utiliza el receptor existente de Administración. La reversión operativa en Gestión requiere el JWT de integración cuyo sujeto coincide con `GESTION_BECAS_OTORGAMIENTO_ACTOR_ID`.

La corrida del 11 de diciembre de 2026 usó un período real y datos sintéticos de bandeja y lista de espera. Se adelantó únicamente la fecha límite de la oferta del clon para que Hangfire ejecutara el vencimiento. El outbox comunicó los cambios sin reenvíos manuales.

- Oferta vencida por Hangfire: `d51526e1-f7c4-4541-a1d4-1ce5d8d271a3`. Postulación propuesta: `0eeb865b-53c6-4a6f-ac15-0a0afd9e6d39`.
- Reemplazo público: `5a464319-2f5b-414f-bf0f-e8f39112e89d`. Pasó a Llamada y la reversión operativa restauró la propuesta y liberó la reserva `05410f05-7b18-4894-904d-a9bb5d265084`.
- Alta en Keycloak: la cuenta de prueba partió con Postulante, aceptó la oferta `006e1743-f089-4fc8-892f-c650a386d7cf` y un JWT nuevo incluyó Becario. Administración usó su proveedor real en un clon con base separada.

### Verificación previa al corte del Compose compartido

- [x] Contrastar la instantánea de Programas en una transacción de ensayo. Coincidieron 5 ofertas, 5 reservas, 1 compromiso y 1 versión. Se verificó la reversión de la transacción.
- [x] Conciliar los cuatro mensajes del origen. Administración procesó los dos BecarioHabilitado y Comunicaciones registró los dos eventos de compromiso con los identificadores originales.
- [x] Preparar el destino compartido y verificar la consistencia de las becas de las ofertas ya aceptadas. El lote importado se volvió a comprobar el 28 de diciembre [en modo de solo lectura](verificacion-traslado.md#lote-local-importado).
- [ ] Conectar los consumidores web de Otorgamiento a Gestión y verificar todas sus operaciones, incluidas la bandeja y el rechazo de compromisos.
  - [x] Cubrir en Vitest las 13 operaciones HTTP de HU-34 a HU-38, con ambos escritores, JWT y motivo del rechazo. Falta ejecutar el recorrido completo en el navegador con los servicios activos.

Se aplicaron las migraciones aditivas de Gestión en el Compose compartido con
el escritor de Gestión deshabilitado. El proxy Web ya permite dirigir las rutas
disponibles a Gestión con `NEXT_PUBLIC_OTORGAMIENTO_EN_GESTION`. La bandeja de
revisión, las descargas de compromisos y su rechazo todavía necesitan paridad.

La oferta aceptada `9ed60e59-6a3c-48bc-a8d8-ad16fea8dd2e` referencia
`f98e75c6-ead0-4151-9108-6cd51bde5867`, un período ausente en Administración.
Un ensayo anterior suministró `2026-1` explícitamente en el evento sintético.
La importación del entorno compartido requiere recuperar el período y su
configuración a partir de los datos de origen.

La revisión de compromisos se verificó en Compose con Keycloak. Para la beca
`d3a69a2e-cfdb-4953-b07e-270fc16a2ca8` se descargó la plantilla, se comparó
el PDF firmado con sus bytes originales, se rechazó la primera versión,
se cargó la segunda y se aprobó. La beca se mantuvo Otorgada hasta la aprobación
y pasó a Activa conservando el identificador.

La importación con `--calendario` compara las filas y conserva sus IDs.
En el ensayo se usó una base de calendario aislada con el período sintético
`2026-1` para comprobar ambas becas. La segunda ejecución fue idempotente.
Contra Administración del Compose compartido, la validación abortó al detectar
el período ausente. El dato sintético permanece en el ensayo. Programas
conservó la escritura de Otorgamiento en el entorno compartido.

### Procedencia del período de la oferta de prueba

El programa de la oferta `9ed60e59-6a3c-48bc-a8d8-ad16fea8dd2e` se llama
«Ensayo de copia con compromiso da337b · Aceptación con compromiso».
El script original `preparar-compromiso-datos.py` crea ese escenario llamando
a `otorgamiento.py::preparar`, que usa `str(uuid4())` para el período y lo
reutiliza para el costo, el programa y la selección del ensayo.

Los respaldos `ascenso-programas-traspaso.dump`,
`ascenso-programas-conciliado.dump` y `ascenso-programas-respuestas.dump`
conservan el UUID de la oferta. Sus inventarios no incluyen la tabla de
períodos de Administración. El código `2026-1` se introdujo después en los
ensayos de renovación y solo está asociado al UUID en el calendario aislado
de pruebas. El origen del UUID queda identificado como sintético. La base
compartida conserva cero becas importadas y Programas sigue como escritor.

### Ensayo del lote con exclusión aprobada

Se importaron cuatro ofertas y una beca en `ascenso_seguimiento_ensayo_lote_final`,
con cuatro referencias presupuestarias verificadas. El reintento insertó
cero filas y la comparación devolvió el mismo SHA-256:
`49fe793f82ee6ba8b89951cfcff420a90fc5b21bf05733c3df90a4de731c30ca`.
La oferta sintética, su beca, compromiso y versión quedaron fuera del lote.
Su reserva sigue vigente en Programas por 1.200, sin desembolsos, y ocupa un cupo.

El ensayo detectó otras dos ofertas vigentes que se incluyeron en el lote
pero no podrían aceptarse por Gestión con el calendario compartido:

- `05e3210c-34a6-458a-8582-d6eaaac54d15` referencia el período ausente `5e374df9-a123-44a3-a43d-1819445bc59f`.
- `78e6e8be-d146-4119-87a7-9c987f51a69b` referencia el período ausente `8f7d149b-6061-4418-87fd-b4d20b199afd`.

También falta verificar la recuperación de las cartas históricas. Programas usa
almacenamiento local en el contenedor compartido y su carpeta de documentos
no existe en el contenedor activo. Se prepararon respaldos de las dos bases.
Los escritores del entorno compartido conservan su configuración anterior.

### Verificación del lote sin las ofertas vigentes de prueba

Los períodos de las ofertas `05e3210c-34a6-458a-8582-d6eaaac54d15` y
`78e6e8be-d146-4119-87a7-9c987f51a69b` provienen de las corridas de
«Ensayo de copia con compromiso» y «Prueba de bandeja». Ambas usan
`otorgamiento.py::preparar`, que genera el identificador del período con
`uuid4()`. Ninguno existe en Administración ni en el respaldo de su calendario.

El nuevo ensayo excluyó ambas ofertas vigentes y la beca sintética ya aprobada
para exclusión. Conservó la oferta histórica rechazada. Importó dos ofertas
y una beca con dos referencias a reservas. La segunda ejecución insertó cero
filas. Ambas comparaciones coincidieron.

No se encontraron las dos cartas originales en los contenedores revisados,
el volumen de documentos de pruebas ni los archivos locales examinados.
En el Compose compartido, con JWT de los titulares, ambos detalles respondieron
HTTP 200 y ambas descargas de carta respondieron HTTP 404. El lote se conservó
en el clon y no se cambió el escritor compartido.

### Recuperación de cartas y verificación previa al corte

Se regeneraron las cartas `341a2108-a7cf-4f79-b9fe-b8b977fc1ebd` y
`64cb2b3f-96d2-4e71-afd5-024c41ef45f9` con el generador de Programas y los
datos persistidos. Los tamaños (1.230 y 1.252 bytes) coinciden con los registros
originales. Ambas descargas devolvieron 200 en Programas y en Gestión sobre el
lote de ensayo, con bytes idénticos a los regenerados. Las cuentas de otros
titulares recibieron 404 en Gestión. Los PDF quedaron en el volumen
`ascenso_programas-documentos` para futuras recreaciones del contenedor.

La comprobación del portal detectó que su historial sigue consultando Programas.
Para la beca importada `0cb89ecd-3ccd-4110-a26b-ee7a5246c7f9`, Programas muestra
Otorgada y Gestión muestra Activa. La beca de ensayo
`d3a69a2e-cfdb-4953-b07e-270fc16a2ca8` también está Activa en Gestión y no
existe en el historial de Programas. Antes de cortar, el historial debe
recibir y conciliar los estados de Gestión, o consultar una fuente que los
exponga de forma consistente. Se mantuvo el escritor compartido en Programas.

### Conciliación del historial en el portal

El outbox de Gestión publica cambios de estado hacia Programas por su receptor
autenticado. La proyección crea la fila de historial aunque la primera entrega
sea una activación y conserva la activación si llega después el otorgamiento.
El importador compartido exige los dos escritores pausados y la huella del
lote verificado en ensayo.

El historial se consultó por el proxy del portal con JWT de Dirección y se
comparó con la base de Gestión. La beca importada
`0cb89ecd-3ccd-4110-a26b-ee7a5246c7f9` y las becas creadas por el portal en
Compose, `1cc5c409-cf69-4924-ac8b-32bc34813a09` sin compromiso y
`774144f3-f594-4b9a-a0c5-5f2a8e047c29` con compromiso, figuraron como Activa.

### Corte aplicado en el Compose compartido

Se respaldaron Programas y Gestión en `/tmp/ascenso-corte-3558d079db` del
contenedor PostgreSQL. Con los escritores pausados y el outbox de Programas
en cero, se cargó el lote de dos ofertas y una beca, con huella
`20ad98403cb1139eab734eebacc92b16a7c1c6a400ff16673f8fc2e466deda71`.
Las tres ofertas de prueba excluidas y sus reservas permanecen en el origen.
La beca importada figura Activa tanto en Gestión como en el historial del portal.

La comprobación del corte pasó por el portal compartido: ambos titulares
descargaron las cartas regeneradas y un intento autorizado de escribir en
Programas recibió HTTP 503 por escritura pausada. Gestión quedó con
`Otorgamiento__EscritorHabilitado=true`; Programas quedó con
`Otorgamiento__EscrituraPausada=true`. El portal escucha en el puerto 3000.

La configuración activa usa la superposición local
`ascenso-bandeja-compose/corte-compartido-validado.yaml` del directorio temporal
junto con las superposiciones de conciliación y migraciones y sus archivos de
entorno. Al recrear los servicios se debe utilizar esa configuración de Compose.
