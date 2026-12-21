## ADDED Requirements

### Requirement: Autorización dinámica por permiso y alcance en Comunicaciones
`ConsultasController` y `PoliticaDeComunicacionController` MUST aceptar personal con rol `PersonalInterno` y segundo factor (`PoliticaPersonal`) y decidir cada operación consultando `IAutorizacion` por permiso (`ResponderConsultas`, `ConfigurarComunicacionesDelPrograma`), alcance y conflictos/alternos, sin caché local. Ante fallo MUST responder `503`; `Autorizacion:UsarSimulado` MUST rechazarse fuera de `Development`. (HU-76, HU-77, RD-23)

#### Scenario: Tipo personalizado PersonalInterno opera solo dentro de su alcance
- **GIVEN** un usuario con rol `PersonalInterno` y segundo factor al que `IAutorizacion` le otorga `ConfigurarComunicacionesDelPrograma` y `ResponderConsultas` solo en el programa A
- **WHEN** consulta o modifica la política y la bandeja de consultas del programa A y luego intenta operar en el programa B
- **THEN** las operaciones en el programa A se permiten y las del programa B se rechazan con `403`

#### Scenario: Revocación de permiso aplica en la siguiente operación
- **GIVEN** un usuario que tenía `ConfigurarComunicacionesDelPrograma` o `ResponderConsultas`
- **WHEN** `IAutorizacion` deja de devolver ese permiso o desactiva la cuenta
- **THEN** la siguiente operación en `PoliticaDeComunicacionController` o `ConsultasController` se rechaza con `403` sin esperar nueva sesión

#### Scenario: AdministradorFinanciero atiende únicamente consultas derivadas
- **GIVEN** un usuario con tipo `AdministradorFinanciero` y permiso `ResponderConsultas`
- **WHEN** consulta su bandeja o intenta responder una consulta no derivada y una derivada a `AdministradorFinanciero`
- **THEN** solo ve y responde la consulta derivada y no puede re-derivarla

#### Scenario: Servicio de autorización no disponible responde 503 y simulado se rechaza fuera de Development
- **GIVEN** un fallo o timeout de `IAutorizacion`, o una configuración con `Autorizacion:UsarSimulado=true` en `Production`
- **WHEN** se invoca un endpoint protegido de políticas o consultas, o arranca la API en `Production`
- **THEN** la petición responde `503 Integracion.AutorizacionNoDisponible` y el arranque fuera de `Development` lanza excepción
