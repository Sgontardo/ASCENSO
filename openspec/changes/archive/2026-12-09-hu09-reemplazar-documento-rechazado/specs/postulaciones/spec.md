## ADDED Requirements

### Requirement: Aviso de documentación por corregir

Al abrir una postulación con documentos Rechazados, el sistema MUST mostrar al postulante cada documento rechazado con su motivo y la fecha límite de subsanación vigente (RN-16, HU-09 paso 2).

#### Scenario: CA-09.1 Ver el motivo

- **GIVEN** un documento Rechazado con el motivo "Ilegible"
- **WHEN** el postulante abre su postulación
- **THEN** ve el documento, el motivo "Ilegible" y la fecha límite de subsanación

### Requirement: Reemplazo de un documento rechazado dentro del plazo

El sistema MUST permitir reemplazar un documento cuya versión vigente está Rechazada, obligatorio u opcional (RD-129), solo con la postulación En verificación y antes de la fecha límite vigente según la hora del servidor. El archivo MUST validarse como en la carga (RD-01) y almacenarse como versión nueva Cargada; se MUST registrar `DocumentoReemplazado` (RN-16, HU-09 pasos 3 a 6, FA-2).

#### Scenario: CA-09.2 Reemplazo en plazo

- **GIVEN** la fecha límite 2026-11-30 23:59 y un documento Rechazado
- **WHEN** el postulante lo reemplaza el 2026-11-28 con un PDF válido
- **THEN** queda Cargado con la versión nueva
- **AND** el Coordinador es notificado de un documento subsanado por revisar

#### Scenario: FA-2 Archivo inválido

- **GIVEN** un documento Rechazado dentro del plazo
- **WHEN** el postulante sube un archivo .docx
- **THEN** no se almacena, se indican formatos y tamaño permitidos y el documento sigue Rechazado

#### Scenario: RD-129 Opcional rechazado

- **GIVEN** un documento opcional Rechazado dentro del plazo
- **WHEN** el postulante lo reemplaza
- **THEN** queda Cargado con la versión nueva

### Requirement: Plazo de subsanación sin extensión

Vencida la fecha límite vigente, el sistema MUST mostrar el documento rechazado y su motivo, MUST NOT ofrecer Reemplazar documento y MUST informar que la fecha límite pasó (RN-14, HU-09 FA-1).

#### Scenario: CA-09.3 Reemplazo fuera de plazo

- **GIVEN** la fecha límite 2026-11-30 23:59
- **WHEN** el postulante intenta reemplazar el documento el 2026-12-01
- **THEN** no se permite e informa que la fecha límite pasó

### Requirement: Historial de la subsanación

La versión rechazada MUST conservarse con su motivo y su archivo, y el Coordinador MUST ver ambas versiones. Si la versión nueva también se rechaza, el postulante MUST poder reemplazarla otra vez mientras no venza el plazo, sin límite de intentos (D-06, HU-09 FA-3).

#### Scenario: CA-09.4 Historial

- **GIVEN** un documento reemplazado
- **WHEN** el Coordinador lo consulta
- **THEN** ve la versión rechazada con su motivo y la versión nueva

#### Scenario: FA-3 Nuevo rechazo

- **GIVEN** una versión 2 rechazada dentro del plazo
- **WHEN** el postulante sube una versión 3
- **THEN** la versión 3 queda Cargada y las versiones 1 y 2 siguen en el historial

### Requirement: Solo documentos rechazados

Con el ciclo Cerrado, el sistema MUST NOT permitir reemplazar documentos cuya versión vigente esté Cargada o Aprobada (HU-09 FA-4).

#### Scenario: CA-09.5 Solo rechazados

- **GIVEN** un documento Aprobado con el ciclo Cerrado
- **WHEN** el postulante intenta reemplazarlo
- **THEN** no se permite

### Requirement: Primera carga de obligatorios durante una reapertura

Cuando HU-11 reabra la subsanación, el dueño MUST poder cargar por primera vez un obligatorio faltante antes de su fecha propia. Se aplican las validaciones de HU-06. La primera versión queda Cargada, se registra `DocumentoCargado` y el Coordinador recibe un aviso para revisarla.

#### Scenario: Faltante sin versión

- **GIVEN** una postulación reabierta en plazo con un obligatorio sin versión
- **WHEN** el dueño sube un archivo válido
- **THEN** se registra la primera versión Cargada y se avisa al Coordinador

#### Scenario: Faltante fuera de reapertura

- **GIVEN** una postulación sin reapertura vigente
- **WHEN** se intenta cargar un obligatorio sin versión por subsanación
- **THEN** se rechaza la carga
