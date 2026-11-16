# Spec Delta: conflictos-de-interes

## Purpose

Permitir que Coordinadores y Dirección declaren un conflicto de interés con un postulante, excluirlos de forma permanente de toda decisión sobre esa persona y reasignar esas decisiones a otro responsable, dejando constancia (RF-39, regla transversal de conflicto; HU-79).

## ADDED Requirements

### Requirement: Declarar un conflicto
El sistema MUST permitir a un Coordinador o a la Dirección declarar un conflicto de interés con un postulante de su alcance, buscándolo sin abrir su expediente, con una causa (parentesco, relación académica, relación laboral, relación personal u otra) y una explicación no vacía, tras confirmar que no se puede deshacer. (HU-79)

#### Scenario: Declaración por parentesco
- **GIVEN** un Coordinador con un postulante de su programa que es su sobrino
- **WHEN** declara conflicto con causa parentesco y una explicación, y confirma
- **THEN** queda registrado ConflictoDeInteresDeclarado con el Coordinador, el postulante, la causa, la explicación, la fecha y la hora

#### Scenario: Explicación vacía
- **GIVEN** un Coordinador declarando un conflicto
- **WHEN** confirma sin escribir la explicación
- **THEN** el sistema no registra la declaración y pide la explicación

### Requirement: Exclusión de decisiones
Desde la declaración, el sistema MUST impedir al declarante ver el expediente y tomar decisiones sobre la postulación o la beca de ese postulante, y MUST quitarlas de sus bandejas. (RN-02, CA-79.1)

#### Scenario: Intento de decidir
- **GIVEN** un Coordinador que declaró conflicto con un postulante
- **WHEN** intenta verificar su postulación o proponer la suspensión de su beca
- **THEN** el servidor lo rechaza

### Requirement: Reasignación del responsable
Tras una declaración, el sistema MUST avisar a la Dirección para que asigne otro responsable de las decisiones sobre ese postulante; si el programa no tiene otro Coordinador, la Dirección MUST asumirlas. (HU-79 paso 6, FA-3, CA-79.2)

#### Scenario: Aviso a la Dirección
- **GIVEN** una declaración de conflicto confirmada por un Coordinador
- **WHEN** se registra la declaración
- **THEN** la Dirección recibe el aviso para asignar otro responsable

#### Scenario: Responsable asignado
- **GIVEN** un aviso de reasignación pendiente
- **WHEN** la Dirección asigna a otra Coordinadora como responsable alterna
- **THEN** la Coordinadora alterna puede decidir sobre ese postulante
- **AND** la bitácora registra ResponsableReasignado

### Requirement: Declaración de la Dirección
Si quien declara es un usuario de Dirección, otro usuario de Dirección MUST tomar las decisiones que le correspondían; si no hay otro Activo, el sistema MUST informarlo y la decisión MUST quedar pendiente. (HU-79 FA-2)

#### Scenario: Única Dirección con conflicto
- **GIVEN** un único usuario Activo de Dirección que declaró conflicto con un becario
- **WHEN** se requiere decidir la revocación de la beca de ese becario
- **THEN** el sistema informa que no hay otro usuario de Dirección y la decisión queda pendiente

### Requirement: Decisiones en curso al declarar
Al declarar, el sistema MUST descartar lo que el declarante tenía a medio hacer sin confirmar sobre ese postulante, y MUST conservar lo ya confirmado marcándolo en la bitácora como anterior a la declaración. (HU-79 FA-1)

#### Scenario: Verificación a medias
- **GIVEN** un Coordinador con una verificación sin confirmar de la postulación de un postulante
- **WHEN** declara conflicto con ese postulante
- **THEN** la verificación sin confirmar se descarta
- **AND** las decisiones ya confirmadas se mantienen y quedan marcadas como anteriores a la declaración

### Requirement: Declaración irreversible y permanente
La declaración MUST NOT poder retirarse ni editarse, y MUST seguir vigente en el ciclo actual y en los siguientes, porque el conflicto es entre personas. (CA-79.3, CA-79.5)

#### Scenario: Intento de retiro
- **GIVEN** un conflicto declarado
- **WHEN** el Coordinador busca retirarlo
- **THEN** el sistema no ofrece esa opción

#### Scenario: Ciclo siguiente
- **GIVEN** un conflicto declarado en 2026-1
- **WHEN** el postulante vuelve a postular en 2026-2 a un programa del mismo Coordinador
- **THEN** el Coordinador sigue excluido de ese caso

### Requirement: Sin declaraciones duplicadas
Si ya existe una declaración de esa persona con ese postulante, el sistema MUST informarlo y MUST NOT crear otra. (HU-79 FA-4)

#### Scenario: Segunda declaración
- **GIVEN** una declaración existente de un Coordinador con un postulante
- **WHEN** el Coordinador intenta declarar de nuevo con el mismo postulante
- **THEN** el sistema informa que ya existe y no crea otra

### Requirement: Registro único compartido con el comité
Las declaraciones de los Miembros del comité (Área 2) MUST guardarse en el mismo registro de conflictos, con las mismas causas e irreversibilidad, para que el control de acceso las aplique igual. (RN-02, HU-17, HU-79 FA-5)

#### Scenario: Evaluador declara conflicto
- **GIVEN** un evaluador que declaró conflicto con un postulante al abrir su postulación
- **WHEN** ese evaluador intenta abrir otra postulación del mismo postulante
- **THEN** el sistema la trata como fuera de su alcance
