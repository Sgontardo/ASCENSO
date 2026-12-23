## ADDED Requirements

### Requirement: Calendario académico en el portal
El portal MUST ofrecer a la Dirección, con segundo factor, en `/identidad/calendario`, la lista de periodos con su estado, la creación de un periodo, la edición de fechas según su estado, la eliminación de un periodo Futuro y el adelanto de un periodo Futuro a Actual con justificación y confirmación. (RF-38, HU-78)

#### Scenario: Crear un periodo
- **GIVEN** la Dirección en el calendario
- **WHEN** crea 2027-1 con inicio anterior al fin
- **THEN** el periodo aparece en la lista como Futuro

#### Scenario: Código con formato inválido
- **GIVEN** la Dirección creando un periodo
- **WHEN** escribe el código 2027-A
- **THEN** el portal no envía la solicitud e indica el formato AAAA-N

#### Scenario: Acciones según el estado
- **GIVEN** un periodo Anterior, uno Actual y uno Futuro
- **WHEN** la Dirección ve la lista
- **THEN** el Anterior no tiene acciones, el Actual solo permite editar su fin y el Futuro permite editar, eliminar y adelantar

#### Scenario: Adelantar sin justificación
- **GIVEN** un periodo Futuro
- **WHEN** la Dirección intenta adelantarlo sin justificación o sin confirmar
- **THEN** el portal no envía la solicitud

#### Scenario: Sin periodo siguiente
- **GIVEN** un periodo Actual que termina en 30 días o menos y ningún periodo Futuro
- **WHEN** la Dirección abre el calendario
- **THEN** ve un aviso para crear el periodo siguiente

### Requirement: Declaración de conflictos de interés en el portal
El portal MUST permitir al Coordinador y a la Dirección, con segundo factor, en `/identidad/conflictos`, buscar a un postulante viendo solo su nombre, cédula y programa, y declarar un conflicto con causa, explicación no vacía y confirmación de que no se puede deshacer; y MUST listar las declaraciones propias. (RF-39, HU-79, CA-79.4)

#### Scenario: Búsqueda sin abrir el expediente
- **GIVEN** un Coordinador que busca a un postulante
- **WHEN** el portal muestra los resultados
- **THEN** cada resultado muestra solo nombre, cédula y programa

#### Scenario: Sin explicación o sin confirmar
- **GIVEN** un Coordinador declarando un conflicto
- **WHEN** no escribe la explicación o no marca la confirmación
- **THEN** el portal no envía la declaración

#### Scenario: Declaración registrada
- **GIVEN** un Coordinador que eligió al postulante, la causa Parentesco y escribió la explicación
- **WHEN** confirma
- **THEN** la declaración aparece en Mis declaraciones

### Requirement: Reasignación del responsable en el portal
El portal MUST ofrecer a la Dirección, con segundo factor, en `/identidad/reasignaciones`, las reasignaciones pendientes y asignadas sin la explicación del conflicto, y la asignación del responsable alterno entre usuarios activos de Coordinación o Dirección distintos del declarante. (RF-39, HU-79 paso 6, FA-2)

#### Scenario: Asignar alterno
- **GIVEN** una reasignación pendiente de un conflicto declarado por un Coordinador
- **WHEN** la Dirección elige a otro Coordinador activo y asigna
- **THEN** la reasignación queda Asignada

#### Scenario: Declaró la Dirección
- **GIVEN** una reasignación pendiente de un conflicto declarado por un usuario de Dirección
- **WHEN** la Dirección abre la lista de alternos
- **THEN** solo se ofrecen otros usuarios de Dirección
