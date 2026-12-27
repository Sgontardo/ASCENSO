# api-gateway Specification

## Purpose

Puerta de entrada única con YARP (Reverse Proxy) para los 8 microservicios y los 3 hubs SignalR, con bloqueo defensivo de la superficie interna/M2M/OTP, CORS con credenciales para el portal y correlación de solicitudes.

## Requirements

### Requirement: Enrutamiento unificado de los 8 microservicios y hubs SignalR en YARP

El Gateway `Ascenso.Gateway.Api` MUST enrutar con YARP los prefijos `/api/*` y los hubs `/hubs/notificaciones`, `/hubs/consultas` y `/hubs/indicadores` hacia sus 8 clusters, aplicando `PathRemovePrefix` en `/api/postulaciones` y reenviando intacta la cabecera `Authorization`.

#### Scenario: Enrutamiento de los 8 clusters y preservación de Authorization

- **WHEN** un cliente envía peticiones HTTP con `Authorization: Bearer <token>` a cualquiera de los 8 prefijos `/api/*` o a `/hubs/*`
- **THEN** YARP las reenvía al cluster correspondiente preservando `Authorization`, y `/api/postulaciones/convocatorias` llega como `/convocatorias`

### Requirement: Bloqueo defensivo de rutas internas y M2M en el borde del Gateway

El Gateway MUST rechazar con `404 Not Found` antes de alcanzar YARP toda solicitud dirigida a `/internos/*`, `/integracion/*`, `/api/postulaciones/internos/*`, `/api/postulaciones/integracion/*` o `/api/identidad/otp/*` (con o sin barra final, insensible a mayúsculas).

#### Scenario: Acceso bloqueado a superficie interna

- **WHEN** un cliente solicita `/internos/eventos`, `/integracion/eventos`, `/api/postulaciones/internos/postulantes/buscar` o `/api/identidad/otp/emitir` a través del Gateway
- **THEN** el Gateway responde `404 Not Found` sin reenviar la solicitud a ningún backend

### Requirement: Correlación, CORS para SignalR y endpoint de salud del Gateway

El Gateway MUST propagar o generar `X-Correlation-Id` en cada request/response, habilitar CORS `PortalWeb` con credenciales para orígenes configurados y cabeceras SignalR, y exponer `GET /salud` con estado `200 OK` listando los 8 clusters.

#### Scenario: Correlación, preflight CORS y salud

- **WHEN** se consulta `GET /salud`, o se envía un `OPTIONS` con `Origin: http://localhost:3000` y `X-SignalR-User-Agent`
- **THEN** `/salud` devuelve `200 OK` con los 8 clusters y `X-Correlation-Id`, y el preflight devuelve los encabezados CORS permitiendo credenciales

### Requirement: Contenedorización en Docker Compose y ejecución en CI

El repositorio MUST incluir `src/Gateway/Dockerfile`, activar el servicio `gateway` (`:5000`) en `docker-compose.yml`, documentar `GATEWAY_PORT` y `GATEWAY_CORS_ORIGENES` en `.env.example` y agregar `Gateway` a la matriz `backend` de `.github/workflows/ci.yml`.

#### Scenario: Build, Compose y prueba del contenedor real

- **WHEN** se ejecutan `docker compose config --quiet`, `docker build -f src/Gateway/Dockerfile src/Gateway` y se consulta el contenedor publicado en `:5000`
- **THEN** `GET http://localhost:5000/salud` responde `200 OK` y `POST http://localhost:5000/internos/eventos` responde `404 Not Found`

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
