## ADDED Requirements

### Requirement: Autenticación M2M de Gestión de Becas hacia Administración
`Ascenso.GestionDeBecas` MUST adjuntar JWT `client_credentials` (`GESTION_BECAS_IDENTIDAD_CLIENT_ID` y `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET`) al invocar `/api/identidad/otp/emitir` y `/api/identidad/otp/validar` en Administración. No MUST reintentar `emitir` ni `validar` y MUST mapear `401`/`403` a `Otp.ServicioNoDisponible`.

#### Scenario: Emisión y validación OTP con token M2M y rechazo 401/403
- **GIVEN** credenciales `GESTION_BECAS_IDENTIDAD_CLIENT_ID` y `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET` configuradas
- **WHEN** `ServicioOtpIdentidad` invoca `emitir` o `validar`
- **THEN** adjunta `Authorization: Bearer` obtenido de Keycloak sin reintentar la llamada
- **AND** si Administración responde `401` o `403`, devuelve `Otp.ServicioNoDisponible` y nunca `Otp.Incorrecto`

#### Scenario: Sin credenciales M2M se conserva la compatibilidad
- **GIVEN** `GESTION_BECAS_IDENTIDAD_CLIENT_ID` o `GESTION_BECAS_IDENTIDAD_CLIENT_SECRET` vacíos
- **WHEN** `ServicioOtpIdentidad` invoca `emitir` o `validar`
- **THEN** la llamada sale sin cabecera `Authorization` (compatibilidad de transición antes del Change `15`)
