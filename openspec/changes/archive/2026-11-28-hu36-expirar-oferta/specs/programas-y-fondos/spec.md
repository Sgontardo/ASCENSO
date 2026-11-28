## ADDED Requirements

### Requirement: Expiración automática de ofertas no respondidas
Al pasar la fecha límite de respuesta, el sistema MUST cambiar cada oferta que siga Emitida a Expirada, MUST liberar su reserva de presupuesto y cupo y MUST registrar OfertaExpirada y PresupuestoLiberado con el actor Sistema para que se proponga al siguiente de la lista de espera. Una oferta expirada MUST NOT quedar como Rechazada. (HU-36, RF-15, RF-16)

#### Scenario: CA-36.1 Expiración
- **GIVEN** una oferta Emitida de 600 con fecha límite 2026-12-10 23:59 sin respuesta
- **WHEN** corre el proceso después de esa hora
- **THEN** queda Expirada y el comprometido baja 600

#### Scenario: CA-36.2 Llamado al siguiente
- **GIVEN** una oferta que expira
- **WHEN** el proceso la procesa
- **THEN** se registra OfertaExpirada para que el Área 2 proponga al siguiente de la lista de espera

#### Scenario: CA-36.5 Expirada no es Rechazada
- **GIVEN** una oferta vencida sin respuesta
- **WHEN** expira
- **THEN** su estado es Expirada

#### Scenario: Oferta todavía en plazo
- **GIVEN** una oferta Emitida cuya fecha límite no ha pasado
- **WHEN** corre el proceso
- **THEN** sigue Emitida

### Requirement: Expiración sin duplicados y respetando las respuestas a tiempo
El proceso MUST procesar solo las ofertas que siguen Emitidas: una oferta aceptada o rechazada antes de su fecha límite MUST NOT expirar, y correr el proceso más de una vez MUST NOT liberar la reserva dos veces. (HU-36 FA-1, FA-3)

#### Scenario: CA-36.3 Respuesta a tiempo
- **GIVEN** una aceptación registrada a las 23:58 del último día
- **WHEN** corre el proceso
- **THEN** la oferta no expira

#### Scenario: CA-36.4 Sin duplicados
- **GIVEN** que el proceso corre dos veces
- **WHEN** termina la segunda corrida
- **THEN** la reserva se liberó una sola vez
