# consultas Specification

## Purpose

Permitir que postulantes y becarios hagan consultas a la Fundación sobre su expediente y que el Coordinador las responda, derive y cierre con seguimiento en tiempo real (Área 6, HU-65 y HU-66).

## Requirements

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

### Requirement: Feriados configurables en el cálculo de días hábiles

The system MUST exclude configured public holidays (loaded from `FUNDACION_FERIADOS` or `Fundacion:Feriados` in `YYYY-MM-DD` format) alongside Saturdays and Sundays when computing business days in `CalendarioHabil.DiasHabilesEntre` and detecting unanswered consultations, failing fast on malformed dates.

#### Scenario: Un feriado entre semana no cuenta como día hábil
- **WHEN** una fecha entre semana está configurada en `FUNDACION_FERIADOS` o `Fundacion:Feriados`
- **THEN** `CalendarioHabil.DiasHabilesEntre` y la detección de consultas sin respuesta excluyen esa fecha junto con sábados y domingos (HU-66 FA-1 / CA-66.5)

#### Scenario: Fecha de feriado malformada rechazada al iniciar
- **WHEN** `FUNDACION_FERIADOS` o `Fundacion:Feriados` contiene un valor distinto al formato estricto `YYYY-MM-DD`
- **THEN** `HorarioDeLaFundacion` lanza `InvalidOperationException` y no ignora silenciosamente la configuración inválida

### Requirement: Adjuntos de consultas en Firebase Storage sin almacenamiento bytea

The system MUST store and retrieve consultation attachments through `IAlmacenDeArchivos` backed by Firebase Storage (`Google.Cloud.Storage.V1`) using sanitized object keys without storing `bytea` blobs in PostgreSQL, fail closed with HTTP 503 when storage is unavailable, and forbid the in-memory store outside `Development`.

#### Scenario: Subida y descarga de adjunto mediante IAlmacenDeArchivos con clave sanitizada
- **WHEN** un usuario sube o descarga un adjunto en una consulta
- **THEN** `AdjuntosDeConsultasEnAlmacen` guarda y recupera el binario usando la clave `comunicaciones/consultas/{consultaId}/{adjuntoId}` sin incluir el nombre original del archivo en la clave del bucket

#### Scenario: Fallo del almacén de archivos devuelve 503 sin confirmar la consulta ni el mensaje
- **WHEN** `IAlmacenDeArchivos.GuardarAsync` falla al abrir o responder una consulta, o `LeerAsync` falla al descargar un adjunto
- **THEN** la operación responde HTTP `503` con `Integracion.AlmacenDeArchivosNoDisponible` sin confirmar la transacción de la consulta ni del mensaje; si `LeerAsync` devuelve `null`, responde `404`

#### Scenario: Esquema relacional sin tabla bytea de adjuntos
- **WHEN** se aplican las migraciones EF Core de `Ascenso.Comunicaciones`
- **THEN** la migración `Hu65AdjuntosEnFirebaseYSms` elimina la tabla `comunicaciones.adjunto_de_consulta` y el modelo no conserva entidades `bytea`

#### Scenario: Almacén en memoria prohibido fuera de Development
- **WHEN** el servicio inicia fuera del entorno `Development` con `AlmacenDeArchivos:UsarSimulado=true`
- **THEN** `Program.cs` lanza `InvalidOperationException` e impide el arranque
