# Spec Delta: usuarios-internos

## Purpose

Permitir que la Dirección dé de alta, modifique, desactive y reactive al personal interno y a los evaluadores externos, indicando su tipo de usuario y su alcance por programa, conservando siempre su historial (RF-37; HU-75).

## ADDED Requirements

### Requirement: Alta de usuario interno
El sistema MUST permitir solo a la Dirección crear un usuario interno con nombre, correo, tipo de usuario y alcance (todos los programas o una lista de programas); el usuario MUST quedar Activo y recibir una invitación para fijar su contraseña. (HU-75, CA-75.1)

#### Scenario: Administrador financiero nuevo
- **GIVEN** un correo nuevo
- **WHEN** la Dirección crea un Administrador financiero con alcance "todos los programas"
- **THEN** el usuario queda Activo y recibe la invitación
- **AND** la bitácora registra UsuarioInternoCreado

#### Scenario: Otro rol intenta crear usuarios
- **GIVEN** un Coordinador de programa
- **WHEN** intenta crear un usuario interno
- **THEN** el sistema le niega el acceso

### Requirement: Correo de postulante o becario
El sistema MUST rechazar la creación de un usuario interno con un correo que pertenece a un Postulante o Becario, porque la misma persona no puede ser postulante y personal de la Fundación a la vez. (HU-75 FA-1, CA-75.2)

#### Scenario: Correo de un becario
- **GIVEN** un correo registrado por un Becario
- **WHEN** la Dirección intenta crear con él un usuario interno
- **THEN** el sistema lo rechaza

### Requirement: Evaluador externo con alcance limitado
El sistema MUST permitir crear evaluadores externos indicando su institución, con alcance solo sobre el comité de uno o más programas, y MUST rechazar en el servidor su acceso a otros programas o a datos financieros. (HU-75 FA-2, CA-75.3)

#### Scenario: Evaluador externo fuera de su alcance
- **GIVEN** un evaluador externo con alcance en el comité del programa A
- **WHEN** intenta abrir una postulación del programa B o un reporte financiero
- **THEN** el servidor rechaza la operación

### Requirement: Sin permisos incompatibles al asignar tipo
El sistema MUST rechazar la asignación de un tipo de usuario que combine permisos incompatibles. (RD-24, HU-75 paso 3)

#### Scenario: Tipo inválido
- **GIVEN** un tipo de usuario que por error de configuración tiene permisos incompatibles
- **WHEN** la Dirección intenta asignarlo a un usuario
- **THEN** el sistema lo rechaza e indica los permisos que chocan

### Requirement: Cambio de tipo o alcance inmediato
Un cambio de tipo o de alcance MUST aplicarse desde la siguiente operación del usuario, sin esperar a que cierre sesión, y MUST registrarse con el valor anterior y el nuevo; el usuario MUST recibir un aviso. (HU-75 FA-3, CA-75.4)

#### Scenario: Programa retirado en la misma sesión
- **GIVEN** un Coordinador con sesión abierta al que la Dirección le quita el programa A
- **WHEN** en la misma sesión intenta verificar una postulación del programa A
- **THEN** el sistema lo rechaza
- **AND** la bitácora registra PermisosDeUsuarioCambiados con el alcance anterior y el nuevo

### Requirement: Desactivar sin borrar
El sistema MUST permitir a la Dirección desactivar un usuario con un motivo, cerrando sus sesiones abiertas; MUST NOT permitir borrar un usuario con historial, solo desactivarlo. (HU-75 FA-4, CA-75.6)

#### Scenario: Intento de borrado
- **GIVEN** un usuario con decisiones registradas
- **WHEN** se intenta eliminarlo
- **THEN** el sistema solo ofrece desactivarlo

#### Scenario: Desactivación con sesión abierta
- **GIVEN** un usuario con una sesión abierta
- **WHEN** la Dirección lo desactiva con motivo
- **THEN** su sesión se cierra y no puede volver a iniciar sesión

### Requirement: Desactivar a un evaluador con pendientes
Al desactivar a un evaluador con evaluaciones Asignadas o En borrador, el sistema MUST anularlas y avisar al Coordinador para reasignarlas. (HU-75 FA-4, CA-75.5)

#### Scenario: Evaluación en borrador
- **GIVEN** un evaluador con una evaluación En borrador
- **WHEN** la Dirección lo desactiva
- **THEN** sus sesiones se cierran, la evaluación queda Anulada y el Coordinador recibe el aviso

### Requirement: Siempre una Dirección activa
El sistema MUST NOT permitir desactivar ni cambiar de tipo al único usuario Activo de Dirección. (HU-75 FA-5, CA-75.7)

#### Scenario: Último usuario de Dirección
- **GIVEN** un único usuario Activo de Dirección
- **WHEN** se intenta desactivarlo
- **THEN** el sistema lo impide

### Requirement: Restablecer el segundo factor
El sistema MUST permitir a la Dirección restablecer el segundo factor de un usuario que perdió su dispositivo; en su siguiente ingreso el usuario MUST configurarlo de nuevo. (HU-75 FA-6, HU-74 FA-4)

#### Scenario: Dispositivo perdido
- **GIVEN** un Coordinador que perdió su teléfono
- **WHEN** la Dirección restablece su segundo factor
- **THEN** en su siguiente ingreso se le pide vincular una nueva aplicación autenticadora
- **AND** la bitácora registra SegundoFactorRestablecido

### Requirement: Reactivar un usuario
El sistema MUST permitir a la Dirección reactivar un usuario Desactivado conservando todo su historial. (HU-75 FA-7)

#### Scenario: Reactivación
- **GIVEN** un evaluador Desactivado con evaluaciones de ciclos anteriores
- **WHEN** la Dirección lo reactiva
- **THEN** queda Activo y su historial de evaluaciones se conserva
