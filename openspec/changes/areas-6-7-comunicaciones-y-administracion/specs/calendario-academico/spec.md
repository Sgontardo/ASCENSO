# Spec Delta: calendario-academico

## Purpose

Mantener la secuencia de periodos académicos a los que se ligan programas, ciclos, reportes académicos y renovaciones, con un único periodo actual y sin interrumpir el trabajo en curso al cambiar de periodo (RF-38; HU-78).

## ADDED Requirements

### Requirement: Crear un periodo académico
El sistema MUST permitir solo a la Dirección crear un periodo con código único en formato AAAA-N, fecha de inicio anterior a la de fin y fechas que no se solapen con otro periodo; el periodo MUST quedar Futuro. (HU-78, CA-78.1)

#### Scenario: Periodo válido
- **GIVEN** el periodo 2026-1 Actual que termina el 2026-07-31
- **WHEN** la Dirección crea 2026-2 del 2026-09-01 al 2027-01-31
- **THEN** 2026-2 queda Futuro
- **AND** la bitácora registra PeriodoAcademicoCreado

#### Scenario: Fechas solapadas
- **GIVEN** 2026-1 hasta el 2026-07-31
- **WHEN** la Dirección crea 2026-2 desde el 2026-07-15
- **THEN** el sistema lo rechaza e indica el solapamiento

#### Scenario: Código inválido o repetido
- **GIVEN** un periodo 2026-2 existente
- **WHEN** la Dirección crea otro con código 2026-2 o con código "2026-II"
- **THEN** el sistema lo rechaza

### Requirement: Un único periodo actual
El sistema MUST tener en todo momento exactamente un periodo Actual. Al llegar la fecha de inicio de un periodo Futuro, MUST pasarlo a Actual y el Actual a Anterior. (RN-24, HU-78 paso 5, CA-78.3)

#### Scenario: Cambio automático
- **GIVEN** 2026-1 Actual y 2026-2 Futuro que inicia el 2026-09-01
- **WHEN** llega el 2026-09-01
- **THEN** 2026-2 queda Actual, 2026-1 queda Anterior y existe un solo periodo Actual
- **AND** la bitácora registra PeriodoActualCambiado con actor Sistema

### Requirement: Cambio anticipado
El sistema MUST permitir a la Dirección marcar un periodo Futuro como Actual antes de su fecha, con justificación y confirmación. (HU-78 FA-2)

#### Scenario: Activación anticipada
- **GIVEN** 2026-2 Futuro que inicia el 2026-09-01
- **WHEN** la Dirección lo activa el 2026-08-25 con justificación y confirma
- **THEN** 2026-2 queda Actual y 2026-1 Anterior
- **AND** la bitácora registra la justificación

### Requirement: Sin interrumpir el trabajo en curso
Cuando cambia el periodo actual, el sistema MUST NOT cancelar ni mover de periodo las renovaciones pendientes de evaluación, los reportes académicos por evaluar ni los desembolsos programados del periodo anterior. (RN-24, HU-78 FA-5, CA-78.4)

#### Scenario: Renovación pendiente
- **GIVEN** una solicitud de renovación de 2026-1 Pendiente de evaluación
- **WHEN** 2026-2 pasa a Actual
- **THEN** la solicitud sigue pendiente, ligada a 2026-1, y puede aprobarse

#### Scenario: Desembolso programado
- **GIVEN** un desembolso Programado de 2026-1 con fecha 2026-09-05
- **WHEN** 2026-2 pasa a Actual el 2026-09-01
- **THEN** el desembolso sigue Programado en 2026-1

### Requirement: Periodos anteriores consultables
Los periodos Anteriores MUST seguir disponibles para consultas y reportes y MUST NOT poder editarse. (RN-24, CA-78.5)

#### Scenario: Consulta histórica
- **GIVEN** 2025-2 Anterior
- **WHEN** un Coordinador filtra reportes por 2025-2
- **THEN** obtiene los datos de ese periodo

#### Scenario: Editar un periodo anterior
- **GIVEN** 2025-2 Anterior
- **WHEN** la Dirección intenta cambiar sus fechas
- **THEN** el sistema lo impide

### Requirement: Editar fechas
El sistema MUST permitir editar las fechas de un periodo Futuro, o solo la fecha de fin del periodo Actual si no se solapa con el siguiente. (HU-78 FA-3)

#### Scenario: Extender el periodo actual
- **GIVEN** 2026-1 Actual hasta el 2026-07-31 y 2026-2 desde el 2026-09-01
- **WHEN** la Dirección cambia el fin de 2026-1 al 2026-08-15
- **THEN** el cambio se guarda y la bitácora registra PeriodoAcademicoModificado

### Requirement: Eliminar un periodo
El sistema MUST permitir eliminar solo un periodo Futuro sin programas, ciclos ni becas ligados. (HU-78 FA-4, CA-78.6)

#### Scenario: Periodo con programa ligado
- **GIVEN** 2027-1 Futuro con un programa ligado
- **WHEN** la Dirección intenta eliminarlo
- **THEN** el sistema lo impide

### Requirement: Aviso de periodo siguiente faltante
Si faltan 30 días o menos para el fin del periodo Actual y no existe un periodo Futuro, el sistema MUST avisar a la Dirección. (HU-78 FA-6)

#### Scenario: Sin periodo siguiente
- **GIVEN** 2026-2 Actual que termina el 2027-01-31 y ningún periodo Futuro
- **WHEN** llega el 2027-01-01
- **THEN** la Dirección recibe el aviso de que falta el periodo siguiente

### Requirement: Primer periodo del calendario
Si el calendario no tiene periodos, el primer periodo creado cuya fecha de inicio ya pasó MUST quedar Actual. (Decisión D67-9 del equipo)

#### Scenario: Arranque del sistema
- **GIVEN** un calendario sin periodos el 2026-11-12
- **WHEN** la Dirección crea 2026-2 del 2026-09-01 al 2027-01-31
- **THEN** 2026-2 queda Actual
