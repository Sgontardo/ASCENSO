## ADDED Requirements

### Requirement: Consulta ligada a un expediente propio
El sistema MUST permitir a un Postulante o Becario abrir una consulta solo sobre una postulación o beca propia, con asunto y mensaje, y MUST ligarla a esa postulación o beca y a su programa. Al crearse, la consulta MUST quedar Abierta, MUST aparecer en la bandeja del Coordinador del programa y MUST registrarse ConsultaAbierta. (RF-32, HU-65 pasos 1 a 5, CA-65.1, CA-65.5)

#### Scenario: CA-65.1 Consulta desde una beca
- **GIVEN** un becario con la beca 2026-1 del programa A
- **WHEN** abre una consulta desde esa beca con asunto "Fecha de pago" y un mensaje
- **THEN** la consulta queda Abierta y ligada a esa beca
- **AND** aparece en la bandeja del Coordinador del programa A
- **AND** se registra ConsultaAbierta

#### Scenario: CA-65.5 Expediente ajeno
- **GIVEN** un postulante
- **WHEN** intenta abrir una consulta sobre una postulación de otra persona
- **THEN** el sistema le niega el acceso

#### Scenario: Aviso al Coordinador
- **GIVEN** un postulante con una postulación del programa A
- **WHEN** abre una consulta
- **THEN** el Coordinador del programa A recibe una notificación de consulta nueva

### Requirement: Mensajes en tiempo real
El sistema MUST mostrar cada mensaje nuevo de la consulta a ambas partes sin que recarguen la página, y MUST notificar al solicitante cada respuesta de la Fundación. (RF-32, HU-65 pasos 5 y 6, CA-65.2)

#### Scenario: CA-65.2 Dos pantallas abiertas
- **GIVEN** un becario y su Coordinador con la misma consulta abierta en pantalla
- **WHEN** el becario envía un mensaje
- **THEN** el Coordinador lo ve sin recargar

#### Scenario: Respuesta con notificación
- **GIVEN** una consulta Abierta de una becaria con la conversación abierta
- **WHEN** el Coordinador responde
- **THEN** la becaria ve la respuesta sin recargar y recibe una notificación

### Requirement: Reabrir al escribir de nuevo
Cuando el solicitante escribe en una consulta Respondida, el sistema MUST agregar el mensaje y devolver la consulta a Abierta. (HU-65 FA-1, CA-65.3)

#### Scenario: CA-65.3 Becario responde a la Fundación
- **GIVEN** una consulta Respondida
- **WHEN** el becario escribe otro mensaje
- **THEN** la consulta vuelve a Abierta

### Requirement: Cierre por el solicitante
El solicitante MUST poder marcar como resuelta una consulta Abierta o Respondida; la consulta MUST quedar Cerrada y MUST registrarse ConsultaCerrada. Una consulta Cerrada MUST NOT admitir mensajes y el sistema MUST ofrecer abrir una nueva consulta sobre el mismo expediente. (HU-65 FA-2, FA-3, CA-65.4)

#### Scenario: FA-2 Solicitante cierra
- **GIVEN** una consulta Respondida
- **WHEN** el postulante la marca como resuelta
- **THEN** la consulta queda Cerrada
- **AND** se registra ConsultaCerrada

#### Scenario: CA-65.4 Escribir en una consulta cerrada
- **GIVEN** una consulta Cerrada
- **WHEN** el usuario intenta escribir en ella
- **THEN** el sistema no lo permite
- **AND** ofrece abrir una nueva consulta sobre la misma beca

### Requirement: Mensajes no vacíos y adjuntos
El sistema MUST rechazar mensajes vacíos o de solo espacios y MUST permitir adjuntar un archivo PDF, JPG o PNG a un mensaje, guardado en el servicio de archivos de la Fundación. (HU-65 paso 2, FA-5, RD-01, RN-13)

#### Scenario: FA-5 Mensaje vacío
- **GIVEN** una consulta Abierta
- **WHEN** el becario intenta enviar un mensaje vacío
- **THEN** el sistema no lo envía

#### Scenario: Adjunto
- **GIVEN** un postulante abriendo una consulta
- **WHEN** adjunta un comprobante en PDF
- **THEN** el mensaje queda con el adjunto disponible para el Coordinador

#### Scenario: Formato no permitido
- **GIVEN** un postulante abriendo una consulta
- **WHEN** intenta adjuntar un archivo .exe
- **THEN** el sistema rechaza el adjunto

### Requirement: Mensaje enviado sin conexión
Si el solicitante pierde la conexión al enviar, el sistema MUST conservar el mensaje como "enviando" sin perder lo escrito, enviarlo al recuperar la conexión y MUST NOT registrarlo dos veces. (HU-65 FA-4)

#### Scenario: FA-4 Reconexión
- **GIVEN** un postulante que envía un mensaje sin conexión
- **WHEN** recupera la conexión
- **THEN** el mensaje se envía una sola vez y aparece en la conversación
