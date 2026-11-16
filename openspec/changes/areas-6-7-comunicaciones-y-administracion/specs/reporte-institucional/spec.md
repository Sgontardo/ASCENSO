# Spec Delta: reporte-institucional

## Purpose

Dar a la Dirección una vista consolidada de todos los programas (postulantes, becarios activos, presupuesto gestionado y desembolsado) filtrable por periodo, universidad, carrera y programa, sin afectar las operaciones diarias (RF-34; HU-69).

## ADDED Requirements

### Requirement: Totales consolidados
El sistema MUST mostrar, para todos los programas, el total de postulaciones por estado, los becarios con beca Activa o Renovada, el presupuesto gestionado (suma de aportes) y el presupuesto desembolsado, para el periodo actual por defecto. (RF-34, CA-69.1)

#### Scenario: Doce programas
- **GIVEN** 12 programas con actividad en 2026-2, que es el periodo actual
- **WHEN** la Dirección abre el consolidado institucional
- **THEN** ve las postulaciones por estado, los becarios activos, el presupuesto gestionado y el desembolsado de los 12 programas

### Requirement: Filtros y agrupaciones
El sistema MUST permitir filtrar y agrupar el consolidado por periodo académico, universidad, carrera y programa, y recalcular los totales con esos criterios. (RF-34, CA-69.2)

#### Scenario: Filtro por carrera
- **GIVEN** becarios de Ingeniería Informática en tres universidades
- **WHEN** la Dirección filtra por carrera Ingeniería Informática
- **THEN** los totales corresponden solo a esa carrera en todas las universidades

#### Scenario: Periodo anterior
- **GIVEN** el periodo 2025-2 en estado Anterior
- **WHEN** la Dirección filtra por 2025-2
- **THEN** obtiene los totales de ese periodo

### Requirement: Sin afectar las operaciones diarias
El sistema MUST resolver el consolidado sin degradar el tiempo de respuesta de postulaciones, evaluaciones ni desembolsos, aun cuando crezca el volumen de datos. (RN-23, CA-69.3)

#### Scenario: Consulta grande en horario pico
- **GIVEN** una ventana de postulación abierta con postulantes enviando postulaciones
- **WHEN** la Dirección consulta el consolidado de todos los periodos y programas
- **THEN** el tiempo de respuesta del envío de postulaciones no se degrada

### Requirement: Fecha de actualización visible
El consolidado MUST indicar la fecha y hora de los datos que muestra. (CA-69.4)

#### Scenario: Vista abierta
- **GIVEN** la Dirección en el consolidado institucional
- **WHEN** se muestran los totales
- **THEN** la vista indica la fecha y hora de actualización de los datos

### Requirement: Sin datos para los filtros
Si los filtros no tienen datos, el sistema MUST mostrar los totales en cero y conservar los filtros. (HU-69 FA-2)

#### Scenario: Universidad sin becarios en el periodo
- **GIVEN** una universidad sin postulantes ni becarios en 2026-2
- **WHEN** la Dirección filtra por esa universidad y 2026-2
- **THEN** los totales aparecen en cero y los filtros se conservan

### Requirement: Exportación del consolidado
El sistema MUST permitir exportar la vista en CSV o PDF; si la exportación tarda, MUST generarla en segundo plano y notificar al usuario cuando esté lista. Cada exportación MUST registrarse en la bitácora. (HU-69 paso 4, FA-1)

#### Scenario: Exportación grande
- **GIVEN** una exportación de todos los periodos y programas
- **WHEN** la Dirección la solicita en PDF
- **THEN** el archivo se genera en segundo plano, la Dirección recibe un aviso al terminar y la bitácora registra la exportación con sus filtros

### Requirement: Acceso solo para Dirección
Solo la Dirección MUST acceder al consolidado institucional; un Coordinador o un Administrador financiero MUST recibir acceso denegado. (HU-69 FA-3, CA-69.5)

#### Scenario: Coordinador intenta abrirlo
- **GIVEN** un Coordinador de programa
- **WHEN** intenta abrir el consolidado institucional
- **THEN** el sistema le niega el acceso
