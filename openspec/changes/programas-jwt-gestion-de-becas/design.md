## Context

Programas ya despacha eventos transaccionales por outbox y usa credenciales de servicio para Postulaciones. Gestión de Becas recibirá el mismo sobre que los demás consumidores en `POST /internos/eventos`.

## Decisions

- Configurar la URL completa en `PROGRAMAS_GESTION_BECAS_EVENTOS_URL` y las credenciales en `PROGRAMAS_GESTION_BECAS_CLIENT_ID` y `PROGRAMAS_GESTION_BECAS_CLIENT_SECRET`. Usar el realm configurado en Programas y un cliente confidencial con cuenta de servicio, rol `Integracion` y audiencia `gestion-becas-api` o la que use el receptor. [Cuenta de servicio de Keycloak](https://www.keycloak.org/docs/26.0.8/server_admin/#_service_accounts)
- Solicitar el token con `client_credentials`. Agregar `Authorization: Bearer` por solicitud y usar un cliente HTTP sin redirecciones para esta integración. El cliente y la audiencia permanecen separados de las credenciales de Postulaciones.
- Excluir la URL dedicada de la lista de destinos generales para evitar un envío anónimo o duplicado al mismo receptor. Al dejar vacía la URL dedicada, se mantiene el enrutamiento existente.
- Conservar el sobre, `eventoId`, correlación y contenido del outbox. Si Keycloak o el receptor falla, el despachador conserva el evento pendiente con el mismo `eventoId` para reintentar.
