## ADDED Requirements

### Requirement: Protección M2M obligatoria en las nueve rutas internas restantes de Áreas 6 y 7
All remaining internal routes in `Administracion` (`/internos/autorizacion/*`, `/internos/usuarios/*`, `GET /api/conflictos-de-interes`, `POST /internos/eventos`), `Comunicaciones` (`POST /internos/eventos`), and `Reporteria` (`POST /internos/eventos`) MUST require `PoliticaServicioInterno` without requiring 2FA for service tokens. `/salud`, `/api/calendario/*`, account recovery, and signed donor links SHALL stay anonymous.

#### Scenario: Solicitud sin JWT o con audiencia incorrecta es rechazada
- **WHEN** un cliente invoca cualquiera de las 9 rutas internas sin token JWT, con firma inválida o con audiencia distinta al servicio receptor
- **THEN** el servicio responde `401 Unauthorized` sin ejecutar ni registrar cambios

#### Scenario: Token con rol humano recibe 403 Forbidden
- **WHEN** un usuario autenticado sin rol `Integracion` ni `ServicioInterno` (por ejemplo `Coordinador`, `Postulante` o `Becario`) invoca cualquiera de las 9 rutas internas
- **THEN** el servicio responde `403 Forbidden`

#### Scenario: Cuenta de servicio autorizada opera sin segundo factor
- **WHEN** un servicio con JWT válido, audiencia correcta y rol `Integracion` o `ServicioInterno` (sin `amr=otp`) invoca cualquiera de las 9 rutas internas
- **THEN** el servicio procesa la solicitud preservando los contratos y el registro en bitácora

### Requirement: Envío de JWT M2M en llamadores internos y publicadores de eventos entre áreas
`Postulaciones`, `Evaluacion`, `Programas`, `GestionDeBecas`, `Administracion`, `Comunicaciones`, and `Reporteria` MUST attach OAuth2 `client_credentials` Bearer tokens on outbound calls to `Administracion` and `POST /internos/eventos`, invalidating cached tokens on `401`. `GestionDeBecas` MUST preserve its dedicated `gestion-becas-desembolsos` token when sending events to `Desembolsos`.

#### Scenario: Llamador interno y publicador de eventos adjuntan Bearer e invalidan ante 401
- **WHEN** un servicio consulta `Administracion` o publica un evento hacia `POST /internos/eventos` con credenciales M2M configuradas y recibe `401` en el primer intento
- **THEN** adjunta `Authorization: Bearer`, invalida el token cacheado tras el `401` y obtiene un token nuevo en la siguiente solicitud
