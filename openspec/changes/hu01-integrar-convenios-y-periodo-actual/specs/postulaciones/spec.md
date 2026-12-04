## ADDED Requirements

### Requirement: Consulta autenticada del catálogo de convenios

Postulaciones MUST consultar el catálogo y las carreras con un token de servicio aceptado por Programas en el contrato de HU-30. Si la dependencia falla, el sistema MUST responder con `Area3.NoDisponible` sin modificar el perfil.

#### Scenario: Consultar catálogo con el contrato de Programas

- **GIVEN** una universidad con convenio vigente y una carrera elegible
- **WHEN** Postulaciones consulta el catálogo para un postulante autenticado
- **THEN** usa las rutas de HU-30 con su token de servicio y devuelve los resultados de Programas

#### Scenario: Programas no responde

- **GIVEN** que Programas está fuera de servicio
- **WHEN** el postulante intenta consultar el catálogo
- **THEN** la API devuelve 503 con `Area3.NoDisponible`

### Requirement: Periodo académico al guardar el perfil

Al registrar o actualizar el perfil, Postulaciones MUST guardar el periodo actual devuelto por Calendario. Si cambia al actualizar, MUST incluir `periodoAcademico` entre los campos del evento de actualización. Si Calendario no entrega un periodo, la API MUST devolver 503 con `Area7.NoDisponible` y conservar el perfil tal como estaba.

#### Scenario: Actualizar después de un cambio de periodo

- **GIVEN** un perfil registrado en el periodo 2026-1 y Calendario informa que el actual es 2026-2
- **WHEN** el postulante guarda el perfil
- **THEN** el perfil queda en 2026-2 y el evento de actualización registra el cambio de `periodoAcademico`

#### Scenario: Calendario no entrega el periodo

- **GIVEN** que Calendario no responde o su respuesta no contiene un código utilizable
- **WHEN** el postulante registra o actualiza el perfil
- **THEN** la API devuelve 503 y no guarda el intento
