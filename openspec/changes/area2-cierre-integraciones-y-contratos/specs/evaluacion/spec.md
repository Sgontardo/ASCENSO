# Spec Delta

## ADDED Requirements

### Requirement: Autenticación de servicio hacia Programas para condiciones de otorgamiento
En `HU-20` (`RF-09`, `RF-37`), al consultar `POST /programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento`, Evaluación MUST adjuntar un JWT `Bearer` (`client_credentials` con rol `Integracion`) cuando existan `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET`, o fallar de forma controlada como `CondicionesNoDisponibles`.

#### Scenario: Consulta autenticada de condiciones en modo HTTP real
- **GIVEN** `AREA3_PROGRAMAS_URL` y las credenciales `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET` configuradas
- **WHEN** Evaluación solicita condiciones de otorgamiento para consolidar un ciclo
- **THEN** obtiene un token `client_credentials` en Keycloak sin seguir redirecciones y envía `Authorization: Bearer` al endpoint de Programas

#### Scenario: Credenciales rechazadas o ausentes al solicitar el token
- **GIVEN** `CondicionesDelPrograma:UsarSimulado` en `false` y credenciales inválidas o rechazadas por Keycloak o por Programas (`401`/`403`)
- **WHEN** Evaluación intenta consultar las condiciones del ciclo
- **THEN** devuelve `CondicionesNoDisponibles` sin exponer secretos en logs ni respuestas y sin mutar el ranking

#### Scenario: Modo simulado en Development permanece operativo
- **GIVEN** el entorno `Development` con `CondicionesDelPrograma:UsarSimulado` en `true`
- **WHEN** se consolida un ciclo
- **THEN** el adaptador simulado responde sin requerir Keycloak ni credenciales de Programas

### Requirement: Publicación autenticada de eventos hacia Programas
En `HU-17`, `HU-20` y `HU-24` (`RF-08`, `RF-09`, `RF-10`, `RF-37`), cuando `EVALUACION_PROGRAMAS_EVENTOS_URL` está definida, Evaluación MUST despachar `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto` y `ConflictoDeInteresDeclarado` con JWT `client_credentials`, evitando duplicarlos sin token desde `EVENTOS_DESTINOS` y conservando `eventoId` ante reintentos.

#### Scenario: Entrega autenticada y sin duplicación de destinos hacia Programas
- **GIVEN** `EVALUACION_PROGRAMAS_EVENTOS_URL` configurada con la misma URL incluida también en `EVENTOS_DESTINOS`
- **WHEN** el despachador de outbox procesa `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto` o `ConflictoDeInteresDeclarado`
- **THEN** envía el sobre exactamente una vez a esa URL con `Authorization: Bearer` y omite su duplicación anónima en `EVENTOS_DESTINOS`

#### Scenario: Fallo de entrega autenticada conserva pendiente el outbox
- **GIVEN** un evento `RankingEmitido` listo para despachar hacia `EVALUACION_PROGRAMAS_EVENTOS_URL`
- **WHEN** Keycloak no entrega token o Programas responde error HTTP (`401`/`5xx`)
- **THEN** el outbox deja `ProcesadoEn` en `null`, incrementa `Intentos` y reintenta el mismo `eventoId` en la siguiente corrida

### Requirement: Propagación de conflictos del comité hacia Postulaciones
En `HU-17` (`RF-08`, `RF-39`), cuando la integración HTTP con Área 1 (`AREA1_CICLOS_URL`) está activa, Evaluación MUST propagar cada `ConflictoDeInteresDeclarado` del comité hacia `POST integracion/eventos/conflictos-de-interes` con sobre común y JWT `ServicioInterno`.

#### Scenario: Envío autenticado de conflicto declarado a Postulaciones
- **GIVEN** un `ConflictoDeInteresDeclarado` registrado en `evaluacion.outbox` y `AREA1_CICLOS_URL` configurada
- **WHEN** el despachador de outbox ejecuta los manejadores locales
- **THEN** envía el sobre `{ eventoId, tipo: "ConflictoDeInteresDeclarado", ocurridoEn, contenido }` autenticado con `AutenticacionDePostulaciones` a `integracion/eventos/conflictos-de-interes`

### Requirement: Metadatos de otorgamiento en RankingEmitido y PostulanteDeListaDeEsperaPropuesto
En `HU-20` y `HU-24` (`RF-09`, `RF-10`), Evaluación MUST preservar `periodoAcademicoId` del ciclo y `identificacion`, `universidadId` y `carreraId` de cada postulación de forma aditiva, proyectando en `RankingEmitido` para Programas `seleccionadas` como objetos completos e incluyéndolos en `PostulanteDeListaDeEsperaPropuesto`, sin romper mensajes históricos.

#### Scenario: Proyección de RankingEmitido compatible con Programas y consumidores existentes
- **GIVEN** un ciclo con `periodoAcademicoId` y postulaciones con `identificacion`, `universidadId` y `carreraId`
- **WHEN** se emite el ranking definitivo (`EmitirRanking`)
- **THEN** `evaluacion.outbox` conserva el contrato retrocompatible de `RankingEmitido` (`seleccionadas` como UUIDs y `detalleSeleccionadas` con los objetos completos)
- **AND** al despachar hacia Programas, el sobre proyecta `seleccionadas` con `{ postulacionId, postulanteId, nombreDelPostulante, identificacion, universidadId, carreraId, periodoAcademicoId, tieneDiscrepancia }`

#### Scenario: PostulanteDeListaDeEsperaPropuesto incluye metadatos de otorgamiento
- **GIVEN** una `ListaDeEspera` conformada con `identificacion`, `universidadId`, `carreraId` y `periodoAcademicoId`
- **WHEN** se propone la siguiente entrada al liberarse cupo en `HU-24`
- **THEN** `PostulanteDeListaDeEsperaPropuesto` incluye esos campos en camelCase para que Área 3 cree la fila en su bandeja de otorgamiento

#### Scenario: Respuesta de Área 1 sin identificadores académicos o mensajes históricos
- **GIVEN** un `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion` sin `universidadId`/`carreraId` o un mensaje histórico en `evaluacion.outbox` sin esos campos
- **WHEN** se consolida, se emite el ranking o se deserializa el evento histórico
- **THEN** la operación no falla por ausencia de los campos opcionales y aplica respaldo determinístico (`identificacion` desde `nombreDelPostulante` y `Guid.Empty` solo al proyectar UUIDs faltantes hacia Programas)

### Requirement: Identificador de lote en EvaluadorAsignado
En `HU-16` (`RF-07`, `RF-29`), cada ejecución válida de asignación de evaluadores MUST asignar un único `LoteId` (`Guid`) compartido por todos los eventos `EvaluadorAsignado` generados en esa operación atómica, conservando retrocompatibilidad con eventos históricos sin `LoteId`.

#### Scenario: Asignación múltiple comparte el mismo loteId
- **GIVEN** un lote válido con dos postulaciones y dos evaluadores asignados en una sola llamada a `AsignarEvaluadores`
- **WHEN** se confirma la transacción
- **THEN** todos los eventos `EvaluadorAsignado` persistidos en `evaluacion.outbox` y `evaluacion.bitacora` comparten el mismo valor `loteId` no vacío

#### Scenario: Deserialización retrocompatible de EvaluadorAsignado histórico
- **GIVEN** un JSON histórico de `EvaluadorAsignado` en bitácora u outbox sin la propiedad `loteId`
- **WHEN** `SerializadorDeEventos` lo deserializa
- **THEN** reconstruye el evento correctamente con `LoteId` igual a `null`

### Requirement: Configuración de red interna en Docker Compose y plantilla de entorno
El servicio `evaluacion` en `docker-compose.yml` MUST fijar `KEYCLOAK_AUDIENCIA` en `evaluacion-api` y proveer valores por defecto internos para `AREA3_PROGRAMAS_URL` y `AREA7_CONFLICTOS_URL` sin bloquear modos simulados en `Development`, y `.env.example` MUST documentar sin secretos las variables `EVALUACION_PROGRAMAS_*`.

#### Scenario: Validación de Compose sin colisión de audiencia ni secretos
- **GIVEN** un archivo `.env` local con valores de plantilla
- **WHEN** se ejecuta `docker compose config`
- **THEN** el servicio `evaluacion` resuelve `KEYCLOAK_AUDIENCIA: evaluacion-api`, `AREA3_PROGRAMAS_URL` apuntando a `http://programas:8080/api` por defecto y `AREA7_CONFLICTOS_URL` apuntando a `http://administracion:8080/api` por defecto, sin secretos en el repositorio

## MODIFIED Requirements

### Requirement: Receptor estándar de eventos internos entre microservicios
El servicio MUST exponer `POST /internos/eventos` protegido por `PoliticaIntegracionDeEventos` para recibir sobres del Área 2. MUST despachar `OfertaRechazada`, `OfertaExpirada` y `BecaRevocada` hacia `ProponerSiguienteAlLiberarseCupo`, y `OfertaEmitida` hacia `RetirarDeListaDeEsperaAlEmitirOferta` de forma idempotente por `eventoId`, y responder `200 OK` sin error ante duplicados, tipos no manejados o cierres de oferta (`OfertaRechazada` y `OfertaExpirada`) con `montoLiberado` igual a `0` dejando registro en log.

#### Scenario: Autorización estricta del receptor interno
- **GIVEN** una solicitud a `POST /internos/eventos`
- **WHEN** llega sin token JWT, o con un rol distinto de `Integracion`, o como `Coordinador` sin `amr: otp`
- **THEN** responde `401 Unauthorized` si no está autenticado o `403 Forbidden` si no cumple la política `IntegracionDeEventos`

#### Scenario: Enrutamiento de evento de liberación de cupo con sobre común
- **GIVEN** un sobre válido con `tipo` igual a `OfertaExpirada` (o `OfertaRechazada` o `BecaRevocada`) y `contenido` con `cicloId` no vacío y `montoLiberado` positivo
- **WHEN** un cliente con rol `Integracion` envía `POST /internos/eventos`
- **THEN** ejecuta `ProponerSiguienteAlLiberarseCupo` y responde `200 OK`
- **AND** si el mismo `eventoId` vuelve a enviarse, responde `200 OK` de forma idempotente sin repetir la propuesta

#### Scenario: Cierre de oferta sin nueva liberación se ignora con registro informativo
- **GIVEN** una lista de espera vigente y un sobre válido con `tipo` `OfertaRechazada` u `OfertaExpirada`, `cicloId` no vacío y `montoLiberado` igual a `0`
- **WHEN** un cliente autorizado envía `POST /internos/eventos`
- **THEN** responde `200 OK` con `procesado: false` e `ignorado: true`, registra un evento informativo en el log y no avanza la lista de espera

#### Scenario: Identificador vacío o monto negativo en el sobre se rechaza con 400
- **GIVEN** un sobre de `OfertaRechazada` u `OfertaExpirada` con `cicloId` igual a `Guid.Empty` (incluso con `montoLiberado` igual a `0`) o `montoLiberado` negativo, o un sobre de `OfertaEmitida` con `postulacionId` o `cicloId` igual a `Guid.Empty`
- **WHEN** llega a `POST /internos/eventos`
- **THEN** responde `400 Bad Request` sin mutar estado

#### Scenario: Enrutamiento de OfertaEmitida con sobre común
- **GIVEN** un sobre válido con `tipo` igual a `OfertaEmitida` y `contenido` con `cicloId` y `postulacionId` no vacíos
- **WHEN** un cliente autorizado envía `POST /internos/eventos`
- **THEN** ejecuta `RetirarDeListaDeEsperaAlEmitirOferta` y responde `200 OK` retirando la postulación de las pendientes

#### Scenario: Tipo de evento no manejado se ignora con 200 OK
- **GIVEN** un sobre válido con `eventoId` y `tipo` igual a `ProgramaDeBecaAprobado`
- **WHEN** llega a `POST /internos/eventos`
- **THEN** responde `200 OK` indicando que el evento fue ignorado sin error ni mutación de estado
- **AND** si falta `eventoId` o `tipo`, o el `contenido` de un evento manejado es inválido, responde `400 Bad Request`
