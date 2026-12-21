## ADDED Requirements

### Requirement: Autorización dinámica por permisos D-A7-08 y 2FA en Evaluación
`Ascenso.Evaluacion` MUST verificar permisos del catálogo D-A7-08 y alcance de programa contra `IAutorizacion` sin caché entre solicitudes, exigiendo segundo factor (`amr=otp`) al personal interno (incluyendo `PersonalInterno`). Si `IAutorizacion` no está disponible, MUST responder `503` (fail-closed) y `403` si el usuario está inactivo o carece de permiso o alcance.

#### Scenario: Revocación o cambio de alcance en caliente
- **GIVEN** un usuario con sesión válida y 2FA cuyos permisos o programas se modifican en Administración
- **WHEN** realiza la siguiente solicitud sobre Evaluación con el mismo JWT
- **THEN** Evaluación refleja el cambio de inmediato y deniega con `403` si perdió el permiso o el alcance

#### Scenario: Fail-closed ante indisponibilidad de autorización
- **GIVEN** que `IAutorizacion` no está disponible o falla con timeout o `5xx`
- **WHEN** un usuario autenticado ejecuta una operación protegida de Evaluación
- **THEN** la API responde `503 Service Unavailable` sin ejecutar el handler ni modificar datos

### Requirement: Acceso restringido del evaluador a sus evaluaciones asignadas
Un usuario con permiso `EvaluarPostulaciones` MUST acceder y registrar únicamente las evaluaciones donde figura como evaluador asignado; intentar consultar, guardar o enviar la evaluación de otro evaluador o una no asignada MUST rechazarse sin revelar datos ni alterar el estado. (CA-77.7)

#### Scenario: CA-77.7 Intento de acceder o registrar evaluación ajena
- **GIVEN** dos evaluadores A y B y una evaluación asignada únicamente a A
- **WHEN** B intenta consultarla, guardar borrador o enviarla
- **THEN** la API deniega la operación (`404`/`403`) sin exponer datos ni modificar la evaluación de A

### Requirement: Restricción del Administrador financiero sobre rúbricas
Un `AdministradorFinanciero` (aunque tenga 2FA) y cualquier `PersonalInterno` sin el permiso `ConfigurarRubrica` MUST recibir `403 Forbidden` al consultar o modificar rúbricas del ciclo en `Ascenso.Evaluacion`. (CA-77.8)

#### Scenario: CA-77.8 Finanzas intenta consultar o modificar una rúbrica
- **GIVEN** un JWT válido con 2FA de `AdministradorFinanciero` o de `PersonalInterno` con `ProgramarDesembolsos` sin `ConfigurarRubrica`
- **WHEN** invoca `GET` o `PUT` sobre el endpoint de rúbrica
- **THEN** responde `403 Forbidden` sin leer ni modificar la rúbrica
