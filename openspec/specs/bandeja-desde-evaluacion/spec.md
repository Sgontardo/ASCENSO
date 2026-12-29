# Bandeja de seleccionados de Evaluación

## Purpose

Preparar en Programas la bandeja de la HU-34 (RF-15) con las selecciones del ranking y las propuestas de lista de espera recibidas de Evaluación.

## Requirements

### Requirement: Recepción de seleccionados de Evaluación

Programas DEBE (MUST) recibir el ranking y las propuestas de lista de espera autenticados desde Evaluación y completar en Postulaciones los datos faltantes para habilitar la emisión de ofertas.

#### Scenario: Ranking con identificadores

- **WHEN** Programas recibe `RankingEmitido` con una lista de identificadores de postulaciones
- **THEN** agrega a la bandeja cada postulación seleccionada con su programa, ciclo y datos académicos, sin duplicar postulaciones ni reabrir una ya atendida

#### Scenario: Propuesta de lista de espera

- **WHEN** Programas recibe `PostulanteDeListaDeEsperaPropuesto` para una postulación del ciclo
- **THEN** la agrega a la bandeja con origen de lista de espera y con los datos que permiten emitir la oferta

#### Scenario: Error al consultar los datos de selección

- **WHEN** Postulaciones falla o los datos no corresponden al evento
- **THEN** Programas no confirma el evento ni aplica selecciones parciales, y Evaluación puede reintentar el mismo evento
