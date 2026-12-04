## ADDED Requirements

### Requirement: Recibidas pasan a En verificación al cerrar el ciclo

Cuando un ciclo pasa a Cerrado, el sistema MUST cambiar cada postulación Recibida de ese ciclo a En verificación y registrar `PostulacionEnVerificacion` con actor Sistema. Al terminar, ninguna postulación del ciclo MUST quedar Recibida (RF-03, RF-04, HU-07 pasos 2 y 3, D-01).

#### Scenario: CA-07.1 Transición al cierre

- **GIVEN** un ciclo con 50 postulaciones Recibidas y cierre 2026-11-24 23:59
- **WHEN** llega esa hora
- **THEN** el ciclo queda Cerrado
- **AND** las 50 postulaciones quedan En verificación con un `PostulacionEnVerificacion` cada una

#### Scenario: Sin saltos

- **GIVEN** un ciclo que todavía está Abierto
- **WHEN** se ejecuta el proceso de cierre
- **THEN** ninguna postulación de ese ciclo cambia de estado

### Requirement: Postulaciones en preparación quedan sin efecto

Al cerrar el ciclo, cada postulación en preparación MUST quedar sin efecto: no pasa a ningún estado del PRD, MUST NOT poder enviarse y deja de contar para RD-02. El sistema MUST registrar `PostulacionSinEfecto` en la bitácora (RD-125, HU-07 paso 4, HU-05 FA-4).

#### Scenario: CA-07.3 No enviadas

- **GIVEN** una postulación en preparación sin enviar
- **WHEN** el ciclo cierra
- **THEN** no pasa a ningún estado del PRD
- **AND** ya no puede enviarse

### Requirement: Retiradas intactas y retiro simultáneo

El proceso MUST NOT cambiar las postulaciones Retiradas. Si un retiro y el cierre ocurren a la vez sobre la misma postulación, MUST prevalecer el primer cambio registrado y la postulación MUST quedar en un solo estado (RN-26, HU-07 FA-1 y FA-4).

#### Scenario: CA-07.2 Retiradas intactas

- **GIVEN** una postulación Retirada en el ciclo
- **WHEN** el ciclo cierra
- **THEN** sigue Retirada

#### Scenario: FA-4 Retiro simultáneo

- **GIVEN** una postulación Recibida cuyo postulante confirma el retiro en el mismo instante del cierre
- **WHEN** ambos cambios se procesan
- **THEN** la postulación queda Retirada o En verificación, nunca ambas
- **AND** solo se registra el evento del cambio que prevaleció
- **AND** si ganó el cierre, se rechaza la confirmación de retiro sobre Recibida; HU-13 permite confirmar de nuevo desde En verificación

### Requirement: Proceso idempotente y reanudable

El proceso MUST procesar cada postulación en su propia transacción y solo si sigue en el estado de origen. Si se interrumpe o se ejecuta dos veces para el mismo cierre, cada postulación MUST tener un solo `PostulacionEnVerificacion` y una sola notificación; el resumen del ciclo MUST emitirse una sola vez (RD-124, HU-07 FA-3).

#### Scenario: CA-07.4 Sin duplicados

- **GIVEN** que el proceso se ejecuta dos veces para el mismo cierre
- **WHEN** termina la segunda ejecución
- **THEN** cada postulación tiene un solo `PostulacionEnVerificacion` y una sola notificación

#### Scenario: FA-3 Proceso interrumpido

- **GIVEN** un proceso interrumpido después de procesar 20 de 50 postulaciones
- **WHEN** se reanuda
- **THEN** procesa solo las 30 que siguen Recibidas
- **AND** el Coordinador recibe un solo resumen con el total de 50

### Requirement: Notificaciones del cierre

Cada postulación que pasa a En verificación MUST publicar el evento con la fecha límite de subsanación para notificar al postulante. Al terminar el ciclo, el sistema MUST notificar una sola vez al Coordinador el total de postulaciones en verificación e informar cuando el total sea cero. Solo MUST indicar que no se recibieron postulaciones si no existió ningún envío (RF-29, HU-07 pasos 5 y 6, FA-2, RD-131).

#### Scenario: CA-07.5 Notificación al postulante

- **GIVEN** una postulación que pasa a En verificación en un ciclo con subsanación hasta 2026-11-30 23:59
- **WHEN** se procesa
- **THEN** el postulante recibe un correo con la fecha límite 2026-11-30 23:59

#### Scenario: FA-2 Ciclo sin postulaciones

- **GIVEN** un ciclo en el que no se envió ninguna postulación
- **WHEN** cierra
- **THEN** el ciclo queda Cerrado
- **AND** el Coordinador recibe el aviso de que no se recibieron postulaciones

#### Scenario: RD-131 Resumen al Coordinador

- **GIVEN** un ciclo con 50 postulaciones Recibidas
- **WHEN** termina el proceso de cierre
- **THEN** el Coordinador recibe un solo resumen con 50 postulaciones en verificación
