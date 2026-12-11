# panel-de-indicadores Specification

## Purpose

Mostrar a la Dirección los indicadores del programa en tiempo real desde un modelo de lectura propio (Área 7, HU-80).

## Requirements

### Requirement: Cuatro indicadores clave
El sistema MUST mostrar a la Dirección, para el periodo actual y todos los programas: postulantes activos por ciclo, tasa de aprobación, presupuesto ejecutado versus disponible por programa y becarios en riesgo de incumplimiento. (RF-40, HU-80 pasos 1 y 2, CA-80.1)

#### Scenario: CA-80.1 Panel del periodo actual
- **GIVEN** el periodo 2026-2 como Actual
- **WHEN** la Dirección abre el panel
- **THEN** ve los cuatro indicadores con sus valores de 2026-2

### Requirement: Postulantes activos por ciclo
El indicador de postulantes activos MUST contar, por ciclo, las postulaciones en estado Recibida, En verificación o En evaluación. (HU-80 paso 2)

#### Scenario: Conteo por ciclo
- **GIVEN** un ciclo con 40 postulaciones Recibidas, 25 En verificación, 10 En evaluación y 15 Otorgadas
- **WHEN** la Dirección ve el indicador
- **THEN** ese ciclo muestra 75 postulantes activos

### Requirement: Tasa de aprobación
La tasa de aprobación MUST calcularse como las postulaciones Otorgadas divididas entre las postulaciones con decisión final (Otorgada, Rechazada o No elegible); las demás MUST NOT contar. (HU-80 paso 2, CA-80.3)

#### Scenario: CA-80.3 Cuarenta por ciento
- **GIVEN** 10 postulaciones con decisión final, de las que 4 están Otorgadas
- **WHEN** la Dirección ve el indicador
- **THEN** la tasa de aprobación mostrada es 40 %

#### Scenario: Retiradas fuera del cálculo
- **GIVEN** 10 postulaciones con decisión final, 4 Otorgadas, y 3 postulaciones Retiradas
- **WHEN** la Dirección ve el indicador
- **THEN** la tasa sigue siendo 40 %

### Requirement: Presupuesto ejecutado versus disponible
El indicador de presupuesto MUST mostrar por programa el monto desembolsado, el comprometido y el disponible. (RF-40, HU-80 paso 2)

#### Scenario: Programa con desembolsos
- **GIVEN** un programa con presupuesto de 100.000, comprometido 60.000 y desembolsado 25.000
- **WHEN** la Dirección ve el indicador
- **THEN** ve desembolsado 25.000, comprometido 60.000 y disponible 40.000

### Requirement: Becarios en riesgo
El indicador de becarios en riesgo MUST incluir las becas en estado activo (RD-15) con permanencia "No cumple" o con un compromiso o reporte académico vencido, y MUST NOT incluir becas Concluidas ni Revocadas. (RD-15, HU-80 paso 2, CA-80.4)

#### Scenario: CA-80.4 Activo con permanencia No cumple
- **GIVEN** un becario Activo con permanencia No cumple y otro con beca Concluida y permanencia No cumple
- **WHEN** la Dirección ve el indicador
- **THEN** el primero aparece en becarios en riesgo y el segundo no

#### Scenario: Reporte académico vencido
- **GIVEN** un becario Activo con el reporte académico vencido
- **WHEN** la Dirección ve el indicador
- **THEN** aparece en becarios en riesgo

### Requirement: Actualización en tiempo real
El panel MUST actualizarse solo, en pocos segundos, cuando ocurre un evento que cambia un indicador, sin que el usuario recargue la página. (RF-40, HU-80 paso 4, CA-80.2)

#### Scenario: CA-80.2 Desembolso pagado
- **GIVEN** el panel abierto
- **WHEN** se confirma un desembolso como Pagado
- **THEN** el presupuesto ejecutado cambia sin recargar la página

### Requirement: Aislamiento de las operaciones
Los indicadores MUST calcularse desde un modelo de lectura separado de las operaciones transaccionales, de modo que consultar el panel no afecte postulaciones ni desembolsos. (RN-23, CA-80.5)

#### Scenario: CA-80.5 Alta carga
- **GIVEN** el panel abierto por la Dirección en un momento de alta carga
- **WHEN** los postulantes envían postulaciones y finanzas confirma desembolsos
- **THEN** esas operaciones no se ven afectadas, porque el panel lee de su propio modelo de lectura

### Requirement: Reconexión
Si se pierde la conexión en tiempo real, el panel MUST mostrar "Datos actualizados a las HH:MM" con la hora de la última actualización, reintentar la conexión y ponerse al día al reconectar. (HU-80 FA-2, CA-80.6)

#### Scenario: CA-80.6 Caída de la conexión
- **GIVEN** el panel abierto con datos actualizados a las 10:15
- **WHEN** se cae la conexión en tiempo real y vuelve a las 10:20
- **THEN** mientras está caída muestra "Datos actualizados a las 10:15"
- **AND** al reconectar carga los datos al día

### Requirement: Filtros y detalle
El sistema MUST permitir filtrar el panel por periodo, programa o universidad y ver la lista que compone cada indicador; el detalle MUST mostrar datos socioeconómicos solo a quien tenga ese permiso. Sin datos, MUST mostrar el indicador en cero con "Sin datos para este filtro". (HU-80 paso 3, FA-1, FA-3, RD-25)

#### Scenario: FA-1 Detalle de becarios en riesgo
- **GIVEN** una usuaria de Dirección sin el permiso ver datos socioeconómicos
- **WHEN** hace clic en becarios en riesgo
- **THEN** ve la lista de becarios en riesgo sin sus datos socioeconómicos

#### Scenario: FA-3 Filtro sin datos
- **GIVEN** una universidad sin becarios en 2026-2
- **WHEN** la Dirección filtra el panel por esa universidad
- **THEN** los indicadores aparecen en cero con "Sin datos para este filtro"

### Requirement: Acceso al panel
Solo usuarios con el permiso de ver el panel de indicadores (por defecto, la Dirección) MUST acceder al panel. (HU-80 FA-4)

#### Scenario: FA-4 Sin permiso
- **GIVEN** un Coordinador sin el permiso ver panel de indicadores
- **WHEN** intenta abrir el panel
- **THEN** recibe acceso denegado
