## ADDED Requirements

### Requirement: Política explícita por rol en los endpoints de personas de las Áreas 6 y 7
Every endpoint of `Comunicaciones`, `Reporteria` and `Administracion` that acts on behalf of a person MUST declare an explicit role policy: `PoliticaSolicitante` (`Postulante`, `Becario`, `BecarioA`) to open, list and write own consultations; `PoliticaUsuarioDelPortal` (`Postulante`, `Becario`, `BecarioA`, `Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`, `PersonalInterno`) to read, close or download a consultation, to read or mark notifications and to read the session permissions; and `PoliticaBecario` (`Becario`, `BecarioA`) to view, grant or withdraw the presentation consent. The owner rule by `sub` SHALL remain enforced by the use case.

#### Scenario: Solicitud sin token
- **GIVEN** cualquiera de los 13 endpoints listados en el diseño
- **WHEN** se invoca sin JWT
- **THEN** el servicio responde `401 Unauthorized`

#### Scenario: Cuenta de servicio M2M
- **GIVEN** un token válido con rol `Integracion` o `ServicioInterno` y la audiencia del servicio
- **WHEN** invoca cualquiera de los 13 endpoints
- **THEN** el servicio responde `403 Forbidden` sin ejecutar el caso de uso

#### Scenario: Personal intenta abrir una consulta
- **GIVEN** un usuario con rol `Coordinador` y segundo factor
- **WHEN** invoca `POST /api/comunicaciones/consultas`
- **THEN** el servicio responde `403 Forbidden`

#### Scenario: Postulante sin beca intenta decidir el consentimiento
- **GIVEN** un usuario con rol `Postulante` y sin rol `Becario`
- **WHEN** invoca `POST /api/reporteria/becas/{becaId}/consentimiento/otorgamiento`
- **THEN** el servicio responde `403 Forbidden`

#### Scenario: Becario decide sobre una beca ajena
- **GIVEN** un usuario con rol `Becario` que no es titular de la beca
- **WHEN** invoca `POST /api/reporteria/becas/{becaId}/consentimiento/otorgamiento`
- **THEN** el servicio responde `403 Forbidden` por la regla de propietario

#### Scenario: Usuario del portal consulta sus permisos
- **GIVEN** un usuario con rol `Postulante`
- **WHEN** invoca `GET /api/identidad/mis-permisos`
- **THEN** el servicio responde `200 OK` con sus permisos
