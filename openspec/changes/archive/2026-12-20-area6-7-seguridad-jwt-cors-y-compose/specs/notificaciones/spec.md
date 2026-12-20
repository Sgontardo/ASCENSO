# Spec Delta

## ADDED Requirements

### Requirement: Política CORS con credenciales para SignalR en Comunicaciones
La política CORS de `Ascenso.Comunicaciones` para los orígenes permitidos del portal MUST autorizar credenciales (`Access-Control-Allow-Credentials: true`) y los encabezados `Authorization`, `Content-Type`, `X-Correlation-Id`, `X-Requested-With` y `X-SignalR-User-Agent` en `/hubs/notificaciones` y `/hubs/consultas`, y MUST NOT habilitar orígenes no autorizados. (RF-29, RF-32, CA-62.4, CA-65.2)

#### Scenario: Preflight CORS desde el origen del portal hacia un hub
- **GIVEN** el origen permitido `http://localhost:3000`
- **WHEN** el navegador envía `OPTIONS /hubs/notificaciones/negotiate` o `OPTIONS /hubs/consultas/negotiate` con encabezados SignalR
- **THEN** la respuesta incluye `Access-Control-Allow-Origin: http://localhost:3000`, `Access-Control-Allow-Credentials: true` y permite los encabezados solicitados

#### Scenario: Origen no autorizado rechazado en CORS
- **GIVEN** un origen externo no incluido en `Cors:OrigenesPermitidos`
- **WHEN** envía una solicitud preflight CORS hacia un hub
- **THEN** la respuesta no incluye `Access-Control-Allow-Origin` ni autoriza credenciales
