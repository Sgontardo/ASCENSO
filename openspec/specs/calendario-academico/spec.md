# calendario-academico Specification

## Purpose

Mantener los periodos académicos y el periodo actual que usan todas las áreas (Área 7, HU-78).

## Requirements

### Requirement: Crear un periodo académico
El sistema MUST permitir a la Dirección crear un periodo con código único de formato AAAA-N, fecha de inicio anterior a la de fin y fechas que no se solapen con otro periodo. El periodo MUST quedar Futuro y MUST registrarse PeriodoAcademicoCreado. (RF-38, HU-78 pasos 1 a 4, FA-1, CA-78.1, CA-78.2)

#### Scenario: CA-78.1 Nuevo periodo
- **GIVEN** el periodo 2026-1 Actual
- **WHEN** la Dirección crea 2026-2 con fechas válidas que no se solapan
- **THEN** 2026-2 queda Futuro
- **AND** se registra PeriodoAcademicoCreado

#### Scenario: CA-78.2 Solapamiento
- **GIVEN** 2026-1 hasta el 31/07
- **WHEN** la Dirección crea 2026-2 desde el 15/07
- **THEN** el sistema lo rechaza y no guarda

#### Scenario: FA-1 Código repetido o fechas invertidas
- **GIVEN** un periodo 2026-2 existente
- **WHEN** la Dirección intenta crear otro 2026-2, o un 2027-1 con fin anterior al inicio
- **THEN** el sistema indica el error y no guarda

### Requirement: Un único periodo actual
El sistema MUST tener en todo momento exactamente un periodo Actual. Al llegar la fecha de inicio de un periodo Futuro, el sistema MUST pasarlo a Actual, pasar el anterior a Anterior y registrar PeriodoActualCambiado. (RN-24, HU-78 paso 5, CA-78.3)

#### Scenario: CA-78.3 Cambio automático
- **GIVEN** 2026-1 Actual y 2026-2 Futuro con inicio el 2026-08-01
- **WHEN** llega el 2026-08-01
- **THEN** 2026-2 queda Actual y 2026-1 Anterior
- **AND** existe exactamente un periodo Actual
- **AND** se registra PeriodoActualCambiado

### Requirement: Cambio anticipado
La Dirección MUST poder marcar un periodo Futuro como Actual antes de su fecha de inicio, con una justificación y una confirmación; el cambio MUST aplicar las mismas reglas que el cambio automático. (HU-78 FA-2)

#### Scenario: FA-2 Adelantar el periodo
- **GIVEN** 2026-2 Futuro con inicio el 2026-08-01
- **WHEN** la Dirección lo marca como Actual el 2026-07-25 con la justificación "inicio adelantado por la universidad" y confirma
- **THEN** 2026-2 queda Actual y el anterior Anterior
- **AND** PeriodoActualCambiado registra la justificación

#### Scenario: Sin justificación
- **GIVEN** 2026-2 Futuro
- **WHEN** la Dirección intenta marcarlo como Actual sin justificación
- **THEN** el sistema lo rechaza

### Requirement: Editar periodos
El sistema MUST permitir editar solo las fechas de un periodo Futuro, o la fecha de fin del Actual si no se solapa con el siguiente, y MUST registrar PeriodoAcademicoModificado. Un periodo Anterior MUST NOT editarse. (HU-78 FA-3)

#### Scenario: FA-3 Extender el periodo actual
- **GIVEN** 2026-1 Actual hasta el 31/07 y 2026-2 desde el 15/08
- **WHEN** la Dirección extiende la fecha de fin de 2026-1 al 10/08
- **THEN** el cambio se guarda
- **AND** se registra PeriodoAcademicoModificado

#### Scenario: Periodo anterior
- **GIVEN** 2025-2 Anterior
- **WHEN** la Dirección intenta editar sus fechas
- **THEN** el sistema no lo permite

### Requirement: Eliminar periodos sin uso
El sistema MUST permitir eliminar solo un periodo Futuro que no tenga programas, ciclos ni becas ligados. (HU-78 FA-4, CA-78.6)

#### Scenario: CA-78.6 Periodo en uso
- **GIVEN** un periodo Futuro con un programa ligado
- **WHEN** la Dirección intenta eliminarlo
- **THEN** el sistema lo impide

#### Scenario: Periodo futuro sin uso
- **GIVEN** un periodo Futuro sin programas, ciclos ni becas ligados
- **WHEN** la Dirección lo elimina
- **THEN** el periodo deja de existir en el calendario

### Requirement: Sin interrumpir el trabajo en curso
Al cambiar el periodo actual, las renovaciones pendientes de evaluación, los reportes académicos por evaluar y los desembolsos programados del periodo anterior MUST seguir su curso; el sistema MUST NOT cancelarlos ni moverlos de periodo. (RN-24, HU-78 FA-5, CA-78.4)

#### Scenario: CA-78.4 Renovación en curso
- **GIVEN** una solicitud de renovación de 2026-1 Pendiente de evaluación
- **WHEN** 2026-2 pasa a Actual
- **THEN** la solicitud sigue pendiente, sigue ligada a 2026-1 y puede aprobarse

### Requirement: Periodos anteriores consultables
Los periodos Anteriores MUST seguir disponibles como filtro en consultas y reportes. (RN-24, CA-78.5)

#### Scenario: CA-78.5 Consulta histórica
- **GIVEN** 2025-2 Anterior
- **WHEN** un Coordinador filtra reportes por ese periodo
- **THEN** obtiene sus datos

### Requirement: Aviso de periodo siguiente faltante
Treinta días antes del fin del periodo Actual, si no existe un periodo Futuro, el sistema MUST avisar a la Dirección. (HU-78 FA-6)

#### Scenario: FA-6 Sin periodo siguiente
- **GIVEN** 2026-2 Actual hasta el 2026-12-15 y ningún periodo Futuro
- **WHEN** llega el 2026-11-15
- **THEN** la Dirección recibe un aviso para crear el periodo siguiente
