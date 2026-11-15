## Purpose

Publicar los ciclos de postulación de los programas vigentes y mostrar a los postulantes las convocatorias abiertas con sus requisitos.

## ADDED Requirements

### Requirement: HU-03 Publicar la convocatoria de un ciclo de postulación
El sistema MUST publicar un ciclo de postulación solo para un programa Vigente, con fechas coherentes, al menos un documento obligatorio y un cupo que no exceda el cupo disponible del programa. MUST abrir y cerrar el ciclo automáticamente en sus fechas.

#### Scenario: CA-03.1 Publicación válida
- **GIVEN** un programa Vigente con cupo disponible de 20
- **WHEN** el Coordinador publica un ciclo con apertura 2026-11-10 08:00, cierre 2026-11-24 23:59, subsanación 2026-11-30 23:59, cupo 15 y dos documentos obligatorios
- **THEN** el ciclo queda Programado

#### Scenario: CA-03.2 Apertura y cierre automáticos
- **GIVEN** un ciclo Programado
- **WHEN** llega su fecha de apertura y luego su fecha de cierre
- **THEN** pasa a Abierto en la apertura
- **AND** pasa a Cerrado en el cierre

#### Scenario: CA-03.3 Orden de fechas
- **GIVEN** un ciclo con el cierre anterior a la apertura, o con la fecha límite de subsanación anterior al cierre
- **WHEN** se publica
- **THEN** se rechaza indicando la fecha que viola el orden

#### Scenario: CA-03.4 Cupo
- **GIVEN** un programa con cupo de becarios 25, 3 ofertas emitidas vigentes y 2 becas vigentes
- **WHEN** se publica un ciclo con cupo 21
- **THEN** se rechaza porque el cupo disponible es 20

#### Scenario: CA-03.5 Documento obligatorio
- **GIVEN** un ciclo sin documentos obligatorios
- **WHEN** se publica
- **THEN** se rechaza

#### Scenario: CA-03.6 Inmutabilidad en ventana
- **GIVEN** un ciclo Abierto
- **WHEN** el Coordinador intenta cambiar la fecha de cierre
- **THEN** se rechaza

#### Scenario: CA-03.7 Alcance
- **GIVEN** un Coordinador que no es el responsable del programa
- **WHEN** intenta publicar un ciclo de ese programa
- **THEN** se le niega el acceso

#### Scenario: CA-03.8 Programa no vigente
- **GIVEN** un programa Pendiente de aprobación
- **WHEN** el Coordinador intenta publicar un ciclo
- **THEN** se rechaza y se informa que el programa debe ser aprobado por la Dirección

#### Scenario: CA-03.9 Elegibilidad heredada
- **GIVEN** un programa cuya configuración aprobada admite solo Ingeniería Informática
- **WHEN** se publica un ciclo
- **THEN** la convocatoria muestra esa carrera como elegible y no permite cambiarla

### Requirement: HU-04 Consultar las convocatorias abiertas
El sistema MUST mostrar como convocatorias abiertas solo los ciclos de postulación en estado Abierto, con sus criterios de elegibilidad, documentos requeridos, cupo y fecha de cierre.

#### Scenario: CA-04.1 Solo abiertas
- **GIVEN** un ciclo Abierto, uno Programado y uno Cerrado
- **WHEN** el postulante consulta las convocatorias
- **THEN** solo el Abierto aparece como abierto

#### Scenario: CA-04.2 Información completa
- **GIVEN** un ciclo Abierto
- **WHEN** el postulante abre su detalle
- **THEN** ve criterios de elegibilidad, documentos requeridos con su carácter obligatorio u opcional, cupo, fecha de cierre y fecha límite de subsanación

#### Scenario: CA-04.3 Indicador de elegibilidad
- **GIVEN** un postulante de Ingeniería Informática y un programa que solo admite Medicina
- **WHEN** consulta ese ciclo
- **THEN** se le indica que su carrera no es elegible y no puede postular

#### Scenario: CA-04.4 Sin convocatorias
- **GIVEN** que no hay ciclos Abiertos
- **WHEN** el postulante consulta
- **THEN** ve el aviso y las próximas aperturas
