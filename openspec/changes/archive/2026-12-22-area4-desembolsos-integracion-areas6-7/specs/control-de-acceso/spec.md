## ADDED Requirements

### Requirement: Autenticación M2M de Desembolsos hacia Administración
`Ascenso.Desembolsos` MUST adjuntar JWT `client_credentials` (`DESEMBOLSOS_IDENTIDAD_CLIENT_ID` y `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET`) al invocar `/api/identidad/otp/emitir`, `/api/identidad/otp/validar` y `/internos/autorizacion/contexto/{usuarioId}` en Administración. No MUST reintentar `emitir` ni `validar` y MUST mapear `401`/`403` a `Otp.ServicioNoDisponible`.

#### Scenario: Emisión y validación OTP con token M2M y rechazo 401/403
- **GIVEN** credenciales `DESEMBOLSOS_IDENTIDAD_CLIENT_ID` y `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET` configuradas
- **WHEN** `ServicioOtpIdentidad` invoca `emitir` o `validar`
- **THEN** adjunta `Authorization: Bearer` obtenido de Keycloak sin reintentar la llamada
- **AND** si Administración responde `401` o `403`, devuelve `Otp.ServicioNoDisponible` y nunca `Otp.Incorrecto`

#### Scenario: Consultas de alcance con token M2M
- **GIVEN** credenciales `DESEMBOLSOS_IDENTIDAD_CLIENT_ID` y `DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET` configuradas
- **WHEN** `AlcanceDeProgramasHttp` o `AlcanceDeAlertasHttp` consultan `/internos/autorizacion/contexto/{usuarioId}`
- **THEN** adjuntan el JWT M2M de servicio `desembolsos-identidad`
