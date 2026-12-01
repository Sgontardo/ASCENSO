# Spec Delta

## ADDED Requirements

### Requirement: Conformar la lista de espera al emitir el ranking
Al emitirse el ranking, el sistema MUST conformar la lista de espera del ciclo en la misma transacción con las postulaciones elegibles bajo el corte en posiciones `1, 2, 3…`, conservando su estado `En evaluación`, y MUST registrar `ListaDeEsperaConformada` en bitácora y outbox con cada posición y la vigencia para notificar a cada postulante. (RF-10, CA-24.1, CA-24.2, CA-24.6, RD-102)

#### Scenario: CA-24.1 Conformación ordenada
- **GIVEN** un ranking Preliminar con línea de corte en la posición 10 y 6 postulaciones debajo sobre el puntaje mínimo
- **WHEN** el Coordinador emite el ranking con una fecha de vigencia futura
- **THEN** la lista de espera del ciclo se conforma con esas 6 postulaciones en posiciones 1 a 6
- **AND** se registra `ListaDeEsperaConformada` en bitácora y outbox en la misma transacción

#### Scenario: CA-24.2 La postulación sigue En evaluación
- **GIVEN** una postulación registrada en la lista de espera tras emitirse el ranking
- **WHEN** se consulta su estado en el contexto de Postulaciones o Evaluación
- **THEN** sigue `En evaluación` sin cambios de estado ni eventos hacia Postulaciones

#### Scenario: CA-24.6 Notificación al postulante en outbox
- **GIVEN** un ranking emitido con postulaciones en lista de espera y vigencia al 2026-12-30
- **WHEN** se confirma la emisión
- **THEN** `ListaDeEsperaConformada` en el outbox incluye cada postulante con su posición y la vigencia 2026-12-30

#### Scenario: Emisión sin postulaciones en lista de espera
- **GIVEN** un ranking emitido donde todas las postulaciones elegibles quedaron dentro del corte o bajo el mínimo
- **WHEN** se emite el ranking
- **THEN** se conforma la lista de espera vacía con su vigencia y `ListaDeEsperaConformada` registra 0 entradas

### Requirement: Proponer siguiente postulante al liberarse cupo y presupuesto
Al recibirse una liberación de cupo (`OfertaRechazada`, `OfertaExpirada`, `BecaRevocada`) sobre una lista vigente y abierta, el sistema MUST buscar la primera entrada `EnEspera` cuyo monto quepa en el presupuesto liberado, marcarla `Propuesta` sin emitir oferta ni saltar entradas pendientes, y registrar `PostulanteDeListaDeEsperaPropuesto`. (RF-10, RF-16, D-06, CA-24.3 a CA-24.5, FA-5, RD-103)

#### Scenario: CA-24.3 Propuesta de la primera entrada
- **GIVEN** una lista vigente con la primera entrada `EnEspera` de monto 1.000,00
- **WHEN** expira una oferta y libera 1.000,00
- **THEN** la primera entrada queda en estado `Propuesta` y se registra `PostulanteDeListaDeEsperaPropuesto` en bitácora y outbox para el Coordinador

#### Scenario: CA-24.4 Salta la que no cabe en el presupuesto liberado
- **GIVEN** una lista vigente con posición 1 (`EnEspera`, monto 1.000,00) y posición 2 (`EnEspera`, monto 700,00)
- **WHEN** se libera un cupo con presupuesto de 800,00
- **THEN** la posición 1 permanece `EnEspera`, la posición 2 pasa a `Propuesta` y se registra `PostulanteDeListaDeEsperaPropuesto` para la posición 2

#### Scenario: CA-24.5 y FA-5 Sin autoasignación ni salto automático
- **GIVEN** una entrada marcada `Propuesta` cuyo Coordinador aún no emite carta ni decide en Área 3
- **WHEN** llega una segunda liberación o se consulta la lista
- **THEN** la entrada propuesta sigue visible como `Propuesta`
- **AND** no se emite oferta automática y la siguiente liberación solo evalúa entradas en estado `EnEspera`

### Requirement: Casos alternos de lista vacía, monto insuficiente y lista vencida
Si al liberarse cupo no existen entradas `EnEspera`, el sistema MUST registrar `CupoReintegradoPorListaVacia` para informar al Coordinador. Si ninguna entrada `EnEspera` cabe en el presupuesto liberado, MUST registrar `PresupuestoLiberadoInsuficienteParaListaDeEspera` con ambos montos. Si la lista está vencida o cerrada, MUST NOT proponer a nadie. (FA-1 a FA-3, RD-105)

#### Scenario: FA-1 Lista vacía reintegra cupo y presupuesto
- **GIVEN** una lista de espera vigente sin entradas en estado `EnEspera`
- **WHEN** se libera un cupo con presupuesto de 1.000,00
- **THEN** no se propone a nadie y se registra `CupoReintegradoPorListaVacia` con el monto liberado en bitácora y outbox

#### Scenario: FA-2 Ninguna postulación cabe en el monto liberado
- **GIVEN** una lista vigente cuya primera entrada `EnEspera` tiene monto 1.000,00
- **WHEN** se libera un cupo con presupuesto de 800,00
- **THEN** ninguna entrada cambia a `Propuesta` y se registra `PresupuestoLiberadoInsuficienteParaListaDeEspera` indicando 800,00 liberados y 1.000,00 de la primera

#### Scenario: FA-3 Lista vencida no propone a nadie
- **GIVEN** una lista de espera cuya fecha de vigencia ya venció (o que ya está cerrada)
- **WHEN** llega una liberación de cupo y presupuesto
- **THEN** el sistema no propone ninguna postulación ni emite eventos de propuesta

### Requirement: Retirar postulación de la lista al emitirse la oferta
Al recibirse `OfertaEmitida` desde Área 3 para una postulación de la lista, el sistema MUST marcar su entrada como `Llamada`, retirándola de las pendientes y conservando el orden relativo y posiciones de las demás. Si la postulación no figura en la lista o ya estaba `Llamada`, MUST terminar de forma idempotente sin error. (HU-24 paso 7, RD-104)

#### Scenario: Postulación propuesta sale al emitirse su oferta
- **GIVEN** una lista con posición 1 (`EnEspera`), posición 2 (`Propuesta`) y posición 3 (`EnEspera`)
- **WHEN** el Área 3 notifica `OfertaEmitida` para la posición 2
- **THEN** la posición 2 pasa a estado `Llamada`
- **AND** las posiciones 1 y 3 permanecen `EnEspera` conservando su orden relativo

#### Scenario: Oferta emitida de postulación fuera de la lista
- **GIVEN** una lista conformada y un evento `OfertaEmitida` de una postulación ya seleccionada dentro del corte
- **WHEN** se procesa el evento
- **THEN** no se modifica ninguna entrada de la lista y el evento queda registrado como procesado

### Requirement: Consulta, seguridad, idempotencia y concurrencia de la lista de espera
Solo el Coordinador responsable con JWT y `amr: otp` MUST poder consultar la lista (`FA-4`: posición, postulante, puntaje, monto, estado y vigencia). Los endpoints de integración MUST exigir rol autorizado; los eventos MUST ser idempotentes por `EventoId` y serializarse con `FOR UPDATE` sobre el ciclo, sin revertirse ante fallo del outbox. (RF-35, RF-37, RN-03, RD-106, RD-107)

#### Scenario: FA-4 Consulta de la lista de espera
- **GIVEN** una lista de espera conformada para el ciclo de un programa
- **WHEN** el Coordinador responsable autenticado con `amr: otp` consulta la lista de espera
- **THEN** recibe la fecha de vigencia, si está vigente o cerrada, y cada entrada con posición, postulante, puntaje consolidado, monto estimado y estado

#### Scenario: Acceso restringido al Coordinador responsable con 2FA
- **GIVEN** un Coordinador de otro programa, un miembro del comité o un usuario sin `amr: otp`
- **WHEN** intenta consultar `GET /lista-de-espera`
- **THEN** el servidor responde 403 o 404 según el alcance sin exponer entradas

#### Scenario: Evento duplicado es idempotente
- **GIVEN** un evento de liberación de cupo ya procesado con el mismo `EventoId`
- **WHEN** el evento vuelve a recibirse por redespacho HTTP o mensajería
- **THEN** no se propone una segunda postulación ni se duplican registros en bitácora ni outbox

#### Scenario: Dos liberaciones simultáneas no proponen la misma postulación
- **GIVEN** una lista con entradas 1 y 2 de monto 1.000,00 cada una y dos eventos distintos de liberación de 1.000,00 ejecutándose al mismo tiempo
- **WHEN** ambos comandos se procesan en paralelo
- **THEN** cada liberación propone una postulación distinta (primero la 1 y luego la 2), sin proponer dos veces la misma

## MODIFIED Requirements

### Requirement: Emitir el ranking definitivo
El Coordinador MUST poder emitir el ranking Preliminar indicando una fecha futura de vigencia de la lista de espera. El sistema MUST bloquear si hay discrepancias o empates en el corte sin resolver (no por `PresupuestoInsuficiente`), dejarlo Emitido e inmutable, conformar atómicamente la `ListaDeEspera` del ciclo y registrar `RankingEmitido`, `ListaDeEsperaConformada` y `PostulacionRechazada` por cada `BajoPuntajeMinimo`. (RF-09, RF-10, RF-29, CA-20.5 a CA-20.7, CA-24.1, FA-2, FA-3, RD-08, RD-84, RD-85, RD-102)

#### Scenario: CA-20.5 Bloqueo por discrepancia sin resolver
- **GIVEN** un ranking Preliminar con una postulación En discrepancia sin resolver
- **WHEN** el Coordinador intenta emitir el ranking
- **THEN** el sistema lo rechaza listando la postulación en discrepancia y el ranking sigue Preliminar

#### Scenario: Bloqueo por empate en la línea de corte sin resolver
- **GIVEN** un ranking Preliminar con un caso límite de Empate sin resolver
- **WHEN** el Coordinador intenta emitir el ranking
- **THEN** el sistema lo rechaza listando las postulaciones empatadas y el ranking sigue Preliminar

#### Scenario: CA-20.6 Emisión válida rechaza postulaciones bajo puntaje mínimo
- **GIVEN** un ranking Preliminar sin discrepancias ni empates pendientes, con una postulación de 85,00 DentroDelCorte, una de 70,00 en ListaDeEspera y una de 55,00 BajoPuntajeMinimo (mínimo 60,00)
- **WHEN** el Coordinador emite el ranking con una fecha de vigencia futura
- **THEN** el ranking queda Emitido y se registra RankingEmitido con seleccionadas, lista de espera y vigencia
- **AND** se conforma la `ListaDeEspera` con la de 70,00 en posición 1 y se registra `ListaDeEsperaConformada`
- **AND** se registra PostulacionRechazada para la postulación de 55,00 y esta no figura en la lista de espera

#### Scenario: PresupuestoInsuficiente sin resolver no bloquea la emisión
- **GIVEN** un ranking Preliminar sin discrepancias ni empates, con un caso límite informativo de PresupuestoInsuficiente
- **WHEN** el Coordinador emite el ranking con una fecha de vigencia futura
- **THEN** el ranking queda Emitido respetando la línea de corte propuesta
