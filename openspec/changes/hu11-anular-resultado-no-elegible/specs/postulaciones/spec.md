## ADDED Requirements

### Requirement: Anulación con justificación y destino

El Coordinador responsable, con verificación en dos pasos, MUST poder anular el resultado de una postulación No elegible indicando una justificación no vacía (máx. 1 000 caracteres) y un destino: Admitir a evaluación o Reabrir subsanación. Sin justificación, el sistema MUST NOT aplicar la anulación (RF-04, HU-11 pasos 1 a 4, FA-2).

#### Scenario: CA-11.3 Justificación obligatoria

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador confirma la anulación sin justificación
- **THEN** no se aplica y se señala que la justificación es obligatoria

#### Scenario: Solo No elegible

- **GIVEN** una postulación En evaluación
- **WHEN** el Coordinador intenta anular su resultado No elegible
- **THEN** no se permite

### Requirement: Admitir a evaluación

Con el destino Admitir a evaluación, la postulación MUST pasar a En evaluación, se MUST registrar `ResultadoNoElegibleAnulado` con Coordinador, fecha y hora, justificación, destino y estados anterior y nuevo, y se MUST notificar al postulante que fue admitida a evaluación (HU-11 pasos 5 y 6).

#### Scenario: CA-11.1 Admitir a evaluación

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador anula con la justificación "Constancia entregada en físico el 2026-11-29" y elige admitir
- **THEN** queda En evaluación
- **AND** la bitácora registra Coordinador, fecha y hora, justificación y estados No elegible y En evaluación

### Requirement: Reabrir la subsanación

Con una fecha propia futura, el sistema MUST reabrir la postulación en En verificación, conservar sus versiones y registrar `ResultadoNoElegibleAnulado` con la justificación, los estados y la fecha. MUST notificar qué debe cargar el postulante y hasta cuándo. HU-10 MUST reevaluar solo esa postulación cuando llegue su fecha propia (RD-133, D-08, HU-11 FA-1 y FA-4).

#### Scenario: CA-11.2 Reabrir subsanación

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador reabre la subsanación hasta 2026-12-03
- **THEN** queda En verificación
- **AND** el postulante puede reemplazar documentos hasta esa fecha

#### Scenario: FA-4 Fecha en el pasado

- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador reabre con una fecha límite de ayer
- **THEN** se rechaza la fecha y la postulación sigue No elegible

### Requirement: Solo antes del ranking

El sistema MUST permitir la anulación solo si el ranking del ciclo no se ha emitido (RD-132). La emisión y la anulación MUST coordinarse por ciclo. La ausencia de `RankingEmitido` en la proyección MUST NOT bastar para confirmar una anulación. Si ya se emitió, MUST NOT ofrecer la acción y MUST informar que el ranking fue emitido. Una postulación reabierta que vuelve a quedar No elegible MUST poder anularse otra vez antes del ranking (RD-134) (HU-11 FA-3).

#### Scenario: CA-11.4 Después del ranking

- **GIVEN** un ciclo con ranking emitido
- **WHEN** el Coordinador intenta anular
- **THEN** no se permite e informa que el ranking del ciclo ya fue emitido

#### Scenario: RD-134 Segunda anulación

- **GIVEN** una postulación reabierta que volvió a quedar No elegible y un ciclo sin ranking emitido
- **WHEN** el Coordinador la anula con justificación
- **THEN** se aplica la anulación

#### Scenario: El ranking se emitió y el evento sigue en tránsito

- **GIVEN** un ranking emitido aún ausente de la proyección del Área 1
- **WHEN** el Coordinador confirma la anulación
- **THEN** la postulación sigue No elegible y no se registra la anulación

### Requirement: Conflicto de interés y alcance

El sistema MUST NOT permitir la anulación a un Coordinador que no es el responsable del programa o que tiene un conflicto de interés declarado con el postulante (RN-02, HU-11 FA-5).

#### Scenario: FA-5 Conflicto de interés

- **GIVEN** un Coordinador con conflicto de interés declarado con el postulante
- **WHEN** intenta anular su resultado No elegible
- **THEN** no se permite

### Requirement: Bitácora inmutable de la anulación

La entrada `ResultadoNoElegibleAnulado` MUST quedar en la bitácora de forma permanente; ningún usuario ni servicio MUST poder editarla ni borrarla (RN-03, HU-11 CA-11.5).

#### Scenario: CA-11.5 Bitácora inmutable

- **GIVEN** una anulación registrada
- **WHEN** cualquier usuario intenta editarla o borrarla
- **THEN** no se permite y la entrada queda igual
