## ADDED Requirements

### Requirement: Completitud documental al vencer la subsanación

Cada obligatorio MUST tener una versión vigente Cargada o Aprobada. Un obligatorio Rechazado sin reemplazo cuenta como faltante y los opcionales MUST NOT influir. La postulación completa MUST pasar a En evaluación, registrar `PostulacionEnEvaluacion` y notificar el resultado al postulante (RN-15, HU-10, D-02).

#### Scenario: CA-10.1 Completa pasa a evaluación

- **GIVEN** una postulación En verificación con sus 3 obligatorios Aprobados
- **WHEN** vence la fecha límite de subsanación
- **THEN** queda En evaluación
- **AND** se registra `PostulacionEnEvaluacion` con actor Sistema y se notifica al postulante

#### Scenario: CA-10.3 Opcional rechazado no bloquea

- **GIVEN** una postulación con todos los obligatorios Aprobados y un opcional Rechazado
- **WHEN** vence la fecha límite
- **THEN** queda En evaluación

#### Scenario: FA-2 Documentos sin revisar

- **GIVEN** una postulación con un obligatorio Cargado que el Coordinador no revisó
- **WHEN** vence la fecha límite
- **THEN** queda En evaluación
- **AND** el Coordinador recibe el aviso con ese documento como pasado sin revisión

### Requirement: Postulaciones incompletas quedan No elegible

Una postulación que no cumple la completitud MUST quedar No elegible con el motivo "Documentación incompleta" y la lista de documentos faltantes o rechazados, y se MUST registrar `PostulacionNoElegible`. El postulante MUST recibir una notificación con el motivo y MUST poder consultar ese motivo y esa lista, y la postulación MUST NOT aparecer en la bandeja del comité (RF-04, HU-10 FA-1).

#### Scenario: CA-10.2 Rechazado sin reemplazo

- **GIVEN** una postulación con un obligatorio "constancia de ingresos" Rechazado sin versión nueva
- **WHEN** vence la fecha límite
- **THEN** queda No elegible con el motivo "Documentación incompleta" y el documento "constancia de ingresos"

#### Scenario: CA-10.4 Motivo visible

- **GIVEN** una postulación No elegible
- **WHEN** el postulante la consulta
- **THEN** ve el motivo y la lista de documentos

#### Scenario: CA-10.5 Invisible al comité

- **GIVEN** una postulación No elegible
- **WHEN** el servicio de Evaluación solicita las postulaciones En evaluación del ciclo
- **THEN** no la recibe

### Requirement: Momento y alcance del proceso

El proceso MUST ejecutarse solo cuando la hora del servidor alcanza la fecha límite vigente: la del ciclo o, para postulaciones reabiertas en HU-11, su fecha propia (RD-130). El proceso del ciclo MUST esperar a que HU-07 termine el cierre. MUST procesar solo postulaciones En verificación; Recibidas y Retiradas MUST NOT cambiar (RN-26, HU-10 FA-3, CA-10.6, CA-10.7).

#### Scenario: CA-10.6 No antes de tiempo

- **GIVEN** una fecha límite que aún no vence
- **WHEN** se ejecuta el proceso
- **THEN** ninguna postulación del ciclo pasa a En evaluación ni a No elegible

#### Scenario: CA-10.7 Sin saltos

- **GIVEN** una postulación Recibida
- **WHEN** se ejecuta el proceso
- **THEN** no la cambia a En evaluación

#### Scenario: FA-3 Retirada

- **GIVEN** una postulación Retirada del ciclo
- **WHEN** se ejecuta el proceso
- **THEN** sigue Retirada

#### Scenario: RD-130 Fecha propia

- **GIVEN** una postulación reabierta hasta 2026-12-03 en un ciclo que ya se procesó
- **WHEN** llega el 2026-12-03 al vencer esa hora
- **THEN** se evalúa la completitud solo de esa postulación

#### Scenario: Cierre sin terminar al vencer la subsanación

- **GIVEN** un ciclo vencido cuyo proceso HU-07 sigue incompleto
- **WHEN** corre la completitud
- **THEN** se difiere el procesamiento y el resumen hasta que HU-07 complete el cierre

### Requirement: Proceso idempotente con resumen único

El proceso MUST usar una transacción por postulación y procesar solo las que siguen En verificación; al reanudarse o repetirse MUST NOT repetir cambios ni notificaciones. Al terminar el ciclo, MUST enviar al Coordinador un solo resumen con cuántas pasaron a En evaluación, cuántas quedaron No elegible y qué documentos pasaron sin revisar (RD-124, RD-131, HU-10 paso 7, FA-4).

#### Scenario: FA-4 Proceso interrumpido

- **GIVEN** un proceso interrumpido después de resolver 10 de 30 postulaciones
- **WHEN** se reanuda
- **THEN** resuelve solo las 20 que siguen En verificación
- **AND** cada postulación tiene un solo evento de resultado

#### Scenario: RD-131 Resumen al Coordinador

- **GIVEN** un ciclo con 25 postulaciones completas y 5 incompletas
- **WHEN** termina el proceso
- **THEN** el Coordinador recibe un solo resumen con 25 En evaluación y 5 No elegible

### Requirement: Postulaciones En evaluación para el Área 2

El sistema MUST exponer a los servicios internos autenticados las postulaciones En evaluación de un ciclo y el expediente de cada una (datos de la copia del perfil y enlaces firmados de sus documentos vigentes). El expediente MUST responder no encontrado para una postulación que no está En evaluación (CA-10.5, contrato con el Área 2).

#### Scenario: Expediente de una postulación En evaluación

- **GIVEN** una postulación En evaluación
- **WHEN** el servicio de Evaluación solicita su expediente con un token de servicio
- **THEN** recibe los datos de la copia del perfil y los enlaces de sus documentos vigentes

#### Scenario: Expediente de una No elegible

- **GIVEN** una postulación No elegible
- **WHEN** el servicio de Evaluación solicita su expediente
- **THEN** recibe no encontrado
