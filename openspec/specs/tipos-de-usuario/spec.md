# tipos-de-usuario Specification

## Purpose

Definir los tipos de usuario y sus permisos sobre una lista fija de operaciones, sin combinaciones incompatibles (Área 7, HU-76).

## Requirements

### Requirement: Catálogo de tipos de usuario
El sistema MUST mantener un catálogo de tipos de usuario con nombre único, cada uno con un conjunto de permisos tomado de una lista fija de operaciones definida por el sistema, e incluir los tipos base Coordinador de programa, Miembro del comité evaluador, Administrador financiero y Dirección. La Dirección MUST poder crear tipos nuevos y MUST registrarse TipoDeUsuarioCreado. (RF-37, HU-76 paso 1, FA-2)

#### Scenario: Tipos base
- **GIVEN** la plataforma recién instalada
- **WHEN** la Dirección abre Tipos de usuario
- **THEN** ve Coordinador de programa, Miembro del comité evaluador, Administrador financiero y Dirección con sus permisos

#### Scenario: FA-2 Nuevo tipo
- **GIVEN** la Dirección en Tipos de usuario
- **WHEN** crea el tipo "Asistente de programa" con el permiso verificar postulaciones
- **THEN** el tipo queda disponible para asignar a usuarios
- **AND** se registra TipoDeUsuarioCreado

#### Scenario: Nombre repetido
- **GIVEN** un tipo llamado "Asistente de programa"
- **WHEN** la Dirección intenta crear otro tipo con ese nombre
- **THEN** el sistema lo rechaza

### Requirement: Permisos incompatibles
El sistema MUST impedir que un mismo tipo combine permisos incompatibles, indicando cuáles chocan y sin guardar. El catálogo inicial MUST incluir: evaluar postulaciones con emitir ranking, registrar desembolsos con confirmar desembolsos, y editar rúbricas con registrar desembolsos. (RD-24, RN-25, HU-76 paso 3, FA-1, CA-76.2)

#### Scenario: CA-76.2 Evaluar y emitir ranking
- **GIVEN** un tipo con el permiso evaluar postulaciones
- **WHEN** la Dirección le agrega emitir ranking
- **THEN** el sistema lo rechaza indicando el choque y no guarda

#### Scenario: Rúbricas y desembolsos
- **GIVEN** un tipo con el permiso editar rúbricas
- **WHEN** la Dirección le agrega registrar desembolsos
- **THEN** el sistema lo rechaza indicando el choque

### Requirement: Cambio de permisos con confirmación
Antes de guardar un cambio de permisos, el sistema MUST mostrar cuántos usuarios se verán afectados y pedir confirmación; al confirmar, MUST registrar PermisosDeTipoCambiados con quién lo hizo, cuándo, y la lista anterior y la nueva. (HU-76 pasos 4 y 5, CA-76.5)

#### Scenario: CA-76.5 Confirmación y bitácora
- **GIVEN** el tipo Coordinador con 12 usuarios Activos
- **WHEN** la Dirección cambia sus permisos
- **THEN** el sistema indica que se verán afectados 12 usuarios y pide confirmar
- **AND** al confirmar se registra PermisosDeTipoCambiados con quién, cuándo, la lista anterior y la nueva

### Requirement: Aplicación inmediata a los usuarios del tipo
Un cambio de permisos MUST aplicarse a todos los usuarios de ese tipo desde su siguiente operación, sin esperar a que cierren sesión. (CA-76.1)

#### Scenario: CA-76.1 Permiso agregado
- **GIVEN** el tipo Coordinador sin el permiso exportar reportes y un Coordinador con sesión abierta
- **WHEN** la Dirección agrega ese permiso al tipo
- **THEN** el Coordinador puede exportar desde su siguiente operación

### Requirement: Tipo en uso
El sistema MUST NOT permitir eliminar un tipo que tiene usuarios Activos y MUST pedir reasignarlos primero. (HU-76 FA-3, CA-76.3)

#### Scenario: CA-76.3 Eliminar tipo en uso
- **GIVEN** un tipo con usuarios Activos
- **WHEN** la Dirección intenta eliminarlo
- **THEN** el sistema lo impide y pide reasignar a esos usuarios

### Requirement: Permisos protegidos de la Dirección
El sistema MUST NOT permitir quitar al tipo Dirección los permisos gestionar usuarios y gestionar tipos de usuario. (HU-76 FA-4, CA-76.4)

#### Scenario: CA-76.4 Quitar gestionar usuarios
- **GIVEN** el tipo Dirección
- **WHEN** se intenta quitarle el permiso gestionar usuarios
- **THEN** el sistema lo impide

### Requirement: Segundo factor en todo tipo interno
Todo tipo de usuario interno, incluidos los que cree la Dirección, MUST exigir verificación en dos pasos, y esa exigencia MUST NOT poder desactivarse. (RN-12)

#### Scenario: Tipo nuevo
- **GIVEN** un tipo nuevo creado por la Dirección
- **WHEN** un usuario de ese tipo inicia sesión
- **THEN** el sistema le exige el segundo factor

### Requirement: Roles externos fijos
Los roles Postulante y Becario/a MUST NOT ser editables; sus permisos son siempre solo sobre sus propios datos. (HU-76 FA-5)

#### Scenario: FA-5 Editar el rol Becario
- **GIVEN** la Dirección en Tipos de usuario
- **WHEN** intenta agregar un permiso al rol Becario/a
- **THEN** el sistema no lo permite
