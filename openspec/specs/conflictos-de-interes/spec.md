# conflictos-de-interes Specification

## Purpose

Registrar los conflictos de interés del personal y reasignar sus decisiones a un responsable alterno (Área 7, HU-79).

## Requirements

### Requirement: Declarar un conflicto
El sistema MUST permitir a un Coordinador o a la Dirección declarar un conflicto de interés con un postulante de su alcance, buscándolo sin abrir su expediente, con una causa (parentesco, relación académica, relación laboral, relación personal u otra) y una explicación no vacía, previa confirmación de que no se puede deshacer. MUST registrar ConflictoDeInteresDeclarado con quién, con quién, la causa, la explicación y la hora. (RF-39, HU-79 pasos 1 a 4, CA-79.4)

#### Scenario: CA-79.4 Declaración registrada
- **GIVEN** un Coordinador del programa A y un postulante con postulación en A
- **WHEN** busca al postulante por cédula, elige la causa parentesco, escribe "es mi sobrino" y confirma
- **THEN** se registra ConflictoDeInteresDeclarado con el Coordinador, el postulante, la causa, la explicación y la hora

#### Scenario: Sin explicación
- **GIVEN** un Coordinador declarando un conflicto
- **WHEN** confirma sin escribir la explicación
- **THEN** el sistema no registra la declaración

#### Scenario: Búsqueda sin abrir el expediente
- **GIVEN** un Coordinador que busca a un postulante para declarar un conflicto
- **WHEN** el sistema muestra el resultado de la búsqueda
- **THEN** solo muestra nombre, cédula y programa, sin datos del expediente

### Requirement: Exclusión de decisiones
Desde la declaración, el sistema MUST impedir al declarante ver el expediente y tomar decisiones sobre la postulación o la beca de ese postulante, y MUST quitarlas de sus bandejas. (RN-02, HU-79 paso 5, CA-79.1)

#### Scenario: CA-79.1 Verificar o proponer suspensión
- **GIVEN** un Coordinador que declaró conflicto con un postulante
- **WHEN** intenta verificar su postulación o proponer la suspensión de su beca
- **THEN** el servidor lo rechaza

#### Scenario: Bandejas sin el postulante
- **GIVEN** un Coordinador que acaba de declarar conflicto con un postulante
- **WHEN** abre su bandeja de verificación
- **THEN** la postulación de ese postulante ya no aparece

### Requirement: Reasignación del responsable
Tras una declaración, el sistema MUST avisar a la Dirección para que asigne otro responsable de las decisiones sobre ese postulante y MUST registrar ResponsableReasignado al asignarlo; si el programa no tiene otro Coordinador, la Dirección MUST asumirlas. (HU-79 paso 6, FA-3, CA-79.2)

#### Scenario: CA-79.2 Aviso a la Dirección
- **GIVEN** una declaración confirmada por un Coordinador
- **WHEN** se registra la declaración
- **THEN** la Dirección recibe el aviso para asignar otro responsable

#### Scenario: FA-3 Sin otro Coordinador
- **GIVEN** un programa con un solo Coordinador, que declaró conflicto con un postulante
- **WHEN** hay que decidir sobre la postulación de ese postulante
- **THEN** la decisión le corresponde a la Dirección

### Requirement: Declaración de la Dirección
Si quien declara es un usuario de Dirección, otro usuario de Dirección MUST tomar las decisiones que le correspondían; si no hay otro Activo, el sistema MUST informarlo y la decisión MUST quedar pendiente. (HU-79 FA-2)

#### Scenario: FA-2 Única Dirección con conflicto
- **GIVEN** un único usuario Activo de Dirección que declaró conflicto con un becario
- **WHEN** hay que decidir la revocación de la beca de ese becario
- **THEN** el sistema informa que no hay otro usuario de Dirección y la decisión queda pendiente

### Requirement: Decisiones en curso al declarar
Al declarar, el sistema MUST descartar lo que el declarante tenía a medio hacer sin confirmar sobre ese postulante, y MUST conservar lo ya confirmado marcándolo en la bitácora como anterior a la declaración. (HU-79 FA-1)

#### Scenario: FA-1 Propuesta a medio hacer
- **GIVEN** un Coordinador con una propuesta de suspensión sin confirmar y una verificación ya confirmada del mismo postulante
- **WHEN** declara conflicto con ese postulante
- **THEN** la propuesta sin confirmar se descarta
- **AND** la verificación confirmada se mantiene y queda marcada en la bitácora como anterior a la declaración

### Requirement: Declaración irreversible y permanente
La declaración MUST NOT poder retirarse ni editarse, y MUST seguir vigente en el ciclo actual y en los siguientes, porque el conflicto es entre personas. (HU-79 postcondiciones, CA-79.3, CA-79.5)

#### Scenario: CA-79.3 Intento de retirar
- **GIVEN** un conflicto declarado
- **WHEN** el Coordinador busca cómo retirarlo
- **THEN** el sistema no ofrece esa opción y el servidor rechaza cualquier intento de retirarlo

#### Scenario: CA-79.5 Ciclo siguiente
- **GIVEN** un conflicto declarado en 2026-1
- **WHEN** el postulante vuelve a postular en 2026-2 a un programa del mismo Coordinador
- **THEN** el Coordinador sigue excluido

### Requirement: Sin declaraciones duplicadas
Si ya existe una declaración de esa persona con ese postulante, el sistema MUST informarlo y MUST NOT crear otra. (HU-79 FA-4)

#### Scenario: FA-4 Declaración repetida
- **GIVEN** un Coordinador que ya declaró conflicto con un postulante
- **WHEN** intenta declararlo de nuevo
- **THEN** el sistema informa que ya existe y no crea otra declaración

### Requirement: Declaración de miembros del comité
Si quien declara es un Miembro del comité, el sistema MUST aplicar el flujo de la HU-17, y el control de acceso MUST tratar esas declaraciones igual que las del personal. (RN-02, HU-17, HU-79 FA-5)

#### Scenario: FA-5 Evaluador
- **GIVEN** un Miembro del comité con una postulación asignada
- **WHEN** quiere declarar un conflicto con ese postulante
- **THEN** el sistema lo lleva a la declaración de la HU-17
- **AND** el control de acceso trata esa postulación como fuera de su alcance

### Requirement: Autorización dinámica por permiso en conflictos de interés
Las operaciones protegidas de conflictos de interés en `Ascenso.Administracion` MUST exigir sesión del personal con segundo factor y decidir el acceso por los permisos vigentes del tipo de usuario (`DeclararConflictoDeInteres` para declarar o consultar los propios; `GestionarUsuarios` para listar o asignar reasignaciones), incluyendo tipos personalizados `PersonalInterno` y aplicando cambios desde la siguiente operación. (RF-37, RF-39, HU-76, HU-77, HU-79)

#### Scenario: Tipo personalizado con permiso DeclararConflictoDeInteres puede declarar
- **GIVEN** un usuario interno activo de un tipo personalizado con rol `PersonalInterno`, permiso `DeclararConflictoDeInteres` y sesión con 2FA
- **WHEN** declara un conflicto de interés válido
- **THEN** el servidor acepta la declaración y crea la reasignación pendiente

#### Scenario: Personal sin permiso recibe 403 y se registra AccesoDenegado
- **GIVEN** un Coordinador cuyo tipo perdió `DeclararConflictoDeInteres`, o un usuario sin `GestionarUsuarios` intentando listar o asignar reasignaciones
- **WHEN** invoca la operación
- **THEN** el servidor responde `403` con el mensaje uniforme y registra `AccesoDenegado`
