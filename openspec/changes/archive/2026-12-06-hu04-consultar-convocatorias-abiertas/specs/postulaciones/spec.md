## ADDED Requirements

### Requirement: Convocatorias disponibles dentro de su ventana

El sistema MUST listar como convocatorias abiertas solo los ciclos publicados cuya ventana incluye la hora del servidor, incluso si el estado persistido aún es Programado, ordenados por la fecha de cierre más próxima. Por cada ciclo MUST mostrar programa, tipo de cobertura con monto o porcentaje, periodo académico, universidades y carreras elegibles, fecha y hora de cierre y cupo (RF-02, HU-04 pasos 2 y 3).

#### Scenario: CA-04.1 Solo abiertas

- **GIVEN** un ciclo Abierto, uno Programado con apertura futura y uno Cerrado
- **WHEN** el postulante consulta las convocatorias
- **THEN** solo el Abierto aparece como abierto

#### Scenario: Orden por cierre

- **GIVEN** dos ciclos Abiertos que cierran el 2026-11-30 y el 2026-11-27
- **WHEN** el postulante consulta las convocatorias
- **THEN** aparece primero el que cierra el 2026-11-27

#### Scenario: Apertura pendiente del planificador

- **GIVEN** un ciclo publicado cuya apertura ya llegó y cuyo estado aún es Programado
- **WHEN** se consultan la lista y el detalle antes del cierre
- **THEN** el ciclo aparece como abierto y se aplica el indicador de elegibilidad

### Requirement: Detalle de la convocatoria

El detalle de un ciclo publicado dentro de su ventana MUST mostrar los criterios adicionales, cada documento requerido con su carácter obligatorio u opcional, el cupo, la fecha de cierre, la fecha límite de subsanación y la acción Postular (RF-02, HU-04 paso 6).

#### Scenario: CA-04.2 Información completa

- **GIVEN** un ciclo Abierto con dos documentos obligatorios, uno opcional y promedio mínimo 15
- **WHEN** el postulante abre su detalle
- **THEN** ve el promedio mínimo, los tres documentos con su carácter, el cupo, la fecha de cierre y la fecha límite de subsanación

### Requirement: Indicador de elegibilidad

Si el solicitante es un postulante con perfil, el sistema MUST indicar en cada ciclo si su universidad y su carrera están entre las elegibles del programa. Si no lo están, MUST mostrar "Tu carrera no es elegible en este programa" y MUST NOT ofrecer Postular. El indicador solo compara el perfil con la elegibilidad del programa y MUST NOT evaluar promedio ni ingreso (HU-04 paso 4, FA-2, nota).

#### Scenario: CA-04.3 Carrera no elegible

- **GIVEN** un postulante de Ingeniería Informática y un programa que solo admite Medicina
- **WHEN** consulta ese ciclo
- **THEN** se le indica que su carrera no es elegible
- **AND** no se ofrece Postular

#### Scenario: Carrera elegible

- **GIVEN** un postulante de Medicina y un programa que admite Medicina en su universidad
- **WHEN** consulta ese ciclo
- **THEN** se le indica que su universidad y su carrera son elegibles y se ofrece Postular

### Requirement: Sin convocatorias abiertas

Si no hay ciclos dentro de su ventana, el sistema MUST informarlo y MUST mostrar los ciclos Programados con apertura futura (HU-04 FA-1).

#### Scenario: CA-04.4 Sin convocatorias

- **GIVEN** que no hay ciclos Abiertos y hay uno Programado que abre el 2026-12-01 08:00
- **WHEN** el postulante consulta
- **THEN** ve el aviso de que no hay convocatorias abiertas
- **AND** ve el ciclo Programado con su apertura

### Requirement: Acceso a la consulta

La consulta de convocatorias MUST ser accesible sin iniciar sesión; el indicador de elegibilidad MUST calcularse solo con un token de postulante (RD-115). Al elegir Postular sin perfil, el sistema MUST pedir registrar el perfil primero (HU-04 FA-3). Ante un error de carga MUST ofrecerse Reintentar sin salir de la pantalla (FA-4).

#### Scenario: RD-115 Visitante sin sesión

- **GIVEN** un visitante sin sesión
- **WHEN** consulta las convocatorias
- **THEN** ve los ciclos Abiertos sin indicador de elegibilidad

#### Scenario: FA-3 Postulante sin perfil

- **GIVEN** un postulante autenticado sin perfil
- **WHEN** elige Postular en una convocatoria
- **THEN** se le pide registrar el perfil primero

#### Scenario: FA-4 Error al cargar

- **GIVEN** que el servicio no responde al cargar las convocatorias
- **WHEN** el postulante entra a Convocatorias
- **THEN** se informa que no se pudieron cargar y se ofrece Reintentar
