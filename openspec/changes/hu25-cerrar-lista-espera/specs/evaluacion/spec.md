# Spec Delta — Evaluacion (HU-25)

## MODIFIED Requirements

### Requirement: Casos alternos de lista vacía, monto insuficiente y lista vencida
Si al liberarse cupo no existen entradas `EnEspera`, el sistema MUST registrar `CupoReintegradoPorListaVacia` para informar al Coordinador. Si ninguna entrada `EnEspera` cabe en el presupuesto liberado, MUST registrar `PresupuestoLiberadoInsuficienteParaListaDeEspera` con ambos montos. Si llegó la fecha de vigencia (`hoy >= Vigencia.Hasta`) o la lista está cerrada, MUST NOT proponer a nadie. (FA-1 a FA-3, RD-105)

#### Scenario: FA-1 Lista vacía reintegra cupo y presupuesto
- **GIVEN** una lista de espera vigente sin entradas en estado `EnEspera`
- **WHEN** se libera un cupo con presupuesto de 1.000,00
- **THEN** no se propone a nadie y se registra `CupoReintegradoPorListaVacia` con el monto liberado en bitácora y outbox

#### Scenario: FA-2 Ninguna postulación cabe en el monto liberado
- **GIVEN** una lista vigente cuya primera entrada `EnEspera` tiene monto 1.000,00
- **WHEN** se libera un cupo con presupuesto de 800,00
- **THEN** ninguna entrada cambia a `Propuesta` y se registra `PresupuestoLiberadoInsuficienteParaListaDeEspera` indicando 800,00 liberados y 1.000,00 de la primera

#### Scenario: FA-3 Lista vencida no propone a nadie
- **GIVEN** una lista de espera cuya fecha de vigencia ya llegó o venció (`hoy >= Vigencia.Hasta`) o que ya está cerrada
- **WHEN** llega una liberación de cupo y presupuesto
- **THEN** el sistema no propone ninguna postulación ni emite eventos de propuesta

## ADDED Requirements

### Requirement: Cerrar la lista de espera al llegar la fecha de vigencia
Cuando llega la fecha de vigencia (`hoy >= Vigencia.Hasta`), el proceso programado MUST cerrar la lista de espera y marcar cada postulación pendiente (`EnEspera` o `Propuesta`) como `Rechazada` en la lista. Si la lista está vacía, MUST cerrarla sin cambios ni rechazos; si aún está vigente, MUST NOT cerrarla. (RF-10, RF-26, CA-25.1, FA-1, RD-105, RD-108)

#### Scenario: CA-25.1 Cierre con postulaciones pendientes al llegar la fecha de vigencia
- **GIVEN** una lista de espera abierta con 4 postulaciones pendientes y vigencia hasta `2027-01-15`
- **WHEN** el proceso programado se ejecuta al llegar la fecha `2027-01-15`
- **THEN** la lista queda cerrada (`EstaCerrada = true`) con la fecha y hora de cierre
- **AND** las 4 postulaciones quedan marcadas como `Rechazada` en la lista con el motivo `"No otorgada por falta de cupo o presupuesto"`

#### Scenario: FA-1 Lista vacía se cierra sin emitir rechazos
- **GIVEN** una lista de espera abierta sin entradas pendientes cuyo plazo de vigencia ya llegó
- **WHEN** el proceso programado ejecuta el cierre
- **THEN** la lista queda cerrada y `ListaDeEsperaCerrada` registra `CantidadDeRechazadas = 0` sin emitir eventos `PostulacionRechazada`

#### Scenario: Lista aún vigente no se cierra
- **GIVEN** una lista de espera abierta cuya fecha de vigencia es posterior a la fecha actual (`hoy < Vigencia.Hasta`)
- **WHEN** el proceso programado evalúa las listas pendientes de cierre
- **THEN** la lista permanece abierta (`EstaCerrada = false`), sus entradas no cambian y no se registran eventos de cierre

### Requirement: Preservar postulaciones ya otorgadas y bloquear llamados posteriores
Al cerrar una lista vencida, el sistema MUST conservar intactas las entradas en estado `Llamada` (cuya oferta ya fue emitida u otorgada) y pasar a `Rechazada` solo las pendientes. Una vez cerrada la lista, el sistema MUST NOT proponer nuevas postulaciones ante liberaciones de cupo y MUST mostrarla como `Cerrada` en la consulta. (CA-25.3, CA-25.4, FA-2, RD-108, RD-112)

#### Scenario: CA-25.3 y FA-2 Entradas Llamadas permanecen intactas al cerrar
- **GIVEN** una lista vencida con una entrada en estado `Llamada` (oferta emitida/otorgada) y dos entradas en `EnEspera` o `Propuesta`
- **WHEN** el proceso programado cierra la lista de espera
- **THEN** la entrada `Llamada` conserva su estado y fecha de llamada sin emitir `PostulacionRechazada`
- **AND** únicamente las dos entradas pendientes pasan a `Rechazada`

#### Scenario: CA-25.4 Sin llamados posteriores tras el cierre
- **GIVEN** una lista de espera cerrada
- **WHEN** se recibe posteriormente una liberación de cupo y presupuesto para ese ciclo
- **THEN** el sistema no propone a nadie de la lista y responde `ListaVencidaOCerrada`

#### Scenario: RD-112 Consulta del Coordinador muestra lista cerrada y rechazadas
- **GIVEN** una lista de espera cerrada con entradas `Llamada` y `Rechazada`
- **WHEN** el Coordinador responsable autenticado con `amr: otp` consulta `GET /lista-de-espera`
- **THEN** recibe `Estado = "Cerrada"`, `Entradas` vacío, las `Llamadas` y las `Rechazadas` separadas para trazabilidad

### Requirement: Notificación, bitácora y convergencia a estados finales
El cierre MUST registrar `ListaDeEsperaCerrada` (para aviso resumen al Coordinador) y `PostulacionRechazada` por cada rechazada con el motivo `"No otorgada por falta de cupo o presupuesto"` y actor `Sistema` en bitácora y outbox, sin modificar directamente el agregado de Postulaciones y conservando compatibilidad con HU-20. (CA-25.2, CA-25.5, RN-03, RN-26, RF-29, RF-35, RD-109)

#### Scenario: CA-25.2 y CA-25.5 Bitácora, outbox y no repetición de pendientes
- **GIVEN** una lista vencida con 2 postulaciones pendientes al llegar su fecha de vigencia
- **WHEN** el cierre se confirma en base de datos
- **THEN** en la misma transacción se guardan en bitácora y outbox un `ListaDeEsperaCerrada` (`CantidadDeRechazadas = 2`) y dos `PostulacionRechazada` con motivo `"No otorgada por falta de cupo o presupuesto"` y actor `Sistema`
- **AND** ninguna entrada de esa lista permanece en `EnEspera` ni `Propuesta`

#### Scenario: Compatibilidad retroactiva de PostulacionRechazada con HU-20
- **GIVEN** un evento `PostulacionRechazada` serializado por emisión de ranking bajo puntaje mínimo (HU-20) sin campo `Motivo` explícito
- **WHEN** se deserializa o se emite desde `Ranking.Emitir`
- **THEN** conserva su `PuntajeMinimo` aplicado y recibe un `Motivo` no vacío de puntaje insuficiente sin afectar el flujo de HU-20

### Requirement: Idempotencia, reanudación tras interrupción y concurrencia del cierre
El proceso programado Hangfire MUST cerrar cada ciclo vencido en una transacción independiente tomando `FOR UPDATE` sobre el ciclo y operando como actor `Sistema`. La re-ejecución sobre una lista cerrada o la reanudación tras una interrupción MUST ser idempotentes sin repetir rechazos ni notificaciones ya confirmadas. (FA-3, RF-26, RD-110, RD-111)

#### Scenario: FA-3 Idempotencia y reanudación tras interrupción parcial
- **GIVEN** dos ciclos con lista de espera vencida donde el primer ciclo se cerró y el segundo quedó pendiente tras una interrupción (o con un fallo transitorio del despachador de outbox)
- **WHEN** se reanuda el proceso programado de cierre
- **THEN** el primer ciclo ya cerrado no vuelve a generar `ListaDeEsperaCerrada` ni `PostulacionRechazada`
- **AND** únicamente el ciclo pendiente se cierra y emite sus eventos en bitácora y outbox

#### Scenario: Concurrencia entre cierre automático y retiro por oferta emitida
- **GIVEN** una lista de espera vencida cuya entrada `Propuesta` recibe `OfertaEmitida` al mismo tiempo que corre el proceso programado de cierre
- **WHEN** ambos comandos se ejecutan en paralelo sobre el mismo ciclo
- **THEN** ambos se serializan con `FOR UPDATE` sobre el ciclo sin estados contradictorios: si el retiro gana, la entrada queda `Llamada` y el cierre no la rechaza; si el cierre gana, la entrada pasa a `Rechazada`
