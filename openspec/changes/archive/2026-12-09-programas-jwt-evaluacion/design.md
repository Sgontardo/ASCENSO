## Decisions

- Reutilizar el destino autenticado con una lista explícita de eventos y un prefijo de credenciales por receptor. Para Evaluación, usar `PROGRAMAS_EVALUACION_EVENTOS_URL`, `PROGRAMAS_EVALUACION_CLIENT_ID` y `PROGRAMAS_EVALUACION_CLIENT_SECRET` con `OfertaRechazada`.
- Usar una cuenta de servicio de Keycloak con rol `Integracion` y audiencia `evaluacion-api`. Adjuntar el JWT solo a la solicitud para Evaluación. Si la URL dedicada figura entre los destinos generales, asignar esa URL al publicador autenticado.
- Conservar `eventoId`, ciclo, monto y demás contenido del outbox. El trabajo recurrente confirma la entrega tras recibir una respuesta exitosa. Si falla, reintenta el mismo evento.
- En Compose, validar el candidato seleccionado y el caso cero con el servicio de Evaluación, PostgreSQL y JWT de Keycloak. Observar `enviado_en` como evidencia de entrega automática.
