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
