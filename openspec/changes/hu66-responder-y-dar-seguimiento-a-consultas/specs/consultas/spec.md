## ADDED Requirements

### Requirement: Bandeja del Coordinador
El sistema MUST mostrar al Coordinador solo las consultas de los programas de su alcance, filtrables por estado (Abierta, Respondida, Cerrada), con las Abiertas primero, el expediente asociado, el último mensaje y el tiempo sin respuesta. Una consulta nueva MUST aparecer en la bandeja sin recargar la página. (RF-32, HU-66 pasos 1 a 3, FA-2, CA-66.3, CA-66.4)

#### Scenario: CA-66.3 Filtro por estado
- **GIVEN** un Coordinador con 3 consultas Abiertas y 5 Cerradas en sus programas
- **WHEN** filtra por Abiertas
- **THEN** ve las 3 consultas Abiertas

#### Scenario: CA-66.4 Alcance
- **GIVEN** un Coordinador del programa A
- **WHEN** abre su bandeja
- **THEN** no ve consultas del programa B

#### Scenario: FA-2 Consulta de otro programa por enlace directo
- **GIVEN** un Coordinador del programa A
- **WHEN** intenta abrir por su identificador una consulta del programa B
- **THEN** el sistema le niega el acceso

#### Scenario: Consulta nueva en la bandeja abierta
- **GIVEN** un Coordinador con su bandeja abierta
- **WHEN** un becario de su programa abre una consulta
- **THEN** la consulta aparece en la bandeja sin recargar

### Requirement: Responder una consulta
El Coordinador responsable MUST poder responder una consulta Abierta. El sistema MUST agregar la respuesta a la conversación, cambiar la consulta a Respondida, registrar ConsultaRespondida y mostrar la respuesta al solicitante sin que recargue, con una notificación. Una respuesta vacía MUST NOT enviarse. (RF-32, HU-66 pasos 4 y 5, FA-4, CA-66.1)

#### Scenario: CA-66.1 Respuesta del Coordinador
- **GIVEN** una consulta Abierta de un becario con la conversación abierta en pantalla
- **WHEN** el Coordinador responsable responde
- **THEN** la consulta queda Respondida
- **AND** el becario ve la respuesta sin recargar y recibe una notificación
- **AND** se registra ConsultaRespondida

#### Scenario: FA-4 Respuesta vacía
- **GIVEN** una consulta Abierta
- **WHEN** el Coordinador intenta enviar una respuesta vacía
- **THEN** el sistema no la envía y la consulta sigue Abierta

### Requirement: Cierre por el Coordinador
El Coordinador responsable MUST poder marcar como resuelta una consulta Abierta o Respondida; la consulta MUST quedar Cerrada y MUST registrarse ConsultaCerrada. (HU-66 paso 6, CA-66.2)

#### Scenario: CA-66.2 Coordinador cierra
- **GIVEN** una consulta Respondida
- **WHEN** el Coordinador la marca como resuelta
- **THEN** la consulta queda Cerrada
- **AND** se registra ConsultaCerrada

### Requirement: Consulta sin respuesta
Si una consulta lleva Abierta más del tiempo configurado del programa (por defecto 2 días hábiles), el sistema MUST resaltarla en la bandeja y MUST avisar al Coordinador responsable una sola vez por cada vez que se abre o reabre. (HU-66 FA-1, CA-66.5)

#### Scenario: CA-66.5 Tres días hábiles sin respuesta
- **GIVEN** una consulta Abierta hace 3 días hábiles
- **WHEN** el Coordinador abre su bandeja
- **THEN** la consulta aparece resaltada
- **AND** el Coordinador recibió un aviso

#### Scenario: Fin de semana
- **GIVEN** una consulta abierta el viernes a las 10:00
- **WHEN** llega el lunes a las 10:00
- **THEN** la consulta lleva 1 día hábil y todavía no se resalta

### Requirement: Derivar una consulta sobre pagos
El Coordinador MUST poder derivar una consulta al Administrador financiero, que MUST poder responderla; la consulta MUST seguir ligada al mismo expediente. (HU-66 FA-3)

#### Scenario: FA-3 Consulta derivada
- **GIVEN** una consulta Abierta sobre un pago
- **WHEN** el Coordinador la deriva al Administrador financiero y este responde
- **THEN** la consulta queda Respondida y sigue ligada a la misma beca

### Requirement: Consulta y conflicto de interés
Si el Coordinador responsable tiene un conflicto de interés declarado con el solicitante, el sistema MUST NOT mostrarle la consulta y MUST dirigirla al responsable alterno. (RN-02, HU-79)

#### Scenario: Coordinador con conflicto
- **GIVEN** un Coordinador que declaró conflicto con el postulante Pedro
- **WHEN** Pedro abre una consulta
- **THEN** la consulta no aparece en la bandeja de ese Coordinador
- **AND** la recibe el responsable alterno
