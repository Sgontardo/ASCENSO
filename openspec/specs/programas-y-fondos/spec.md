# programas-y-fondos Specification

## Purpose
Programas, fondos y otorgamiento de becas del Área 3: programas de beca y su configuración, donantes y aportes, universidades aliadas y costos de matrícula, presupuesto y cupo, ofertas y carta de otorgamiento, compromiso del becario e historial de becas (RF-11 a RF-18; HU-26 a HU-39). Modelo de dominio en `docs/ddd/area-3/`.

## Requirements

### Requirement: Registro de un programa de becas
El sistema MUST permitir a la Dirección registrar un programa de becas con nombre, descripción, periodo académico de inicio, tipo de cobertura, cupo, duración en periodos, si permite acumulación (RF-01), si exige compromiso (RF-17), un Coordinador responsable y al menos un aporte de un donante. El programa MUST quedar en estado En configuración, MUST registrar `ProgramaDeBecaRegistrado` y MUST notificar al Coordinador responsable que debe completar la configuración (HU-27). (RF-11, HU-26)

#### Scenario: CA-26.1 Registro válido
- **GIVEN** que la Dirección inició sesión con verificación en dos pasos
- **AND** existen el periodo académico "2026-2", dos donantes activos y un usuario con tipo Coordinador de programa
- **WHEN** registra un programa de cobertura parcial al 50 %, cupo 10 y duración 4 periodos, con aportes de 30.000 y 20.000
- **THEN** el programa queda En configuración con presupuesto total 50.000
- **AND** se registra `ProgramaDeBecaRegistrado`
- **AND** el Coordinador responsable recibe la notificación de configuración pendiente

#### Scenario: CA-26.5 Responsable asignado
- **GIVEN** un programa recién registrado
- **WHEN** el Coordinador responsable consulta sus notificaciones
- **THEN** encuentra la notificación de configuración pendiente
- **AND** es el único Coordinador que puede configurar ese programa

### Requirement: Nombre único en el periodo
El nombre del programa MUST ser único dentro de su periodo académico de inicio, sin distinguir mayúsculas ni espacios sobrantes. El mismo nombre MAY repetirse en otro periodo. (HU-26 FA-1)

#### Scenario: CA-26.3 Nombre repetido en el periodo
- **GIVEN** un programa "Beca Excelencia" en el periodo "2026-1"
- **WHEN** la Dirección registra otro programa llamado "Beca Excelencia" en "2026-1"
- **THEN** el sistema rechaza el registro y pide otro nombre
- **AND** no se crea ningún programa ni evento

#### Scenario: FA-1b Mismo nombre en otro periodo
- **GIVEN** un programa "Beca Excelencia" en el periodo "2026-1"
- **WHEN** la Dirección registra "Beca Excelencia" en el periodo "2026-2"
- **THEN** el registro es válido

### Requirement: Aportes de donantes activos
El programa MUST registrarse con al menos un aporte mayor que cero de un donante registrado y activo. El sistema MUST NOT ofrecer donantes inactivos. Los aportes creados MUST ser inmutables (RD-10). (HU-26 FA-2, FA-3)

#### Scenario: CA-26.2 Sin aportes
- **GIVEN** un programa con datos completos y sin aportes
- **WHEN** la Dirección elige Guardar
- **THEN** el sistema rechaza el registro e indica que se requiere al menos un aporte mayor que cero

#### Scenario: FA-2 Aporte en cero
- **GIVEN** un programa cuyo único aporte es 0
- **WHEN** la Dirección elige Guardar
- **THEN** el sistema rechaza el registro

#### Scenario: FA-3 Donante inactivo
- **GIVEN** un donante en estado Inactivo
- **WHEN** la Dirección agrega los donantes del programa
- **THEN** el sistema no ofrece al donante inactivo y rechaza un aporte suyo

### Requirement: Cobertura, cupo y duración válidos
El sistema MUST validar la cobertura así: cobertura total sin parámetros; cobertura parcial con porcentaje entero entre 1 y 99; monto fijo por periodo mayor que cero. El cupo y la duración MUST ser mayores que cero. El sistema SHOULD devolver todos los errores del formulario en una sola respuesta, señalando cada campo. (HU-26 FA-4)

#### Scenario: FA-4 Porcentaje fuera de rango
- **GIVEN** un programa de cobertura parcial
- **WHEN** el porcentaje es 0, 100 o mayor
- **THEN** el sistema rechaza el registro y señala el campo "porcentaje"

#### Scenario: FA-4 Monto fijo inválido
- **GIVEN** un programa de monto fijo por periodo
- **WHEN** el monto está vacío o es menor o igual a cero
- **THEN** el sistema rechaza el registro y señala el campo "monto"

#### Scenario: Cupo o duración inválidos
- **WHEN** la Dirección registra un programa con cupo 0 o duración 0
- **THEN** el sistema rechaza el registro y señala cada campo inválido

### Requirement: Presupuesto total derivado de los aportes
El presupuesto total MUST calcularse como la suma de los aportes (RD-09) y MUST NOT poder fijarse manualmente. El DTO de entrada MUST NOT incluir `presupuestoTotal` ni `estado`. (CA-26.4)

#### Scenario: CA-26.4 Presupuesto derivado
- **GIVEN** un programa con aportes de 30.000 y 20.000
- **WHEN** se intenta fijar el presupuesto total a mano en 60.000
- **THEN** la operación no se permite
- **AND** el presupuesto total sigue siendo 50.000

### Requirement: Modificación del programa según su estado
En un programa En configuración, la Dirección MUST poder modificar sus datos repitiendo todas las validaciones y el sistema MUST registrar `ProgramaDeBecaModificado` con los valores anteriores y nuevos. En un programa Vigente solo MUST poder agregar aportes y aumentar el cupo. (HU-26 FA-5)

#### Scenario: FA-5 Modificar un programa En configuración
- **GIVEN** un programa En configuración
- **WHEN** la Dirección cambia sus datos y guarda
- **THEN** se repiten todas las validaciones
- **AND** se registra `ProgramaDeBecaModificado`

#### Scenario: FA-5b Programa Vigente con restricciones
- **GIVEN** un programa Vigente
- **WHEN** la Dirección intenta cambiar el nombre, la cobertura o la duración
- **THEN** el sistema rechaza el cambio

#### Scenario: FA-5b Aumentar cupo en un programa Vigente
- **GIVEN** un programa Vigente con cupo 10
- **WHEN** la Dirección aumenta el cupo a 12
- **THEN** el cambio se acepta

#### Scenario: FA-5b Reducir cupo en un programa Vigente
- **GIVEN** un programa Vigente con cupo 10
- **WHEN** la Dirección intenta reducir el cupo a 8
- **THEN** el sistema rechaza el cambio

### Requirement: Cambio del Coordinador responsable
La Dirección MUST poder asignar otro Coordinador responsable. El anterior MUST perder acceso a las acciones del programa, el sistema MUST registrar `CoordinadorDeProgramaAsignado` con el anterior y el nuevo, y MUST notificar al nuevo. Asignar al mismo Coordinador MUST NOT registrar evento. (HU-26 FA-6)

#### Scenario: FA-6 Cambiar el Coordinador responsable
- **GIVEN** un programa con Coordinador responsable "A"
- **WHEN** la Dirección asigna al Coordinador "B"
- **THEN** "B" queda como único responsable
- **AND** "A" pierde acceso a las acciones del programa
- **AND** se registra `CoordinadorDeProgramaAsignado`
- **AND** se notifica a "B"

### Requirement: Acceso solo para la Dirección con verificación en dos pasos
El registro, la modificación y el cambio de Coordinador MUST ejecutarse solo por usuarios con tipo Dirección que iniciaron sesión con verificación en dos pasos (RN-12). Cualquier otro usuario MUST recibir acceso denegado sin crear datos de negocio, y el intento SHOULD registrarse como evento de seguridad. (CA-26.6)

#### Scenario: CA-26.6 Usuario sin tipo Dirección
- **GIVEN** un usuario sin tipo Dirección
- **WHEN** intenta registrar un programa
- **THEN** se le niega el acceso
- **AND** no se crea ningún programa

#### Scenario: RN-12 Dirección sin verificación en dos pasos
- **GIVEN** un usuario con tipo Dirección que no completó la verificación en dos pasos
- **WHEN** intenta registrar un programa
- **THEN** se le niega el acceso

### Requirement: Precondiciones del registro
El sistema MUST rechazar el registro si el periodo académico no existe, si no existe ningún Coordinador de programa o si el usuario asignado como responsable no tiene tipo Coordinador de programa. (HU-26 precondiciones)

#### Scenario: Periodo inexistente
- **WHEN** la Dirección elige un periodo académico que no existe
- **THEN** el sistema rechaza el registro

#### Scenario: Sin Coordinador disponible
- **GIVEN** que no existe ningún usuario con tipo Coordinador de programa
- **WHEN** la Dirección intenta registrar un programa
- **THEN** el sistema rechaza el registro e indica que falta un Coordinador

#### Scenario: Responsable sin tipo Coordinador
- **WHEN** la Dirección asigna como responsable a un usuario sin tipo Coordinador de programa
- **THEN** el sistema rechaza el registro

### Requirement: Bitácora en la misma transacción
Por cada evento de la HU (`ProgramaDeBecaRegistrado`, `ProgramaDeBecaModificado`, `CoordinadorDeProgramaAsignado`) el sistema MUST registrar en la bitácora el evento, el actor, su tipo de usuario, la fecha y hora UTC, el programa, la justificación y un resumen de los datos (con valores anteriores y nuevos en modificaciones y cambio de Coordinador). La bitácora MUST escribirse en la misma transacción que el cambio del programa, MUST ser de solo inserción y MUST NOT contener datos sensibles innecesarios. (RN-03)

#### Scenario: RN-03 Todo o nada
- **GIVEN** un registro válido
- **WHEN** falla la escritura de la bitácora o de cualquiera de los aportes
- **THEN** no se persiste el programa ni sus aportes

#### Scenario: RN-03 Contenido de la bitácora
- **GIVEN** un registro válido exitoso
- **THEN** la bitácora contiene el evento con actor, fecha, hora y justificación

### Requirement: Notificación fuera de la transacción
La notificación al Coordinador MUST enviarse fuera de la transacción de negocio, MUST indicar el nombre del programa y la acción esperada, y si falla MUST reintentarse en segundo plano con límite de reintentos y espera creciente, sin deshacer el registro.

#### Scenario: Falla de notificación
- **GIVEN** un programa registrado correctamente
- **WHEN** falla el envío de la notificación al Coordinador
- **THEN** el programa permanece registrado
- **AND** el envío se reintenta en segundo plano
