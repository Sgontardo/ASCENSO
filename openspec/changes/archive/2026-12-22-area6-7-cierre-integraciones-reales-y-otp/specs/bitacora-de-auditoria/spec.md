## ADDED Requirements

### Requirement: Exposición del contrato D8 de línea de tiempo consolidada de beca
`Ascenso.Reporteria` SHALL expose `GET /internos/becas/{becaId}/linea-de-tiempo` protected by `PoliticaServicioInterno` (audience `reporteria-api`) and optional `REPORTERIA_D8_CLIENT_ID` `azp` matching. Responses MUST follow the HU-61 D8 schema (`becaId`, `completa`, `registros[]`) ordered chronologically and MUST NOT expose `datos`, `justificacion`, `actorNombre`, or bank data (RD-25).

#### Scenario: Servicio autorizado obtiene línea de tiempo de la beca sin campos sensibles
- **WHEN** un cliente M2M autorizado con rol `Integracion` consulta `GET /internos/becas/{becaId}/linea-de-tiempo`
- **THEN** Reportería responde `200 OK` con `completa: true` y los registros ordenados por `OcurridoEn` y `Secuencia`, incluyendo solo los campos permitidos por D8

#### Scenario: Acceso denegado o identificador inválido en contrato D8
- **WHEN** la solicitud llega sin JWT (`401`), con rol humano o `azp` distinto de `REPORTERIA_D8_CLIENT_ID` (`403`), o con `becaId` igual a `Guid.Empty` (`400`)
- **THEN** Reportería rechaza la solicitud sin exponer registros de auditoría

### Requirement: Autenticación M2M en consultas de autorización de Reportería
`AutorizacionHttp` in `Ascenso.Reporteria` MUST attach OAuth2 `client_credentials` Bearer tokens using `REPORTERIA_ADMINISTRACION_CLIENT_ID` and `REPORTERIA_ADMINISTRACION_CLIENT_SECRET`, invalidating cached tokens on `401` and failing closed outside `Development` when credentials are missing.

#### Scenario: Consulta de autorización envía token M2M e invalida ante 401
- **WHEN** `AutorizacionHttp` consulta `/internos/autorizacion/contexto/{usuarioId}` y recibe `401` en el primer intento
- **THEN** Reportería envía el token Bearer obtenido de Keycloak, invalida la entrada de caché tras el `401` y renueva el token en la siguiente llamada
