## ADDED Requirements

### Requirement: Resolución HTTP de contactos de usuarios internos en Administración
Fuera del modo simulado de `Development`, `Ascenso.Comunicaciones` MUST resolver destinatarios de tipo `Usuario` con `GET /internos/usuarios/{id}/contacto`, JWT M2M (`comunicaciones-administracion`) y caché corta configurable. Un `404` MUST devolver lista vacía sin cachear; fallos `401`/`403`/`5xx` o timeout MUST devolver `Integracion.DirectorioDeDestinatariosNoDisponible`. El modo simulado MUST rechazarse fuera de `Development`. (RF-29, HU-62, RD-25)

#### Scenario: Contacto de usuario resuelto por HTTP con JWT M2M y caché corta
- **GIVEN** un cliente configurado con `COMUNICACIONES_ADMINISTRACION_URL`, credenciales M2M y caché corta basada en `IReloj`
- **WHEN** se resuelve el mismo `Usuario` dos veces dentro del TTL y una tercera vez después de expirar
- **THEN** las llamadas envían `Authorization: Bearer` con token de `client_credentials`, la segunda consulta reutiliza la caché sin llamar a HTTP y la tercera vuelve a consultar Administración

#### Scenario: Usuario inexistente devuelve lista vacía sin bloquear reintentos
- **GIVEN** que Administración responde `404 Not Found` para un `usuarioId`
- **WHEN** se resuelve ese destinatario
- **THEN** el adaptador devuelve éxito con lista vacía y no cachea el resultado negativo

#### Scenario: Error HTTP o timeout devuelve error de integración para reintentar
- **GIVEN** que Administración responde `401`, `403`, `500` o excede el timeout
- **WHEN** se resuelve un destinatario `Usuario`
- **THEN** el adaptador devuelve `Integracion.DirectorioDeDestinatariosNoDisponible` sin cachear el error para que el evento permanezca reintentable en la bandeja

#### Scenario: Directorio simulado se rechaza al arrancar fuera de Development
- **GIVEN** el entorno `Production` con `DirectorioDeDestinatarios:UsarSimulado=true`
- **WHEN** arranca `Ascenso.Comunicaciones.Api`
- **THEN** el arranque falla con excepción impidiendo usar contactos simulados
