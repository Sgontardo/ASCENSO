## Contrato y persistencia

Evaluación conserva los cuerpos de `RankingEmitido` y `PostulanteDeListaDeEsperaPropuesto` y los despacha por su outbox a `POST /internos/eventos` de Programas. La conexión dedicada usa el rol `Integracion` y la audiencia `programas-api`.

Cuando el evento no trae el detalle completo, Programas consulta `GET /integracion/postulaciones/{id}/datos-de-seleccion` con el cliente de servicio que ya usa para Postulaciones. Postulaciones requiere el rol `ServicioInterno` y el cliente configurado en `POSTULACIONES_PROGRAMAS_CLIENT_ID`. El endpoint usa los datos de la copia de perfil recibida y el periodo del ciclo, y evita enviar documentos. Programas contrasta los identificadores de la respuesta con los del evento. Ante un error de consulta, la transacción del receptor no registra el evento como procesado y el emisor puede reintentar.

## Configuración de la integración

- En Evaluación, configurar `EVALUACION_PROGRAMAS_EVENTOS_URL` con la ruta completa del receptor y usar las variables `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET` para su cuenta de servicio.
- En Programas, `AREA1_CICLOS_URL` debe apuntar a la URL base de Postulaciones. Las variables `PROGRAMAS_POSTULACIONES_CLIENT_ID` y `PROGRAMAS_POSTULACIONES_CLIENT_SECRET` identifican la cuenta que consulta ese servicio.
- En Postulaciones, configurar `POSTULACIONES_PROGRAMAS_CLIENT_ID` con el mismo identificador de cliente y usar la audiencia de su propia API. Las credenciales se configuran fuera del repositorio.
