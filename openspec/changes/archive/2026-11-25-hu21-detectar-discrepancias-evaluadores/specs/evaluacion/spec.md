# Spec Delta

## ADDED Requirements

### Requirement: Calcular la discrepancia entre evaluadores
Durante la consolidación, el sistema MUST calcular para cada postulación En evaluación la diferencia entre el mayor y el menor puntaje de sus evaluaciones Enviadas, excluir las Anuladas y expresar el resultado con dos decimales. Con una sola evaluación MUST NOT calcular discrepancia. (RF-09, HU-21 pasos 1 y 2, FA-2, RD-07)

#### Scenario: CA-21.3 Tres evaluaciones
- **GIVEN** una postulación con evaluaciones Enviadas de 70,00, 75,00 y 95,00 y un umbral de 20,00
- **WHEN** se consolida el ciclo
- **THEN** la discrepancia calculada es 25,00

#### Scenario: FA-2 Una sola evaluación por excepción de evaluador único
- **GIVEN** una postulación con excepción de evaluador único y una sola evaluación Enviada
- **WHEN** se consolida el ciclo
- **THEN** no hay discrepancia que medir y la consolidación continúa con la siguiente postulación

#### Scenario: Las evaluaciones Anuladas no participan
- **GIVEN** una postulación con evaluaciones Enviadas de 85,00 y 60,00 y una evaluación Anulada de 10,00
- **WHEN** se consolida el ciclo
- **THEN** la discrepancia se calcula como 85,00 menos 60,00 y no como 85,00 menos 10,00

### Requirement: Marcar En discrepancia al superar el umbral
El sistema MUST marcar En discrepancia y guardar la discrepancia calculada solo cuando esta supere estrictamente el umbral de la rúbrica del ciclo. Una diferencia menor o igual al umbral MUST NOT producir la marca. La consulta del ranking MUST exponer la marca derivada como EnDiscrepancia. (RF-09, HU-21 paso 3, FA-1, CA-21.1 a CA-21.3, RD-90)

#### Scenario: CA-21.1 Supera el umbral
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 85,00 y 60,00
- **WHEN** se consolida el ciclo
- **THEN** la postulación queda En discrepancia con discrepancia 25,00 y EnDiscrepancia verdadero

#### Scenario: CA-21.2 Igual al umbral
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 80,00 y 60,00
- **WHEN** se consolida el ciclo
- **THEN** la postulación no queda En discrepancia y EnDiscrepancia es falso

#### Scenario: CA-21.3 Se usa el rango completo de puntajes
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 70,00, 75,00 y 95,00
- **WHEN** se consolida el ciclo
- **THEN** la postulación queda En discrepancia con discrepancia 25,00

### Requirement: En discrepancia es una marca y no un estado
En discrepancia MUST ser una marca derivada de la posición del ranking y MUST NOT cambiar el estado de la postulación, que permanece En evaluación. Una postulación con discrepancia sin resolver MUST NOT quedar en un ranking Emitido. (HU-21 CA-21.5 y postcondiciones, RN-09, RD-90)

#### Scenario: CA-21.5 La postulación conserva su estado
- **GIVEN** una postulación En evaluación cuya posición quedó En discrepancia
- **WHEN** se consultan la marca y el estado de la postulación
- **THEN** la posición aparece En discrepancia
- **AND** la postulación sigue En evaluación

#### Scenario: Discrepancia pendiente bloquea la emisión
- **GIVEN** un ranking Preliminar con una postulación En discrepancia sin resolver
- **WHEN** el Coordinador intenta emitir el ranking
- **THEN** el sistema lo rechaza y el ranking permanece Preliminar

### Requirement: Bitácora de cada discrepancia detectada
Por cada postulación marcada, el sistema MUST registrar DiscrepanciaDetectada con postulación, puntajes considerados, discrepancia y umbral, en la misma transacción que la consolidación. Una postulación no marcada o una consolidación rechazada MUST NOT generar ese registro. (RN-03, RF-35, HU-21 paso 4 y Bitácora)

#### Scenario: Registro completo de la discrepancia
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 85,00 y 60,00
- **WHEN** se confirma la consolidación
- **THEN** la bitácora contiene DiscrepanciaDetectada con la postulación, los puntajes 85,00 y 60,00, discrepancia 25,00 y umbral 20,00

#### Scenario: Sin marca no hay registro de detección
- **GIVEN** una postulación cuya discrepancia es igual al umbral
- **WHEN** se confirma la consolidación
- **THEN** no se registra DiscrepanciaDetectada para esa postulación

#### Scenario: La bitácora y la marca son atómicas
- **GIVEN** una consolidación que detecta una discrepancia
- **WHEN** el registro en bitácora no puede confirmarse
- **THEN** la consolidación tampoco se confirma

### Requirement: Resumen de discrepancias de cada consolidación
Al terminar una consolidación exitosa, RankingConsolidado MUST incluir la lista de discrepancias pendientes detectadas en esa ejecución, con postulación, nombre, discrepancia y umbral, o una lista vacía si no hay ninguna, sin notas ni puntajes individuales. Los mensajes anteriores sin ese resumen o con el campo nulo MUST interpretarse con lista vacía. (HU-21 paso 5, RD-88, RD-89)

#### Scenario: Resumen con dos postulaciones
- **GIVEN** una consolidación que marca dos postulaciones
- **WHEN** se registra RankingConsolidado
- **THEN** su resumen contiene ambas postulaciones con la discrepancia y el umbral de cada una

#### Scenario: Resumen sin discrepancias
- **GIVEN** una consolidación sin postulaciones En discrepancia
- **WHEN** se registra RankingConsolidado
- **THEN** su resumen de discrepancias está vacío

#### Scenario: Mensaje anterior sin resumen o con campo nulo
- **GIVEN** un RankingConsolidado publicado antes de incorporar el resumen o con `"discrepancias": null`
- **WHEN** se deserializa el mensaje
- **THEN** la propiedad Discrepancias es una lista vacía no nula

### Requirement: Una alerta al Coordinador por consolidación
Al terminar una consolidación con discrepancias pendientes, el sistema MUST publicar en el outbox un único evento RankingConsolidado con la lista completa para alertar en segundo plano al Coordinador; sin pendientes, MUST publicar la lista vacía. Una falla temporal del outbox MUST NOT revertir la consolidación ni las marcas, conservando el mensaje para reintento. (HU-21 paso 5, CA-21.4, RF-29, D-A2-09, RD-88)

#### Scenario: CA-21.4 Una alerta con ambas postulaciones
- **GIVEN** una consolidación que marca dos postulaciones
- **WHEN** termina la consolidación
- **THEN** el outbox registra un único evento RankingConsolidado cuya lista Discrepancias contiene ambas postulaciones con su discrepancia y el umbral

#### Scenario: Consolidación sin discrepancias
- **GIVEN** una consolidación sin discrepancias pendientes
- **WHEN** termina la consolidación
- **THEN** el outbox registra RankingConsolidado con la lista Discrepancias vacía

#### Scenario: Falla de entrega sin reversión
- **GIVEN** una consolidación confirmada con discrepancias en bitácora y outbox
- **WHEN** falla temporalmente el despacho del outbox hacia Comunicaciones
- **THEN** la consolidación, las marcas y la bitácora permanecen guardadas
- **AND** el mensaje en outbox se conserva pendiente para reintento sin duplicar el evento de origen

## MODIFIED Requirements

### Requirement: Consultar y recalcular un ranking Preliminar
El Coordinador responsable MUST poder consultar el ranking del ciclo con su estado, posiciones, discrepancias, monto estimado, ubicación, casos límite, alertas, cupo y presupuesto restantes y si puede emitirse. Mientras esté Preliminar, volver a consolidar MUST recalcularlo con las evaluaciones vigentes, MUST reevaluar las marcas resueltas mediante EvaluacionAdicional y MUST conservar sin reevaluar únicamente las resueltas por DecisionJustificada; si ya está Emitido, MUST rechazarse. (HU-20 paso 7, FA-6, CA-20.7, RD-85, RD-87; HU-21 FA-3)

#### Scenario: FA-6 Recalcular ranking Preliminar
- **GIVEN** un ranking Preliminar existente para el ciclo
- **WHEN** el Coordinador ejecuta nuevamente la consolidación
- **THEN** el ranking Preliminar se recalcula con las condiciones y evaluaciones vigentes y se registra RankingConsolidado

#### Scenario: CA-20.7 Ranking Emitido no se recalcula
- **GIVEN** un ranking Emitido para el ciclo
- **WHEN** el Coordinador intenta recalcular la consolidación
- **THEN** el sistema lo rechaza informando que el ranking ya fue emitido y no puede modificarse

#### Scenario: HU-21 FA-3 Reevaluar tras una EvaluacionAdicional
- **GIVEN** un ranking Preliminar con una discrepancia asociada a EvaluacionAdicional y una nueva evaluación Enviada
- **WHEN** el Coordinador vuelve a consolidar
- **THEN** el sistema calcula nuevamente la discrepancia con todas las evaluaciones Enviadas vigentes
- **AND** marca En discrepancia si el nuevo resultado supera el umbral

#### Scenario: HU-21 FA-3 Conservar una DecisionJustificada
- **GIVEN** un ranking Preliminar con una discrepancia resuelta por DecisionJustificada
- **WHEN** el Coordinador vuelve a consolidar
- **THEN** la resolución justificada se conserva y la postulación no vuelve a quedar pendiente por esa discrepancia
- **AND** no se registra un nuevo DiscrepanciaDetectada para esa postulación
