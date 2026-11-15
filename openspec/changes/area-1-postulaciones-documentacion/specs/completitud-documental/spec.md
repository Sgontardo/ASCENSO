## Purpose

Decidir al vencer la subsanación qué postulaciones pasan a evaluación por tener su documentación completa, y permitir anular con justificación un resultado No elegible en casos límite.

## ADDED Requirements

### Requirement: HU-10 Verificar automáticamente la completitud documental
Al vencer la fecha límite de subsanación, el sistema MUST cambiar a En evaluación cada postulación En verificación que cumple la completitud documental, y MUST cambiar a No elegible, con el motivo y la lista de documentos, cada una que no la cumple.

#### Scenario: CA-10.1 Completa pasa a evaluación
- **GIVEN** una postulación En verificación con sus 3 obligatorios Aprobados
- **WHEN** vence la fecha límite de subsanación
- **THEN** queda En evaluación

#### Scenario: CA-10.2 Rechazado sin reemplazo
- **GIVEN** una postulación con un obligatorio Rechazado sin versión nueva
- **WHEN** vence la fecha límite
- **THEN** queda No elegible con el motivo "Documentación incompleta" y el nombre de ese documento

#### Scenario: CA-10.3 Opcional rechazado no bloquea
- **GIVEN** una postulación con todos los obligatorios Aprobados y un opcional Rechazado
- **WHEN** vence la fecha límite
- **THEN** queda En evaluación

#### Scenario: CA-10.4 Motivo visible
- **GIVEN** una postulación No elegible
- **WHEN** el postulante la consulta
- **THEN** ve el motivo y la lista de documentos

#### Scenario: CA-10.5 Invisible al comité
- **GIVEN** una postulación No elegible
- **WHEN** un Miembro del comité consulta su bandeja
- **THEN** no la ve

#### Scenario: CA-10.6 No antes de tiempo
- **GIVEN** una fecha límite de subsanación que aún no vence
- **WHEN** se ejecuta el proceso programado
- **THEN** ninguna postulación del ciclo pasa a En evaluación ni a No elegible

#### Scenario: CA-10.7 Sin saltos
- **GIVEN** una postulación Recibida
- **WHEN** se ejecuta el proceso de completitud
- **THEN** el proceso no la cambia a En evaluación

### Requirement: HU-11 Anular el resultado No elegible en un caso límite
El sistema MUST permitir al Coordinador responsable anular un resultado No elegible, solo con justificación y antes de que se emita el ranking del ciclo, llevando la postulación a En evaluación o reabriendo su subsanación en En verificación.

#### Scenario: CA-11.1 Admitir a evaluación
- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador anula con la justificación "Constancia entregada en físico el 2026-11-29" y elige admitir
- **THEN** queda En evaluación
- **AND** la bitácora registra Coordinador, fecha y hora, justificación y estados anterior y nuevo

#### Scenario: CA-11.2 Reabrir subsanación
- **GIVEN** una postulación No elegible
- **WHEN** el Coordinador reabre la subsanación hasta 2026-12-03
- **THEN** queda En verificación y el postulante puede reemplazar documentos hasta esa fecha

#### Scenario: CA-11.3 Justificación obligatoria
- **GIVEN** una anulación sin justificación
- **WHEN** se confirma
- **THEN** no se aplica

#### Scenario: CA-11.4 Después del ranking
- **GIVEN** un ciclo con ranking emitido
- **WHEN** el Coordinador intenta anular
- **THEN** no se permite

#### Scenario: CA-11.5 Bitácora inmutable
- **GIVEN** una anulación registrada
- **WHEN** cualquier usuario intenta editarla o borrarla
- **THEN** no se permite
