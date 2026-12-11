# usuarios-internos Specification

## Purpose

Administrar el personal interno y los evaluadores externos: alta, tipo, alcance, desactivación y reactivación (Área 7, HU-75).

## Requirements

### Requirement: Alta de usuario interno
El sistema MUST permitir solo a la Dirección crear un usuario interno con nombre, correo, tipo de usuario y alcance (todos los programas o una lista de programas). El usuario MUST quedar Activo, recibir una invitación para fijar su contraseña y MUST registrarse UsuarioInternoCreado. (RF-37, HU-75 pasos 1 a 4, CA-75.1)

#### Scenario: CA-75.1 Administrador financiero nuevo
- **GIVEN** un correo que no pertenece a ningún usuario
- **WHEN** la Dirección crea un Administrador financiero con alcance "todos los programas"
- **THEN** el usuario queda Activo y recibe la invitación
- **AND** se registra UsuarioInternoCreado

#### Scenario: Otro rol intenta crear usuarios
- **GIVEN** un Coordinador de programa
- **WHEN** intenta crear un usuario interno
- **THEN** el sistema le niega el acceso

### Requirement: Correo de postulante o becario
El sistema MUST rechazar la creación de un usuario interno con un correo que pertenece a otro usuario, en particular a un Postulante o Becario, porque la misma persona no puede ser postulante y personal de la Fundación a la vez. (HU-75 paso 3, FA-1, CA-75.2)

#### Scenario: CA-75.2 Correo de un becario
- **GIVEN** un correo que pertenece a un Becario
- **WHEN** la Dirección intenta crear con él un usuario interno
- **THEN** el sistema lo rechaza y no crea la cuenta interna

### Requirement: Sin permisos incompatibles al asignar tipo
El sistema MUST rechazar la asignación de un tipo de usuario que combine permisos incompatibles. (RD-24, HU-75 paso 3)

#### Scenario: Tipo con permisos incompatibles
- **GIVEN** un tipo de usuario que, por un error de configuración, combina evaluar postulaciones y emitir ranking
- **WHEN** la Dirección intenta asignarlo a un usuario
- **THEN** el sistema lo rechaza indicando el choque

### Requirement: Evaluador externo con alcance limitado
El sistema MUST permitir crear evaluadores externos indicando su institución, con alcance solo sobre el comité de uno o más programas, y MUST rechazar en el servidor su acceso a otros programas y a datos financieros. (HU-75 FA-2, CA-75.3)

#### Scenario: CA-75.3 Evaluador externo fuera de su alcance
- **GIVEN** un evaluador externo con alcance en el programa A
- **WHEN** intenta abrir una postulación del programa B o un reporte financiero
- **THEN** el servidor lo rechaza

#### Scenario: Alcance que no es de comité
- **GIVEN** la Dirección creando un evaluador externo
- **WHEN** intenta darle el tipo Administrador financiero
- **THEN** el sistema lo rechaza

### Requirement: Cambio de tipo o alcance inmediato
Un cambio de tipo o de alcance MUST aplicarse desde la siguiente operación del usuario, sin esperar a que cierre sesión, MUST registrarse como PermisosDeUsuarioCambiados con el valor anterior y el nuevo, y el usuario MUST recibir un aviso. (HU-75 FA-3, CA-75.4)

#### Scenario: CA-75.4 Programa retirado en la misma sesión
- **GIVEN** un Coordinador con sesión abierta al que la Dirección le quita el programa A
- **WHEN** en la misma sesión intenta verificar una postulación de A
- **THEN** el sistema lo rechaza
- **AND** se registra PermisosDeUsuarioCambiados con el alcance anterior y el nuevo

### Requirement: Desactivar sin borrar
El sistema MUST permitir a la Dirección desactivar un usuario con un motivo, cerrando sus sesiones abiertas y registrando UsuarioDesactivado; MUST NOT permitir borrar un usuario con historial, solo desactivarlo. (HU-75 FA-4, CA-75.6)

#### Scenario: CA-75.6 Intento de borrado
- **GIVEN** un usuario con decisiones registradas
- **WHEN** se intenta eliminarlo
- **THEN** el sistema solo ofrece desactivarlo

#### Scenario: Desactivación con sesión abierta
- **GIVEN** un Coordinador con una sesión abierta
- **WHEN** la Dirección lo desactiva con el motivo "fin de contrato"
- **THEN** su sesión se cierra y su siguiente operación es rechazada
- **AND** se registra UsuarioDesactivado con el motivo

### Requirement: Desactivar a un evaluador con pendientes
Al desactivar a un evaluador con evaluaciones Asignadas o En borrador, el sistema MUST anularlas y avisar al Coordinador para reasignarlas. (HU-75 FA-4, CA-75.5)

#### Scenario: CA-75.5 Evaluación en borrador
- **GIVEN** un evaluador con una evaluación En borrador
- **WHEN** la Dirección lo desactiva
- **THEN** sus sesiones se cierran, la evaluación queda Anulada y el Coordinador recibe el aviso

### Requirement: Siempre una Dirección activa
El sistema MUST NOT permitir desactivar ni cambiar de tipo al único usuario Activo de Dirección. (HU-75 FA-5, CA-75.7)

#### Scenario: CA-75.7 Último usuario de Dirección
- **GIVEN** un único usuario Activo de Dirección
- **WHEN** se intenta desactivarlo o cambiarle el tipo
- **THEN** el sistema lo impide

### Requirement: Restablecer el segundo factor
El sistema MUST permitir a la Dirección restablecer el segundo factor de un usuario que perdió su dispositivo y MUST registrar SegundoFactorRestablecido; en su siguiente ingreso el usuario MUST configurarlo de nuevo. (HU-75 FA-6, HU-74 FA-4)

#### Scenario: FA-6 Dispositivo perdido
- **GIVEN** un Administrador financiero que perdió su teléfono
- **WHEN** la Dirección restablece su segundo factor
- **THEN** se registra SegundoFactorRestablecido
- **AND** en su siguiente ingreso debe vincular de nuevo su aplicación autenticadora

### Requirement: Reactivar un usuario
El sistema MUST permitir a la Dirección reactivar un usuario Desactivado conservando todo su historial, y MUST registrar UsuarioReactivado. (HU-75 FA-7)

#### Scenario: FA-7 Reactivación
- **GIVEN** un evaluador Desactivado con evaluaciones enviadas en ciclos anteriores
- **WHEN** la Dirección lo reactiva
- **THEN** queda Activo y conserva sus evaluaciones e historial
- **AND** se registra UsuarioReactivado
