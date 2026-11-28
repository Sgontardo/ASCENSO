## ADDED Requirements

### Requirement: Acceso solo con un JWT válido de Keycloak
Cada endpoint del servicio de Programas, salvo `GET /salud`, MUST exigir un JWT emitido por el realm de Keycloak configurado, con la audiencia del servicio. El tipo de usuario MUST leerse de los roles del realm y la verificación en dos pasos del claim `amr`. El servicio MUST NOT aceptar identidades enviadas por encabezados propios. (CLAUDE.md, RN-12, plan de microservicios criterio 4)

#### Scenario: Solicitud sin token
- **GIVEN** el servicio de Programas en marcha
- **WHEN** alguien llama a `GET /api/programas/pendientes-de-aprobacion` sin token
- **THEN** el servicio responde 401

#### Scenario: Token de otro emisor o vencido
- **GIVEN** un token firmado por otro emisor, o uno vencido
- **WHEN** se usa para registrar un programa
- **THEN** el servicio responde 401 y no registra nada

#### Scenario: Encabezado de identidad falso
- **GIVEN** una solicitud sin token con el encabezado `X-Test-Role: Direccion`
- **WHEN** intenta registrar un programa
- **THEN** el servicio responde 401

#### Scenario: Rol correcto sin verificación en dos pasos
- **GIVEN** un token válido con el rol `Direccion` y sin `otp` en `amr`
- **WHEN** intenta registrar un programa
- **THEN** el servicio responde 403

#### Scenario: Dirección con verificación en dos pasos
- **GIVEN** un token válido con el rol `Direccion` y `otp` en `amr`
- **WHEN** registra un programa válido
- **THEN** el servicio responde 201

### Requirement: Rutas bajo el prefijo del servicio
Todas las rutas de negocio del servicio de Programas MUST estar bajo `/api/programas`. Los donantes MUST estar en `/api/programas/donantes` y la consulta de aportes en `/api/programas/aportes`. (Plan de microservicios criterio 3)

#### Scenario: Donantes bajo el prefijo
- **GIVEN** un Administrador financiero con verificación en dos pasos
- **WHEN** registra un donante con `POST /api/programas/donantes`
- **THEN** el servicio responde 201

#### Scenario: Ruta anterior retirada
- **GIVEN** el mismo usuario
- **WHEN** llama a `POST /api/donantes`
- **THEN** el servicio responde 404

### Requirement: Eventos de integración en la misma transacción
Cada evento de dominio con traducción de integración MUST guardarse en el outbox en la misma transacción que el cambio que lo origina. Si la operación falla, MUST NOT quedar mensaje. Un proceso programado MUST entregar los mensajes pendientes por HTTP a cada destino configurado, con el sobre acordado (`eventoId`, `tipo`, `origen` = `Ascenso.Programas`, `ocurridoEn`, `correlacion`, `contenido`), y MUST reintentar los que fallen. El contenido MUST NOT llevar la identificación fiscal, el correo ni el teléfono del donante. (D-A3-01, D-A3-06, plan de microservicios criterio 5)

#### Scenario: Programa aprobado
- **GIVEN** un programa Pendiente de aprobación
- **WHEN** la Dirección lo aprueba
- **THEN** el outbox tiene un mensaje `ProgramaDeBecaAprobado` guardado en la misma transacción que el cambio de estado

#### Scenario: Operación rechazada
- **GIVEN** un ajuste que dejaría el disponible negativo
- **WHEN** se intenta registrar
- **THEN** no queda ningún mensaje en el outbox

#### Scenario: Entrega con el sobre acordado
- **GIVEN** un mensaje pendiente y un destino configurado
- **WHEN** corre el despachador
- **THEN** el destino recibe un `POST` con el sobre acordado y el mensaje queda marcado como enviado

#### Scenario: Destino caído
- **GIVEN** un mensaje pendiente y un destino que responde 500
- **WHEN** corre el despachador
- **THEN** el mensaje sigue pendiente, con un intento más y el error guardado, y se reintenta en la siguiente corrida

#### Scenario: Sin datos personales del donante
- **GIVEN** un donante cuyo correo cambia
- **WHEN** se publica `DonanteActualizado`
- **THEN** el contenido indica que cambió el campo `Correo` y no incluye el correo anterior ni el nuevo

### Requirement: Receptor de eventos idempotente
El servicio MUST exponer `POST /internos/eventos`, accesible solo con el rol `Integracion` (o Dirección con verificación en dos pasos). Un `eventoId` ya procesado MUST responder 200 sin volver a procesarse. Un `tipo` sin manejador MUST responder 200. (Plan de microservicios criterio 6)

#### Scenario: Evento duplicado
- **GIVEN** un evento ya recibido con un `eventoId`
- **WHEN** llega otra vez el mismo `eventoId`
- **THEN** el servicio responde 200 y no lo procesa de nuevo

#### Scenario: Tipo desconocido
- **GIVEN** un evento con un `tipo` que el servicio no maneja
- **WHEN** llega al receptor
- **THEN** el servicio responde 200 y lo registra como procesado

#### Scenario: Llamada sin el rol de integración
- **GIVEN** un token válido de Coordinador
- **WHEN** envía un evento al receptor
- **THEN** el servicio responde 403

### Requirement: Salud del servicio
El servicio MUST responder `GET /salud` con 200 sin exigir autenticación, para que el compose y el gateway sepan que está en marcha. (Plan de microservicios criterio 9)

#### Scenario: Servicio en marcha
- **GIVEN** el servicio de Programas arrancado
- **WHEN** alguien llama a `GET /salud` sin token
- **THEN** el servicio responde 200
