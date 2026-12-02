## ADDED Requirements

### Requirement: Bandeja de verificación

El sistema MUST mostrar al Coordinador responsable del programa, autenticado con verificación en dos pasos, las postulaciones En verificación del ciclo con número, postulante y cantidad de documentos Cargados, Aprobados y Rechazados. Al abrir una, MUST mostrar cada documento con tipo, carácter, estado, versión vigente e historial de versiones con sus motivos (RF-03, HU-08 pasos 1 a 4, FA-5).

#### Scenario: Bandeja del ciclo

- **GIVEN** un ciclo con 3 postulaciones En verificación y 1 Retirada
- **WHEN** el Coordinador responsable abre la bandeja
- **THEN** ve las 3 postulaciones con sus conteos de documentos

#### Scenario: FA-5 Documento reemplazado

- **GIVEN** un documento rechazado que el postulante reemplazó
- **WHEN** el Coordinador abre la postulación
- **THEN** ve la versión nueva Cargada y la rechazada en el historial con su motivo

#### Scenario: CA-08.6 Comité sin acceso

- **GIVEN** un Miembro del comité evaluador
- **WHEN** intenta abrir la bandeja de verificación
- **THEN** se le niega el acceso

### Requirement: Aprobar un documento

El Coordinador MUST poder aprobar la versión vigente Cargada de un documento; el documento queda Aprobado y se MUST registrar `DocumentoAprobado` con documento, versión, Coordinador, fecha y hora. La constancia obligatoria MUST acreditar la condición declarada de Matriculado o Admitido. Cuando todos los obligatorios están Aprobados, la postulación MUST quedar marcada como documentación verificada, sin cambiar de estado (RF-03, HU-08 pasos 5 a 7).

#### Scenario: CA-08.1 Aprobar

- **GIVEN** un documento Cargado de una postulación En verificación
- **WHEN** el Coordinador lo aprueba
- **THEN** queda Aprobado
- **AND** el evento registra quién y cuándo

#### Scenario: Documentación verificada

- **GIVEN** una postulación con 3 obligatorios, 2 ya Aprobados
- **WHEN** el Coordinador aprueba el tercero
- **THEN** la postulación queda marcada como documentación verificada y sigue En verificación

### Requirement: Rechazar un documento con motivo

Todo rechazo MUST tener un motivo no vacío, sin contar espacios, de hasta 500 caracteres (RD-128). El documento queda Rechazado, se MUST registrar `DocumentoRechazado` con el motivo y se MUST notificar al postulante el documento, el motivo y la fecha límite de subsanación vigente (RN-16, HU-08 FA-1 y FA-2).

#### Scenario: CA-08.2 Rechazar con motivo

- **GIVEN** un documento Cargado
- **WHEN** el Coordinador lo rechaza con el motivo "Constancia sin sello de la universidad"
- **THEN** queda Rechazado
- **AND** el postulante recibe un correo con ese motivo y la fecha límite de subsanación

#### Scenario: CA-08.3 Motivo obligatorio

- **GIVEN** un rechazo con el motivo vacío o solo con espacios
- **WHEN** se confirma
- **THEN** no se registra y se señala que el motivo es obligatorio

#### Scenario: Constancia que no acredita la condición declarada

- **GIVEN** una postulación que declara la condición Admitido y una constancia que no la acredita
- **WHEN** el Coordinador rechaza la constancia por ese motivo
- **THEN** la versión queda Rechazada y el postulante recibe el motivo y el plazo vigente

### Requirement: Revisión de la versión vigente

El Coordinador MUST revisar solo la versión vigente indicada en la solicitud; si el postulante la reemplazó mientras tanto, la acción MUST rechazarse con el estado actual (RD-126). Una versión ya Aprobada o Rechazada MUST NOT volver a decidirse (RD-127).

#### Scenario: RD-126 Versión desactualizada

- **GIVEN** un Coordinador que abrió la versión 1 y el postulante subió la versión 2
- **WHEN** el Coordinador aprueba la versión 1
- **THEN** se rechaza la acción e indica que hay una versión nueva por revisar

#### Scenario: RD-127 Decisión definitiva

- **GIVEN** una versión Aprobada
- **WHEN** el Coordinador intenta rechazarla
- **THEN** no se permite

### Requirement: Solo En verificación y dentro del plazo

El sistema MUST permitir aprobar o rechazar solo documentos de postulaciones En verificación y solo antes de la fecha límite vigente: la propia de la postulación si fue reabierta (HU-11) o la del ciclo. Vencido el plazo, MUST informar que la verificación terminó (RF-03, HU-08 FA-3).

#### Scenario: CA-08.4 Fuera de plazo

- **GIVEN** un ciclo cuya fecha límite de subsanación ya pasó
- **WHEN** el Coordinador intenta aprobar o rechazar
- **THEN** se rechaza la acción e informa que la verificación terminó

#### Scenario: CA-08.5 Solo En verificación

- **GIVEN** una postulación Recibida o En evaluación
- **WHEN** el Coordinador intenta verificar sus documentos
- **THEN** no se permite

#### Scenario: Fecha límite propia

- **GIVEN** una postulación reabierta hasta 2026-12-03 en un ciclo cuya subsanación venció el 2026-11-30
- **WHEN** el Coordinador revisa un documento el 2026-12-02
- **THEN** se permite

### Requirement: Conflicto de interés del Coordinador

Si el Coordinador tiene un conflicto de interés declarado con el postulante, el sistema MUST NOT mostrarle la postulación en la bandeja ni permitirle decidir sobre sus documentos, y MUST indicar que otra persona responsable debe verificarla (RN-02, HU-08 FA-4).

#### Scenario: FA-4 Conflicto de interés declarado

- **GIVEN** un Coordinador con un conflicto de interés declarado con un postulante
- **WHEN** abre la bandeja del ciclo
- **THEN** no ve la postulación de ese postulante
- **AND** si intenta abrirla directamente se le indica que otra persona responsable debe verificarla
