# Spec Delta: panel-de-indicadores

## Purpose

Mostrar a la Dirección un panel con los indicadores clave de la Fundación que se actualiza solo a medida que ocurren los hechos, sin recargar la página y sin competir con las operaciones transaccionales (RF-40; HU-80).

## ADDED Requirements

### Requirement: Cuatro indicadores clave
El sistema MUST mostrar, para el periodo actual y todos los programas: postulantes activos por ciclo, tasa de aprobación, presupuesto ejecutado versus disponible por programa y becarios en riesgo de incumplimiento. (RF-40, CA-80.1)

#### Scenario: Apertura del panel
- **GIVEN** el periodo actual 2026-2
- **WHEN** la Dirección abre el panel de indicadores
- **THEN** ve los cuatro indicadores con sus valores de 2026-2

### Requirement: Postulantes activos por ciclo
El indicador de postulantes activos MUST contar, por ciclo, las postulaciones en estado Recibida, En verificación o En evaluación. (HU-80 paso 2)

#### Scenario: Conteo de activos
- **GIVEN** un ciclo con 40 postulaciones Recibidas, 25 En verificación, 10 En evaluación y 5 Otorgadas
- **WHEN** la Dirección ve el indicador
- **THEN** el ciclo muestra 75 postulantes activos

### Requirement: Tasa de aprobación
La tasa de aprobación MUST calcularse como las postulaciones Otorgadas divididas entre las postulaciones con decisión final (Otorgada, Rechazada o No elegible); las Retiradas MUST NOT contar. (HU-80 paso 2, CA-80.3)

#### Scenario: Cuatro de diez
- **GIVEN** 10 postulaciones con decisión final, de las cuales 4 están Otorgadas, y 2 postulaciones Retiradas
- **WHEN** la Dirección ve el indicador
- **THEN** la tasa de aprobación mostrada es 40 %

### Requirement: Presupuesto ejecutado versus disponible
El indicador de presupuesto MUST mostrar por programa el monto desembolsado, el comprometido y el disponible. (RF-40, HU-80 paso 2)

#### Scenario: Programa con desembolsos
- **GIVEN** un programa con presupuesto de 50.000, 20.000 comprometidos y 15.000 desembolsados
- **WHEN** la Dirección ve el indicador
- **THEN** el programa muestra 15.000 desembolsados, 20.000 comprometidos y 15.000 disponibles

### Requirement: Becarios en riesgo
El indicador de becarios en riesgo MUST incluir las becas en estado activo (Otorgada, Activa, Suspendida o Renovada) con permanencia "No cumple" o con un compromiso o reporte académico vencido, y MUST NOT incluir becas Concluidas ni Revocadas. (RD-15, CA-80.4)

#### Scenario: Becario activo que no cumple
- **GIVEN** un becario con beca Activa y permanencia "No cumple"
- **WHEN** la Dirección ve el indicador
- **THEN** el becario aparece en becarios en riesgo

#### Scenario: Beca concluida
- **GIVEN** un becario con beca Concluida y un reporte académico vencido de un periodo anterior
- **WHEN** la Dirección ve el indicador
- **THEN** el becario no aparece en becarios en riesgo

### Requirement: Actualización en tiempo real
El panel MUST actualizarse solo, en pocos segundos, cuando ocurre un evento que cambia un indicador, sin que el usuario recargue la página. (RF-40, CA-80.2)

#### Scenario: Desembolso pagado
- **GIVEN** el panel abierto por la Dirección
- **WHEN** se confirma un desembolso como Pagado
- **THEN** el presupuesto ejecutado cambia en el panel sin recargar la página

### Requirement: Aislamiento de las operaciones
Los indicadores MUST calcularse desde un modelo de lectura separado de las operaciones transaccionales, de modo que consultar el panel no afecte postulaciones ni desembolsos. (RN-23, CA-80.5)

#### Scenario: Alta carga
- **GIVEN** un cierre de ciclo en curso con alta carga de operaciones
- **WHEN** la Dirección consulta el panel
- **THEN** las operaciones de postulación y desembolso no se ven afectadas

### Requirement: Reconexión
Si se pierde la conexión en tiempo real, el panel MUST mostrar la hora de la última actualización, reintentar la conexión y ponerse al día al reconectar. (HU-80 FA-2, CA-80.6)

#### Scenario: Caída de la conexión
- **GIVEN** el panel abierto y actualizado a las 10:15
- **WHEN** se pierde la conexión en tiempo real
- **THEN** el panel muestra "Datos actualizados a las 10:15"
- **AND** al reconectar carga los datos al día

### Requirement: Filtros y detalle
El sistema MUST permitir filtrar el panel por periodo, programa o universidad y ver la lista que compone cada indicador; el detalle MUST mostrar datos socioeconómicos solo a quien tenga ese permiso. Sin datos, MUST mostrar el indicador en cero con "Sin datos para este filtro". (HU-80 paso 3, FA-1, FA-3; RD-25)

#### Scenario: Detalle de becarios en riesgo
- **GIVEN** un usuario de Dirección sin el permiso de ver datos socioeconómicos
- **WHEN** abre el detalle de becarios en riesgo
- **THEN** ve la lista de becarios sin ingreso ni composición familiar

#### Scenario: Filtro sin datos
- **GIVEN** un programa sin postulaciones en el periodo
- **WHEN** la Dirección filtra por ese programa
- **THEN** cada indicador aparece en cero con el texto "Sin datos para este filtro"

### Requirement: Acceso al panel
Solo usuarios con el permiso de ver el panel de indicadores (base: Dirección) MUST acceder al panel. (HU-80 FA-4)

#### Scenario: Usuario sin permiso
- **GIVEN** un Administrador financiero sin el permiso de ver el panel
- **WHEN** intenta abrir el panel de indicadores
- **THEN** el sistema le niega el acceso
