# Spec Delta: tipos-de-usuario

## Purpose

Permitir que la Dirección defina qué operaciones puede hacer cada tipo de usuario interno, tomadas de una lista fija, sin combinar permisos incompatibles y sin depender de un cambio en el sistema (RF-37; HU-76).

## ADDED Requirements

### Requirement: Catálogo de tipos de usuario
El sistema MUST mantener un catálogo de tipos de usuario con nombre único, cada uno con un conjunto de permisos tomado de una lista fija de operaciones definida por el sistema, e incluir los tipos base Coordinador de programa, Miembro del comité evaluador, Administrador financiero y Dirección. (HU-76)

#### Scenario: Tipos base
- **GIVEN** la plataforma recién instalada
- **WHEN** la Dirección abre Tipos de usuario
- **THEN** ve los cuatro tipos base con sus permisos

#### Scenario: Nuevo tipo
- **GIVEN** la Dirección en Tipos de usuario
- **WHEN** crea el tipo "Analista financiero" con el permiso de exportar reportes
- **THEN** el tipo queda disponible para asignar
- **AND** la bitácora registra TipoDeUsuarioCreado

#### Scenario: Nombre repetido
- **GIVEN** un tipo llamado "Analista financiero"
- **WHEN** la Dirección intenta crear otro con el mismo nombre
- **THEN** el sistema lo rechaza

### Requirement: Permisos incompatibles
El sistema MUST impedir que un mismo tipo combine permisos incompatibles del catálogo de incompatibilidades, indicando cuáles chocan. El catálogo inicial MUST incluir: configurar rúbricas con programar o confirmar desembolsos, y evaluar postulaciones con emitir ranking. (RD-24, RN-25, CA-76.2)

#### Scenario: Evaluar y emitir ranking
- **GIVEN** un tipo con el permiso de evaluar postulaciones
- **WHEN** la Dirección le agrega emitir ranking
- **THEN** el sistema lo rechaza indicando el choque

#### Scenario: Rúbricas y desembolsos
- **GIVEN** el tipo Administrador financiero
- **WHEN** la Dirección le agrega configurar rúbricas
- **THEN** el sistema lo rechaza indicando el choque con confirmar desembolsos

### Requirement: Cambio de permisos con confirmación
Antes de guardar un cambio de permisos, el sistema MUST mostrar cuántos usuarios se verán afectados y pedir confirmación; al confirmar, MUST registrar la lista anterior y la nueva. (HU-76 pasos 4 y 5, CA-76.5)

#### Scenario: Confirmación
- **GIVEN** el tipo Coordinador de programa con 6 usuarios activos
- **WHEN** la Dirección cambia sus permisos
- **THEN** el sistema indica que afectará a 6 usuarios y pide confirmar
- **AND** al confirmar, la bitácora guarda quién lo hizo, cuándo, la lista anterior y la nueva

### Requirement: Aplicación inmediata a los usuarios del tipo
Un cambio de permisos MUST aplicarse a todos los usuarios de ese tipo desde su siguiente operación. (CA-76.1)

#### Scenario: Permiso agregado
- **GIVEN** el tipo Coordinador sin el permiso de exportar reportes
- **WHEN** la Dirección se lo agrega
- **THEN** todos los Coordinadores pueden exportar desde su siguiente operación

### Requirement: Tipo en uso
El sistema MUST NOT permitir eliminar un tipo que tiene usuarios Activos; MUST pedir reasignarlos primero. (HU-76 FA-3, CA-76.3)

#### Scenario: Eliminar tipo en uso
- **GIVEN** un tipo con usuarios Activos
- **WHEN** la Dirección intenta eliminarlo
- **THEN** el sistema lo impide y pide reasignar a sus usuarios

### Requirement: Permisos protegidos de la Dirección
El sistema MUST NOT permitir quitar al tipo Dirección los permisos de gestionar usuarios y gestionar tipos de usuario. (HU-76 FA-4, CA-76.4)

#### Scenario: Quitar gestionar usuarios
- **GIVEN** el tipo Dirección
- **WHEN** se intenta quitarle el permiso de gestionar usuarios
- **THEN** el sistema lo impide

### Requirement: Segundo factor en todo tipo interno
Todo tipo de usuario interno, incluidos los que cree la Dirección, MUST exigir verificación en dos pasos, y esa exigencia MUST NOT poder desactivarse. (RN-12)

#### Scenario: Tipo nuevo
- **GIVEN** un tipo "Analista financiero" creado por la Dirección
- **WHEN** un usuario de ese tipo inicia sesión
- **THEN** el sistema le exige el segundo factor

### Requirement: Roles externos fijos
Los roles Postulante y Becario/a MUST NOT ser editables; sus permisos son siempre solo sobre sus propios datos. (HU-76 FA-5)

#### Scenario: Editar el rol Becario
- **GIVEN** la Dirección en Tipos de usuario
- **WHEN** busca editar los permisos del rol Becario/a
- **THEN** el sistema no ofrece esa opción
