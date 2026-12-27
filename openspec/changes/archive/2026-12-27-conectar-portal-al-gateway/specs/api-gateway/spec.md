# Spec Delta

## ADDED Requirements

### Requirement: Deduplicación de encabezados CORS y exposición de encabezados de respuesta

El Gateway MUST eliminar los encabezados `Access-Control-*` devueltos por los clusters destino antes de responder al cliente para emitir un único conjunto CORS autorizado, y MUST exponer `Content-Disposition` y `X-Correlation-Id`.

#### Scenario: Backend con CORS propio no duplica encabezados

- **WHEN** un backend destino responde a una petición con origen permitido incluyendo sus propios encabezados `Access-Control-Allow-Origin` y `Access-Control-Allow-Credentials`
- **THEN** el Gateway entrega la respuesta con un único `Access-Control-Allow-Origin` y un único `Access-Control-Allow-Credentials` emitidos por la política `PortalWeb`

#### Scenario: Respuesta con descarga expone Content-Disposition y correlación

- **WHEN** un backend devuelve una respuesta de descarga con `Content-Disposition` a través del Gateway
- **THEN** `Access-Control-Expose-Headers` incluye `Content-Disposition` y `X-Correlation-Id` para que el navegador pueda leer ambos encabezados

### Requirement: Enrutamiento de la búsqueda pública de postulantes para HU-79 manteniendo bloqueo interno

El Gateway MUST enrutar `GET /api/postulaciones/postulantes/buscar` hacia `/postulantes/buscar` en el cluster `postulaciones` preservando `Authorization`, y MUST continuar rechazando con `404 Not Found` cualquier solicitud a `/api/postulaciones/internos/postulantes/buscar`.

#### Scenario: Búsqueda pública llega al cluster de Postulaciones sin prefijo

- **WHEN** un cliente envía `GET /api/postulaciones/postulantes/buscar?termino=V-123` con `Authorization: Bearer <token>` a través del Gateway
- **THEN** YARP reenvía la petición a `/postulantes/buscar?termino=V-123` en `postulaciones` conservando `Authorization`

#### Scenario: Ruta interna de búsqueda sigue bloqueada en el borde

- **WHEN** un cliente solicita `GET /api/postulaciones/internos/postulantes/buscar?termino=V-123` a través del Gateway
- **THEN** el Gateway responde `404 Not Found` sin reenviar la solicitud al backend
