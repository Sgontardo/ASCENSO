# Spec Delta: consultas

## Purpose

Permitir que postulantes y becarios hagan consultas sobre su postulación o su beca y que el equipo de la Fundación las responda y les dé seguimiento por estado, con mensajes visibles al instante (RF-32; HU-65, HU-66).

## ADDED Requirements

### Requirement: Consulta ligada a un expediente propio
El sistema MUST permitir a un Postulante o Becario abrir una consulta solo sobre una postulación o beca propia, con asunto y mensaje, y MUST ligarla a esa postulación o beca y a su programa. (RF-32, CA-65.1, CA-65.5)

#### Scenario: Consulta desde una beca
- **GIVEN** un becario con la beca 2026-1 del programa A
- **WHEN** abre una consulta desde esa beca con asunto "Fecha de pago" y un mensaje
- **THEN** la consulta queda ligada a esa beca y aparece en la bandeja del Coordinador del programa A

#### Scenario: Expediente ajeno
- **GIVEN** un postulante
- **WHEN** intenta abrir una consulta sobre una postulación de otra persona
- **THEN** el sistema le niega el acceso

### Requirement: Estados de la consulta
Una consulta MUST estar en uno de estos estados: Abierta, Respondida o Cerrada. Al crearse MUST quedar Abierta; al responder la Fundación, Respondida; al marcarse resuelta, Cerrada. (RF-32)

#### Scenario: Consulta nueva
- **GIVEN** un becario con una beca
- **WHEN** envía una consulta nueva
- **THEN** la consulta queda Abierta

#### Scenario: Respuesta del Coordinador
- **GIVEN** una consulta Abierta
- **WHEN** el Coordinador responsable envía una respuesta
- **THEN** la consulta queda Respondida

### Requirement: Reabrir al escribir de nuevo
Cuando el solicitante escribe en una consulta Respondida, el sistema MUST agregar el mensaje y devolver la consulta a Abierta. (HU-65 FA-1, CA-65.3)

#### Scenario: Becario responde a la Fundación
- **GIVEN** una consulta Respondida
- **WHEN** el becario escribe otro mensaje
- **THEN** la consulta vuelve a Abierta

### Requirement: Cierre de la consulta
El solicitante o el Coordinador responsable MUST poder cerrar una consulta Abierta o Respondida. Una consulta Cerrada MUST NOT admitir mensajes; el sistema MUST ofrecer abrir una nueva sobre el mismo expediente. (HU-65 FA-2, FA-3; HU-66 paso 6; CA-65.4)

#### Scenario: Escribir en una consulta cerrada
- **GIVEN** una consulta Cerrada
- **WHEN** el usuario intenta escribir en ella
- **THEN** el sistema no lo permite y ofrece abrir una nueva consulta sobre la misma beca

#### Scenario: Coordinador cierra
- **GIVEN** una consulta Respondida
- **WHEN** el Coordinador la marca como resuelta
- **THEN** la consulta queda Cerrada

### Requirement: Mensajes no vacíos y adjuntos
El sistema MUST rechazar mensajes vacíos y MUST permitir adjuntar un archivo PDF, JPG o PNG a un mensaje, guardado en el servicio de archivos de la Fundación. (HU-65 FA-5, HU-66 FA-4, RD-01, RN-13)

#### Scenario: Mensaje vacío
- **GIVEN** una consulta Abierta
- **WHEN** el Coordinador intenta enviar una respuesta vacía
- **THEN** el sistema no la envía

#### Scenario: Adjunto
- **GIVEN** un postulante abriendo una consulta
- **WHEN** adjunta un comprobante en PDF
- **THEN** el mensaje queda con el adjunto disponible para el Coordinador

### Requirement: Mensajes en tiempo real
El sistema MUST mostrar cada mensaje nuevo a ambas partes sin que recarguen la página y MUST notificar al solicitante cada respuesta. (RF-32, CA-65.2, CA-66.1)

#### Scenario: Dos pantallas abiertas
- **GIVEN** un becario y su Coordinador con la misma consulta abierta en pantalla
- **WHEN** el becario envía un mensaje
- **THEN** el Coordinador lo ve sin recargar

#### Scenario: Respuesta con notificación
- **GIVEN** una consulta Abierta de una becaria
- **WHEN** el Coordinador responde
- **THEN** la becaria ve la respuesta sin recargar y recibe una notificación

### Requirement: Mensaje enviado sin conexión
Si el solicitante pierde la conexión al enviar, el sistema MUST conservar el mensaje como "enviando", enviarlo al recuperar la conexión y MUST NOT registrarlo dos veces. (HU-65 FA-4)

#### Scenario: Reconexión
- **GIVEN** un postulante que envía un mensaje sin conexión
- **WHEN** recupera la conexión
- **THEN** el mensaje se envía una sola vez y aparece en la conversación

### Requirement: Bandeja del Coordinador
El sistema MUST mostrar al Coordinador solo las consultas de los programas de su alcance, filtrables por estado, con las Abiertas primero, el expediente asociado, el último mensaje y el tiempo sin respuesta. (HU-66, CA-66.3, CA-66.4)

#### Scenario: Filtro por estado
- **GIVEN** un Coordinador con 3 consultas Abiertas y 5 Cerradas en sus programas
- **WHEN** filtra por Abiertas
- **THEN** ve las 3 consultas Abiertas

#### Scenario: Alcance
- **GIVEN** un Coordinador del programa A
- **WHEN** abre su bandeja
- **THEN** no ve consultas del programa B

### Requirement: Consulta sin respuesta
Si una consulta lleva Abierta más del tiempo configurado (por defecto 2 días hábiles), el sistema MUST resaltarla en la bandeja y avisar al Coordinador responsable. (HU-66 FA-1, CA-66.5)

#### Scenario: Tres días hábiles sin respuesta
- **GIVEN** una consulta Abierta hace 3 días hábiles
- **WHEN** el Coordinador abre su bandeja
- **THEN** la consulta aparece resaltada
- **AND** el Coordinador recibió un aviso

### Requirement: Derivar una consulta sobre pagos
El Coordinador MUST poder derivar una consulta al Administrador financiero, que podrá responderla; la consulta MUST seguir ligada al mismo expediente. (HU-66 FA-3)

#### Scenario: Consulta derivada
- **GIVEN** una consulta Abierta sobre un pago
- **WHEN** el Coordinador la deriva al Administrador financiero y este responde
- **THEN** la consulta queda Respondida y sigue ligada a la misma beca

### Requirement: Consulta y conflicto de interés
Si el Coordinador responsable tiene un conflicto de interés declarado con el solicitante, el sistema MUST NOT mostrarle la consulta y MUST dirigirla al responsable alterno. (RN-02, HU-79)

#### Scenario: Coordinador con conflicto
- **GIVEN** un Coordinador que declaró conflicto con el postulante Pedro
- **WHEN** Pedro abre una consulta
- **THEN** la consulta no aparece en la bandeja de ese Coordinador y la recibe el responsable alterno
