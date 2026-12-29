# Verificación del traslado al 28 de diciembre de 2026

La decisión es continuar el traslado a Gestión de Becas. Esta revisión parte de `develop` en `375ebbf5`. El [ensayo del 28 de diciembre](ensayo-corte-retorno.md) verificó el cambio de escritor y el retorno con escrituras nuevas en un Compose aislado. El entorno compartido sigue pendiente de certificación conjunta.

## Qué comprueban las pruebas

| Alcance | Evidencia | Límite |
|---|---|---|
| RF-15, HU-34 y HU-36 | `ApiCartasDeEnsayoTests` prueba autorización, ruta estable, descarga y compensación. `EmitirSeleccionada_SinEnsayo_RecuperaLaCartaSinRepetirLaReserva` interrumpe el guardado con HTTP 503 después de reservar. | PostgreSQL aislado, respuestas HTTP controladas y almacenamiento local. |
| RF-15, HU-34 | `UnidadDeTrabajoYOutboxTests` comprueba el JWT de servicio hacia Programas. `ApiOfertasTests` cubre la cuenta incorrecta, la selección, el alcance del coordinador y la entrega duplicada. | Se verificó la llegada a Evaluación y Postulaciones en el clon con clientes de servicio locales. |
| RF-15 a RF-17, HU-34 a HU-38 | `fuentes.test.ts` verifica 13 operaciones con los dos valores de la bandera web, incluidas la bandeja de revisión, las descargas y el motivo de rechazo. | El cliente HTTP de prueba no comprueba la sesión real del portal. |
| RF-18, HU-39 | Se conserva la proyección de historial en Programas. La línea de tiempo de Gestión reconoce las cartas nuevas e históricas. | Conciliar en destino los titulares, los estados y los archivos importados. |

## Lote local importado

El 28 de diciembre se consultaron las bases locales de Compose en transacciones de solo lectura. Programas conserva cinco ofertas. Las dos de Gestión coinciden con el origen en identificadores de oferta, beca, programa, reserva y postulante, y en estado. Las dos reservas conservan la oferta original y el programa. Las tres ofertas fuera del lote permanecen en Programas, según las exclusiones documentadas en [las tareas del corte](tasks.md).

La única oferta aceptada en Gestión tiene una beca con la misma oferta, programa y titular. La reserva de Programas tiene origen `Beca` y señala ese mismo identificador de beca. No faltan compromisos exigidos. Ninguna de las dos referencias de carta usa la carpeta de ensayo. En Gestión no había envíos pendientes de `OfertaEmitida`, `OfertaAceptada`, `OfertaExpirada`, `OfertaRechazada`, `BecaOtorgada` o `BecaActivada`.

La comprobación cubre el lote existente. No acredita que las nuevas rutas estén desplegadas, que los archivos puedan descargarse ni que los saldos de todos los periodos estén conciliados.

## Orden para un entorno aislado

1. Restaurar copias de las bases y los documentos. Inventariar con [la consulta de origen](inventario-programas.sql) y conservar las huellas y los saldos. Drenar operaciones y mensajes pendientes antes de cambiar de escritor. Las emisiones anteriores sin rol persistido se deben conciliar por separado.
2. Actualizar primero Programas. El receptor anterior responde 200 a tipos desconocidos. Confirmar `GESTION_BECAS_PROGRAMAS_CLIENT_ID` para los eventos y `GESTION_BECAS_PRESUPUESTO_CLIENT_ID` para las reservas y cartas. Revisar las credenciales, audiencias y destinos de Evaluación y Postulaciones. Para el resultado de la postulación se usa `AREA1_CICLOS_URL`.
3. Pausar la escritura de Programas con `Otorgamiento__EscrituraPausada=true`. Mantener Gestión detenida hasta completar las comparaciones de ofertas, compromisos, versiones, reservas, becas aceptadas y archivos. Los documentos de `cartas/ensayo/` requieren revisión y migración antes de deshabilitar el ensayo en Programas. Conservar las cartas históricas de `cartas/{programaId}/`.
4. Con ambos ensayos deshabilitados, verificar en Gestión `GESTION_BECAS_PRESUPUESTO_URL`, `GESTION_BECAS_PROGRAMAS_EVENTOS_URL`, los destinos de Administración y Evaluación, sus clientes de servicio y `GESTION_BECAS_OTORGAMIENTO_ACTOR_ID`. Solo tras la conciliación habilitar `Otorgamiento__EscritorHabilitado=true` en Gestión. Reconstruir la web con `NEXT_PUBLIC_OTORGAMIENTO_EN_GESTION=true`.
5. Emitir una selección nueva. Gestión debe guardar la carta en `cartas/gestion/{programaId}/{ofertaId}.pdf` y el evento en la misma confirmación local que la oferta. Programas recibe el evento, retira la selección y conserva el identificador en su outbox para los consumidores. Revisar los dos outbox y los estados finales de los consumidores.
6. Probar aceptación con y sin compromiso, rechazo de oferta, vencimiento, reemplazo y revisión del compromiso con rechazo y nueva versión. Verificar la cuenta titular, el 403 de otro coordinador y la activación con el mismo identificador. Verificar también el aviso de compromisos vencidos antes de retirar los trabajos antiguos. Registrar evidencia por HU en la certificación.

## Reversión

Detener las escrituras de Gestión y comparar los cambios posteriores a la instantánea. La compensación de una oferta pública antes del primer intento de entrega puede borrar únicamente su carta de Gestión. Después de intentar publicar, la API conserva la oferta y devuelve conflicto para evitar dejar el resultado de Postulaciones y la bandeja en desacuerdo. El ensayo anterior de reversión de reemplazo no acredita este recorrido. Conciliar las entregas en los consumidores, reservas y archivos y repetir las comparaciones antes de reactivar Programas. Nunca habilitar ambos escritores al mismo tiempo.
