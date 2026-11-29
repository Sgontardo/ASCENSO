# Spec Delta — Evaluacion (Integración de microservicio)

## ADDED Requirements

### Requirement: Endpoint de salud del microservicio
El microservicio `Ascenso.Evaluacion` MUST exponer `GET /salud` sin requerir autenticación ni revelar secretos ni cadenas de conexión, respondiendo `200 OK` con el identificador del servicio para verificaciones de Docker Compose y del API Gateway.

#### Scenario: Consulta de salud sin token responde 200 OK
- **GIVEN** una solicitud anónima a `GET /salud`
- **WHEN** el microservicio está levantado
- **THEN** responde HTTP `200 OK` indicando estado saludable y nombre del servicio `Ascenso.Evaluacion`
- **AND** no exige token JWT ni expone datos sensibles

### Requirement: Publicación de eventos de integración a múltiples destinos
Al despachar un mensaje del outbox, el publicador HTTP MUST enviar el sobre común del Área 2 por `POST` a cada URL configurada en `EVENTOS_DESTINOS`. Si falta `EVENTOS_DESTINOS`, MUST aceptar `EVALUACION_EVENTOS_DESTINO_URL` como respaldo, y si ningún destino está configurado MUST registrar en el log sin fallar. Si un destino falla, MUST fallar el despacho para reintento en outbox.

#### Scenario: Publicación exitosa a múltiples destinos en EVENTOS_DESTINOS
- **GIVEN** `EVENTOS_DESTINOS` configurado con dos URLs válidas separadas por coma
- **WHEN** el despachador de outbox publica un evento pendiente
- **THEN** envía exactamente un `POST` con el sobre común (`eventoId`, `tipo`, `origen`, `ocurridoEn`, `correlacion`, `contenido`) a cada destino
- **AND** marca el mensaje del outbox como procesado

#### Scenario: Fallo de un destino mantiene el outbox pendiente
- **GIVEN** `EVENTOS_DESTINOS` con dos destinos donde el segundo responde HTTP `500`
- **WHEN** el despachador de outbox intenta publicar el evento
- **THEN** la publicación falla sin marcar `ProcesadoEn`
- **AND** el mensaje permanece pendiente para reintento posterior

#### Scenario: Respaldo con EVALUACION_EVENTOS_DESTINO_URL y modo log
- **GIVEN** `EVENTOS_DESTINOS` vacío y `EVALUACION_EVENTOS_DESTINO_URL` configurada (o ambas vacías)
- **WHEN** arranca el servicio y despacha un evento
- **THEN** usa `EVALUACION_EVENTOS_DESTINO_URL` si existe, o usa el publicador en log cuando ambas están vacías

### Requirement: Receptor estándar de eventos internos entre microservicios
El servicio MUST exponer `POST /internos/eventos` protegido por `PoliticaIntegracionDeEventos` para recibir sobres del Área 2. MUST despachar `OfertaRechazada`, `OfertaExpirada` y `BecaRevocada` hacia `ProponerSiguienteAlLiberarseCupo`, y `OfertaEmitida` hacia `RetirarDeListaDeEsperaAlEmitirOferta` de forma idempotente por `eventoId`, y responder `200 OK` sin error ante duplicados o tipos no manejados.

#### Scenario: Autorización estricta del receptor interno
- **GIVEN** una solicitud a `POST /internos/eventos`
- **WHEN** llega sin token JWT, o con un rol distinto de `Integracion`, o como `Coordinador` sin `amr: otp`
- **THEN** responde `401 Unauthorized` si no está autenticado o `403 Forbidden` si no cumple la política `IntegracionDeEventos`

#### Scenario: Enrutamiento de evento de liberación de cupo con sobre común
- **GIVEN** un sobre válido con `tipo` igual a `OfertaExpirada` (o `OfertaRechazada` o `BecaRevocada`) y `contenido` con `cicloId` y `montoLiberado`
- **WHEN** un cliente con rol `Integracion` envía `POST /internos/eventos`
- **THEN** ejecuta `ProponerSiguienteAlLiberarseCupo` y responde `200 OK`
- **AND** si el mismo `eventoId` vuelve a enviarse, responde `200 OK` de forma idempotente sin repetir la propuesta

#### Scenario: Enrutamiento de OfertaEmitida con sobre común
- **GIVEN** un sobre válido con `tipo` igual a `OfertaEmitida` y `contenido` con `cicloId` y `postulacionId`
- **WHEN** un cliente autorizado envía `POST /internos/eventos`
- **THEN** ejecuta `RetirarDeListaDeEsperaAlEmitirOferta` y responde `200 OK` retirando la postulación de las pendientes

#### Scenario: Tipo de evento no manejado se ignora con 200 OK
- **GIVEN** un sobre válido con `eventoId` y `tipo` igual a `ProgramaDeBecaAprobado`
- **WHEN** llega a `POST /internos/eventos`
- **THEN** responde `200 OK` indicando que el evento fue ignorado sin error ni mutación de estado
- **AND** si falta `eventoId` o `tipo`, o el `contenido` de un evento manejado es inválido, responde `400 Bad Request`
