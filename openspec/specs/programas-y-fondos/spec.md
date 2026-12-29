# programas-y-fondos Specification

## Purpose
Programas, fondos y otorgamiento de becas del Área 3: programas de beca y su configuración, donantes y aportes, universidades aliadas y costos de matrícula, presupuesto y cupo, ofertas y carta de otorgamiento, compromiso del becario e historial de becas (RF-11 a RF-18; HU-26 a HU-39). Modelo de dominio en `docs/ddd/area-3/`.

## Requirements

### Requirement: Verificación bancaria por Identidad (RF-14, HU-30)

Programas MUST solicitar y validar el código de un solo uso a través de Identidad cuando se configura Administración, utilizando el actor autenticado, la operación y la huella de los datos bancarios de la universidad.

#### Scenario: Confirmación de los mismos datos

- **WHEN** Dirección confirma con un código válido para el mismo actor, operación y huella
- **THEN** Programas utiliza la fecha de verificación de Identidad y permite aplicar el cambio

#### Scenario: Servicio no disponible o comprobante incompleto

- **WHEN** falla la autenticación de servicio o Identidad no confirma la verificación
- **THEN** Programas conserva los datos bancarios y no sustituye el código por uno simulado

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

### Requirement: Universidades y carreras elegibles del programa
El Coordinador responsable MUST poder asociar al programa solo universidades aliadas con convenio Vigente y, de cada una, solo carreras de su convenio. El sistema MUST ofrecer únicamente esas universidades y carreras y MUST volver a verificarlas en el servidor al guardar y al enviar, aunque la interfaz no las hubiera ofrecido. Una universidad MUST NOT asociarse dos veces al mismo programa. (RF-14, HU-27 pasos 2–3)

#### Scenario: CA-27.2 Solo convenios vigentes
- **GIVEN** una universidad con convenio Vencido
- **WHEN** el Coordinador busca universidades para asociar
- **THEN** la universidad no aparece en la lista

#### Scenario: CA-27.3 Carreras del convenio
- **GIVEN** una carrera que no pertenece al convenio de una universidad
- **WHEN** el Coordinador selecciona carreras para esa universidad
- **THEN** la carrera no se ofrece

#### Scenario: CA-27.3 Petición con una carrera ajena al convenio
- **WHEN** llega una petición de guardar con una carrera que no pertenece al convenio de su universidad
- **THEN** el sistema la rechaza y señala la carrera
- **AND** la configuración no cambia

#### Scenario: Convenio vencido antes del envío
- **GIVEN** una universidad asociada cuyo convenio pasa a Vencido después de guardar
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío y señala la universidad vencida

### Requirement: Condiciones de permanencia
El Coordinador MUST poder definir condiciones de permanencia con nombre (único en el programa), tipo de dato (número, sí o no, archivo o texto), valor mínimo o máximo si es numérica, si es obligatoria y la consecuencia por incumplimiento (llamado de atención, suspensión o revocación). El promedio mínimo MUST ser la condición base: exactamente una, numérica, con mínimo en la escala de 0 a 20. (RF-25, HU-27 paso 4)

#### Scenario: CA-27.4 Condición sin consecuencia
- **GIVEN** una condición de permanencia sin consecuencia por incumplimiento
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío y señala la condición

#### Scenario: FA-3 Condición numérica sin límite
- **GIVEN** una condición de tipo número sin valor mínimo ni máximo
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío y señala la condición

#### Scenario: Límites inconsistentes
- **GIVEN** una condición numérica con mínimo 18 y máximo 15
- **WHEN** el Coordinador guarda
- **THEN** el sistema rechaza el guardado y señala la condición

#### Scenario: Condición base obligatoria
- **GIVEN** una configuración sin la condición base de promedio mínimo
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío

#### Scenario: Sin condiciones de permanencia
- **GIVEN** una configuración sin ninguna condición de permanencia
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío

### Requirement: Reglas de renovación y plazos del programa
El Coordinador MUST poder definir las reglas de renovación (promedio mínimo para renovar, ventana de solicitud en días antes del cierre del periodo y si existe excepción a la conclusión automática) y los plazos (días para responder la oferta, duración máxima de una pausa, días para entregar el reporte académico después del fin del periodo y días de antelación de los recordatorios). Si el programa exige compromiso, MUST definir además los días para entregarlo y el texto de sus obligaciones; si no lo exige, el sistema MUST NOT pedirlos y MUST ignorarlos si llegan. (RF-26, RF-27, HU-27 pasos 5–6)

#### Scenario: FA-4 Plazo en cero o vacío
- **GIVEN** un plazo aplicable con valor 0 o vacío
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío y señala el plazo

#### Scenario: CA-27.5 Programa que no exige compromiso
- **GIVEN** un programa que no exige compromiso firmado
- **WHEN** el Coordinador define los plazos y envía a aprobación sin días ni texto del compromiso
- **THEN** el envío es válido
- **AND** el sistema no guarda días ni texto del compromiso

#### Scenario: Programa que exige compromiso
- **GIVEN** un programa que exige compromiso firmado
- **WHEN** el Coordinador elige Enviar a aprobación sin días de entrega o sin texto de obligaciones
- **THEN** el sistema rechaza el envío y señala los campos faltantes

### Requirement: Guardar la configuración sin enviarla
El Coordinador MUST poder guardar la configuración incompleta. El guardado MUST validar solo el formato de lo ingresado (y la elegibilidad de universidades y carreras), MUST NOT exigir completitud, MUST dejar el programa En configuración y MUST registrar `ConfiguracionDeProgramaGuardada`. (HU-27 FA-1)

#### Scenario: FA-1 Guardar sin enviar
- **GIVEN** un programa En configuración con la configuración incompleta
- **WHEN** el Coordinador elige Guardar
- **THEN** el sistema guarda lo ingresado
- **AND** el programa sigue En configuración
- **AND** se registra `ConfiguracionDeProgramaGuardada`

### Requirement: Envío a aprobación con la configuración completa
El sistema MUST cambiar el programa a Pendiente de aprobación solo si la configuración está completa: al menos una universidad con al menos una carrera, al menos una condición de permanencia y exactamente una condición base, todas las condiciones válidas, las reglas de renovación completas, todos los plazos aplicables mayores que cero y, si el programa exige compromiso, sus días y su texto. Al enviar MUST registrar `ConfiguracionDeProgramaEnviada` y MUST notificar a la Dirección que hay un programa pendiente de aprobación. Si la configuración está incompleta, el sistema MUST devolver todos los faltantes en una sola respuesta y el programa MUST NOT cambiar. (HU-27 pasos 7–9)

#### Scenario: CA-27.1 Configuración completa
- **GIVEN** un programa En configuración cuyo Coordinador responsable inició sesión con verificación en dos pasos
- **AND** una universidad con convenio Vigente y dos carreras en el convenio
- **WHEN** el Coordinador asocia la universidad con las dos carreras, define el promedio mínimo 15/20 con consecuencia suspensión, las reglas de renovación y todos los plazos, y elige Enviar a aprobación
- **THEN** el programa queda Pendiente de aprobación
- **AND** se registra `ConfiguracionDeProgramaEnviada`
- **AND** la Dirección recibe el aviso de programa pendiente de aprobación

#### Scenario: FA-2 Universidad sin carreras
- **GIVEN** una universidad asociada sin ninguna carrera
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío, señala la universidad y exige al menos una carrera

#### Scenario: Todos los faltantes juntos
- **GIVEN** una configuración con una universidad sin carreras, una condición sin consecuencia y un plazo en cero
- **WHEN** el Coordinador elige Enviar a aprobación
- **THEN** el sistema rechaza el envío y señala los tres elementos en una sola respuesta
- **AND** el programa sigue En configuración

### Requirement: Configuración solo con el programa En configuración
La configuración MUST guardarse o enviarse solo con el programa En configuración. Un programa Pendiente de aprobación MUST rechazar cambios hasta que la Dirección lo devuelva o lo apruebe. Un programa Vigente MUST rechazar cambios en su configuración e informar que un cambio requiere una nueva configuración aprobada que aplique desde el siguiente ciclo. (HU-27 FA-6)

#### Scenario: Programa Pendiente de aprobación
- **GIVEN** un programa Pendiente de aprobación
- **WHEN** el Coordinador intenta guardar o enviar la configuración
- **THEN** el sistema lo rechaza

#### Scenario: FA-6 Programa Vigente
- **GIVEN** un programa Vigente
- **WHEN** el Coordinador intenta cambiar la elegibilidad, la permanencia, la renovación o los plazos
- **THEN** el sistema no lo permite
- **AND** informa que el cambio requiere una nueva configuración aprobada desde el siguiente ciclo

### Requirement: Acceso solo para el Coordinador responsable con verificación en dos pasos
Guardar, enviar y consultar la configuración MUST estar permitido solo al Coordinador responsable del programa que inició sesión con verificación en dos pasos (RN-12). Cualquier otro usuario, incluido otro Coordinador, MUST recibir acceso denegado sin cambios en el programa. (CA-27.6)

#### Scenario: CA-27.6 Coordinador que no es responsable
- **GIVEN** un Coordinador que no es responsable del programa
- **WHEN** intenta configurarlo
- **THEN** se le niega el acceso
- **AND** la configuración no cambia

#### Scenario: RN-12 Sin verificación en dos pasos
- **GIVEN** el Coordinador responsable sin verificación en dos pasos
- **WHEN** intenta configurar el programa
- **THEN** se le niega el acceso

#### Scenario: Dirección no configura
- **GIVEN** un usuario con tipo Dirección
- **WHEN** intenta guardar la configuración de un programa
- **THEN** se le niega el acceso

### Requirement: Bitácora y notificación de la configuración
Cada guardado y cada envío MUST registrarse en la bitácora con el evento, el actor, su tipo de usuario, la fecha y hora UTC, el programa, la justificación y un resumen de los apartados modificados, en la misma transacción que el cambio (RN-03). El aviso a la Dirección MUST enviarse fuera de la transacción y, si falla, MUST reintentarse en segundo plano sin deshacer el envío.

#### Scenario: RN-03 Todo o nada
- **GIVEN** un envío válido
- **WHEN** falla la escritura de la bitácora
- **THEN** el programa no cambia de estado ni de configuración

#### Scenario: Falla del aviso a la Dirección
- **GIVEN** un envío a aprobación exitoso
- **WHEN** falla el aviso a la Dirección
- **THEN** el programa queda Pendiente de aprobación
- **AND** el aviso se reintenta en segundo plano

### Requirement: Bandeja y resumen de programas pendientes de aprobación
La Dirección MUST poder ver la bandeja "Programas pendientes de aprobación" con solo los programas en Pendiente de aprobación, ordenados por fecha de envío del más antiguo al más reciente. Al abrir uno, el sistema MUST mostrar su resumen completo: cobertura, cupo, duración, donantes y aportes, presupuesto total, universidades y carreras, condiciones de permanencia, reglas de renovación, plazos, observaciones de la devolución anterior si existe y la versión que se está revisando. El resumen MUST ser de solo lectura. (HU-28 pasos 1–2)

#### Scenario: Bandeja de pendientes
- **GIVEN** tres programas Pendientes de aprobación enviados en días distintos y uno En configuración
- **WHEN** la Dirección abre la bandeja "Programas pendientes de aprobación"
- **THEN** ve solo los tres pendientes, del más antiguo al más reciente

#### Scenario: Resumen completo
- **GIVEN** un programa Pendiente de aprobación
- **WHEN** la Dirección abre su resumen
- **THEN** ve cobertura, cupo, duración, donantes y aportes, presupuesto total, universidades y carreras, condiciones de permanencia, reglas de renovación, plazos y la versión revisada

### Requirement: Aprobación del programa
La Dirección MUST poder aprobar un programa Pendiente de aprobación, con un comentario opcional de hasta 2.000 caracteres. Al aprobar, el programa MUST pasar a Vigente, se MUST registrar `ProgramaDeBecaAprobado` y el Coordinador responsable MUST recibir el aviso de que ya puede publicar convocatorias. Un programa MUST llegar a Vigente solo por esta vía. (CA-28.1)

#### Scenario: CA-28.1 Aprobación
- **GIVEN** un programa Pendiente de aprobación
- **AND** la Dirección inició sesión con verificación en dos pasos
- **WHEN** la Dirección abre el resumen y elige Aprobar
- **THEN** el programa queda Vigente
- **AND** se registra `ProgramaDeBecaAprobado`
- **AND** el Coordinador responsable recibe el aviso de que ya puede publicar convocatorias

### Requirement: Devolución con observaciones
La Dirección MUST poder devolver un programa Pendiente de aprobación con observaciones obligatorias (texto no vacío tras recortar espacios, de 1 a 2.000 caracteres). Al devolver, el programa MUST pasar a En configuración, se MUST registrar `ProgramaDeBecaDevuelto` con las observaciones y el Coordinador responsable MUST recibirlas. Una devolución sin observaciones MUST NOT registrarse. El Coordinador MUST poder corregir y reenviar el programa (HU-27). (CA-28.2, CA-28.3)

#### Scenario: CA-28.2 Devolución con observaciones
- **GIVEN** un programa Pendiente de aprobación
- **WHEN** la Dirección elige Devolver con la observación "Falta la carrera de Derecho"
- **THEN** el programa queda En configuración
- **AND** se registra `ProgramaDeBecaDevuelto` con la observación
- **AND** el Coordinador responsable recibe la observación

#### Scenario: CA-28.3 Observación obligatoria
- **GIVEN** un programa Pendiente de aprobación
- **WHEN** la Dirección confirma la devolución sin observaciones o con solo espacios
- **THEN** la devolución no se registra
- **AND** el programa sigue Pendiente de aprobación

#### Scenario: Observaciones demasiado largas
- **WHEN** la Dirección devuelve con observaciones de más de 2.000 caracteres
- **THEN** la devolución no se registra

#### Scenario: Corregir y reenviar tras una devolución
- **GIVEN** un programa devuelto con observaciones
- **WHEN** el Coordinador corrige la configuración y la vuelve a enviar
- **THEN** el programa vuelve a Pendiente de aprobación
- **AND** la Dirección puede aprobarlo o devolverlo de nuevo

### Requirement: Máquina de estados del programa
Aprobar y devolver MUST aplicarse solo a un programa Pendiente de aprobación. Sobre cualquier otro estado (incluida una decisión repetida) el sistema MUST rechazar la decisión e informar el estado actual, sin cambios. Un programa Vigente MUST NOT volver a Pendiente de aprobación por esta HU. (RN-26)

#### Scenario: Aprobar un programa En configuración
- **GIVEN** un programa En configuración
- **WHEN** la Dirección intenta aprobarlo
- **THEN** el sistema rechaza la decisión e informa que está En configuración

#### Scenario: Decisión sobre un programa ya aprobado
- **GIVEN** un programa que ya fue aprobado
- **WHEN** otro usuario de Dirección intenta devolverlo
- **THEN** el sistema rechaza la decisión e informa que está Vigente

### Requirement: Decisión sobre la versión revisada
Toda decisión MUST indicar la versión del programa que la Dirección revisó. Si el programa cambió después de abrir el resumen (otra configuración, otros datos u otra decisión), la decisión MUST rechazarse con un conflicto y pedir recargar. Si dos decisiones compiten al mismo tiempo, solo una MUST aplicarse y la otra MUST recibir un conflicto.

#### Scenario: Programa cambiado mientras se revisaba
- **GIVEN** un programa que la Dirección abrió para revisar en la versión 3
- **AND** el programa pasó a la versión 4 después de abrirlo
- **WHEN** la Dirección elige Aprobar indicando la versión 3
- **THEN** el sistema rechaza la decisión y pide recargar el resumen

#### Scenario: Decisiones simultáneas
- **GIVEN** un programa Pendiente de aprobación abierto por dos usuarios de Dirección
- **WHEN** uno aprueba y el otro devuelve al mismo tiempo sobre la misma versión
- **THEN** solo una decisión se aplica
- **AND** la otra recibe un conflicto

### Requirement: Sin ciclos de postulación antes de aprobar
El programa MUST exponer la regla `PuedePublicarCiclos`, verdadera solo cuando está Vigente, y el sistema MUST ofrecer su consulta para que el contexto de Postulación (HU-03) la verifique antes de publicar un ciclo. (CA-28.4)

#### Scenario: CA-28.4 Programa En configuración o Pendiente de aprobación
- **GIVEN** un programa En configuración o Pendiente de aprobación
- **WHEN** se consulta si puede publicar ciclos
- **THEN** la respuesta es que no

#### Scenario: Programa Vigente
- **GIVEN** un programa Vigente
- **WHEN** se consulta si puede publicar ciclos
- **THEN** la respuesta es que sí

### Requirement: Solo la Dirección con verificación en dos pasos decide
Aprobar, devolver y consultar la bandeja y el resumen MUST estar permitido solo a usuarios con tipo Dirección que iniciaron sesión con verificación en dos pasos (RN-12). Un Coordinador, incluido el responsable del programa, MUST recibir acceso denegado sin cambios. (CA-28.5)

#### Scenario: CA-28.5 El Coordinador no aprueba su propio programa
- **GIVEN** el Coordinador responsable de un programa Pendiente de aprobación
- **WHEN** intenta aprobarlo
- **THEN** se le niega el acceso
- **AND** el programa sigue Pendiente de aprobación

#### Scenario: RN-12 Dirección sin verificación en dos pasos
- **GIVEN** un usuario con tipo Dirección sin verificación en dos pasos
- **WHEN** intenta aprobar o devolver
- **THEN** se le niega el acceso

#### Scenario: Programa inexistente
- **WHEN** la Dirección intenta decidir sobre un programa que no existe
- **THEN** el sistema responde que no se encontró

### Requirement: Historial, bitácora y notificación de la decisión
Cada decisión MUST quedar en el historial de revisiones del programa (tipo, actor, fecha, versión revisada y observaciones o comentario) y en la bitácora con evento, actor, tipo de usuario, fecha y hora UTC, programa, versión revisada, estado anterior y nuevo y justificación (las observaciones al devolver; el comentario o un texto estándar al aprobar), en la misma transacción que el cambio de estado (RN-03). El aviso al Coordinador MUST enviarse fuera de la transacción y, si falla, MUST reintentarse en segundo plano sin deshacer la decisión.

#### Scenario: RN-03 Todo o nada
- **GIVEN** una decisión válida
- **WHEN** falla la escritura de la bitácora
- **THEN** el programa no cambia de estado

#### Scenario: Historial de devoluciones
- **GIVEN** un programa devuelto dos veces y aprobado después
- **WHEN** se consulta su resumen
- **THEN** el historial muestra las tres decisiones en orden, con las observaciones de cada devolución

#### Scenario: Falla del aviso al Coordinador
- **GIVEN** una decisión registrada correctamente
- **WHEN** falla el aviso al Coordinador
- **THEN** la decisión permanece

### Requirement: Registro de donantes con identificación fiscal única
El Administrador financiero o la Dirección MUST poder registrar un donante con nombre o razón social (2 a 150 caracteres), tipo (empresa, egresado o persona), identificación fiscal y contacto (persona, correo y teléfono). La identificación MUST tener el formato de su tipo (RIF para empresa; cédula o RIF personal para persona y egresado) y MUST ser única entre donantes, comparada sin guiones, sin espacios y sin distinguir mayúsculas. El donante MUST nacer Activo y se MUST registrar `DonanteRegistrado`. Ante una identificación duplicada, el sistema MUST rechazar el registro y SHOULD indicar el donante existente para abrirlo. (RF-13, CA-29.1, FA-1)

#### Scenario: Registrar un donante válido
- **GIVEN** el Administrador financiero con verificación en dos pasos
- **WHEN** registra un donante empresa con nombre, RIF J-12345678-9 y contacto válido
- **THEN** el donante queda Activo
- **AND** se registra `DonanteRegistrado`

#### Scenario: CA-29.1 Identificación duplicada
- **GIVEN** un donante con RIF J-12345678-9
- **WHEN** se registra otro donante con el mismo RIF
- **THEN** el sistema lo rechaza e indica el donante existente

#### Scenario: Duplicado escrito de otra forma
- **GIVEN** un donante con RIF J-12345678-9
- **WHEN** se registra otro con "j123456789"
- **THEN** el sistema lo rechaza como duplicado

#### Scenario: Formato de identificación inválido
- **WHEN** se registra un donante empresa con la identificación "ABC-123"
- **THEN** el sistema lo rechaza y señala el campo

#### Scenario: Campos obligatorios del donante
- **WHEN** se registra un donante sin nombre, sin identificación o sin correo de contacto
- **THEN** el sistema lo rechaza y señala cada campo faltante

#### Scenario: Altas simultáneas con la misma identificación
- **GIVEN** dos solicitudes simultáneas que registran un donante con el mismo RIF
- **WHEN** ambas llegan al mismo tiempo
- **THEN** solo una prospera y la otra recibe el rechazo por identificación duplicada

### Requirement: Contacto y desactivación del donante
El sistema MUST permitir actualizar la persona, el correo y el teléfono de contacto de un donante, registrando `DonanteActualizado` con el contacto anterior y el nuevo, y MUST NOT permitir cambiar su identificación fiscal. El sistema MUST permitir desactivar un donante Activo: pasa a Inactivo, se registra `DonanteDesactivado`, conserva todos sus aportes y MUST NOT recibir aportes nuevos ni ofrecerse al registrar un programa. (FA-5, FA-6)

#### Scenario: FA-6 Actualizar el contacto
- **GIVEN** un donante registrado
- **WHEN** el Administrador cambia la persona, el correo y el teléfono de contacto
- **THEN** los datos se actualizan
- **AND** se registra `DonanteActualizado`

#### Scenario: FA-6 La identificación no cambia
- **WHEN** se intenta cambiar la identificación fiscal de un donante
- **THEN** el sistema no lo permite

#### Scenario: FA-5 Desactivar un donante
- **GIVEN** un donante Activo con aportes registrados
- **WHEN** el Administrador lo desactiva
- **THEN** el donante pasa a Inactivo
- **AND** sus aportes anteriores se conservan

#### Scenario: FA-5 Donante Inactivo no recibe aportes
- **GIVEN** un donante Inactivo
- **WHEN** se le intenta registrar un aporte o se lo agrega al registrar un programa (HU-26)
- **THEN** el sistema lo rechaza

### Requirement: Registro de aportes por programa y periodo
El sistema MUST registrar cada aporte como un movimiento asociado a un donante Activo y registrado, a un programa existente y a un periodo académico existente, con monto mayor que cero (dos decimales), fecha del aporte (no futura) y referencia del acuerdo (1 a 200 caracteres). Al registrarlo MUST recalcular el presupuesto total y el disponible del programa y registrar `AporteRegistrado`. El alta del donante y el alta del aporte MUST ser operaciones independientes. (RF-13, CA-29.2, FA-2, FA-3)

#### Scenario: CA-29.2 El aporte suma al presupuesto
- **GIVEN** un programa con presupuesto total 50.000 y un donante Activo
- **WHEN** el Administrador registra un aporte de 10.000 con periodo, fecha y referencia del acuerdo
- **THEN** el presupuesto total pasa a 60.000
- **AND** se registra `AporteRegistrado`

#### Scenario: FA-2 Aporte a un donante existente
- **GIVEN** un donante Activo ya registrado
- **WHEN** el Administrador registra un aporte para él
- **THEN** el aporte se registra sin volver a registrar al donante

#### Scenario: FA-3 Monto cero o negativo
- **WHEN** se registra un aporte con monto 0 o negativo
- **THEN** el sistema no lo registra

#### Scenario: Programa o periodo inexistente
- **WHEN** se registra un aporte a un programa o a un periodo académico que no existe
- **THEN** el sistema no lo registra e indica cuál no existe

#### Scenario: Fecha futura o datos faltantes
- **WHEN** se registra un aporte con fecha futura, sin fecha o sin referencia del acuerdo
- **THEN** el sistema no lo registra y señala cada campo

#### Scenario: El donante permanece aunque su primer aporte falle
- **GIVEN** un donante recién registrado
- **WHEN** el registro de su primer aporte falla por un dato inválido
- **THEN** el donante sigue registrado y Activo

### Requirement: Aportes inmutables y corrección con ajustes
Un aporte registrado MUST NOT poder editarse ni borrarse por ninguna vía (dominio, API ni persistencia) (RD-10). Un aporte MUST corregirse solo con un ajuste: un registro nuevo, de monto positivo o negativo distinto de cero, con justificación obligatoria (5 a 1.000 caracteres) y referencia a un aporte existente del mismo programa. El ajuste MUST recalcular el presupuesto total y registrar `AporteAjustado` con la justificación. El sistema MUST rechazar un ajuste que deje el disponible del programa por debajo de cero o que deje negativo el neto del aporte corregido. (FA-4, CA-29.4, CA-29.5)

#### Scenario: CA-29.4 Aporte inmutable
- **GIVEN** un aporte registrado
- **WHEN** alguien intenta editar su monto o borrarlo
- **THEN** se rechaza y el aporte conserva su valor original

#### Scenario: FA-4 Ajuste negativo
- **GIVEN** un aporte de 10.000 en un programa con disponible suficiente
- **WHEN** el Administrador registra un ajuste de -2.000 con justificación que referencia ese aporte
- **THEN** se crea un ajuste nuevo y el aporte original no cambia
- **AND** el presupuesto total baja 2.000
- **AND** se registra `AporteAjustado` con la justificación

#### Scenario: Ajuste positivo
- **GIVEN** un aporte de 10.000 registrado por un monto menor al acordado
- **WHEN** el Administrador registra un ajuste de +500 con justificación
- **THEN** el presupuesto total sube 500

#### Scenario: Ajuste sin justificación, de monto cero o sin aporte original
- **WHEN** se registra un ajuste sin justificación, de monto 0 o que no referencia un aporte del programa
- **THEN** el sistema lo rechaza

#### Scenario: CA-29.5 Ajuste que dejaría el disponible negativo
- **GIVEN** un programa con disponible 5.000
- **WHEN** se registra un ajuste de -8.000
- **THEN** el sistema lo rechaza y el presupuesto total no cambia

#### Scenario: Ajuste que deja el disponible exactamente en cero
- **GIVEN** un programa con disponible 5.000 cuyo único aporte es de 5.000
- **WHEN** se registra un ajuste de -5.000
- **THEN** el sistema lo acepta y el disponible queda en 0

#### Scenario: Ajuste que dejaría negativo el neto del aporte
- **GIVEN** un programa con aportes de 10.000 y de 2.000
- **WHEN** se registra un ajuste de -3.000 sobre el aporte de 2.000
- **THEN** el sistema lo rechaza

#### Scenario: Operaciones simultáneas sobre el mismo programa
- **GIVEN** un programa con disponible 1.500
- **WHEN** se registran al mismo tiempo dos ajustes de -1.000
- **THEN** solo uno prospera y el disponible nunca queda por debajo de cero

### Requirement: Consultas de aportes
El sistema MUST permitir consultar los aportes por donante, por programa y por periodo académico, cada uno con su donante, programa, periodo, monto, fecha, referencia, sus ajustes y su monto neto. El sistema MUST permitir buscar donantes por nombre o identificación y ver su detalle. (CA-29.3)

#### Scenario: CA-29.3 Varios programas y varios donantes
- **GIVEN** un donante con aportes a dos programas y un programa con aportes de tres donantes
- **WHEN** se consultan los aportes por donante, por programa y por periodo
- **THEN** cada consulta devuelve los aportes de ese criterio
- **AND** los ajustes aparecen junto al aporte que corrigen

### Requirement: Acceso solo para Finanzas o Dirección con verificación en dos pasos
Registrar, actualizar, desactivar y consultar donantes, aportes y ajustes MUST estar permitido solo al Administrador financiero o a la Dirección con verificación en dos pasos (RN-12). Un Coordinador de programa MUST recibir acceso denegado. (CA-29.6)

#### Scenario: CA-29.6 El Coordinador no registra
- **GIVEN** un Coordinador de programa
- **WHEN** intenta registrar un donante o un aporte
- **THEN** se le niega el acceso

#### Scenario: La Dirección también registra
- **GIVEN** un usuario de Dirección con verificación en dos pasos
- **WHEN** registra un donante y un aporte
- **THEN** ambas operaciones se aceptan

#### Scenario: RN-12 Sin verificación en dos pasos
- **GIVEN** un Administrador financiero sin verificación en dos pasos
- **WHEN** intenta registrar un donante o un aporte
- **THEN** se le niega el acceso

### Requirement: Bitácora sin notificaciones
Cada alta de donante, actualización de contacto, desactivación, aporte y ajuste MUST registrarse en la bitácora con evento, actor, tipo de usuario, fecha y hora UTC, agregado, justificación y datos, en la misma transacción que el cambio (RN-03). La bitácora MUST identificar al donante por su id y MUST NOT guardar su identificación fiscal, correo ni teléfono completos. Estas operaciones MUST NOT enviar notificaciones.

#### Scenario: RN-03 Todo o nada
- **GIVEN** un aporte o un ajuste válido
- **WHEN** falla la escritura de la bitácora
- **THEN** no se registra el aporte ni el ajuste

#### Scenario: Datos personales fuera de la bitácora
- **GIVEN** un donante registrado
- **WHEN** se consulta su entrada de bitácora
- **THEN** su entrada de bitácora tiene su id y su tipo, pero no su identificación, correo ni teléfono completos

#### Scenario: Sin notificaciones
- **GIVEN** un donante Activo y un programa
- **WHEN** se registra un aporte o un ajuste
- **THEN** el sistema no envía ninguna notificación

### Requirement: Acceso solo con un JWT válido de Keycloak
Cada endpoint del servicio de Programas, salvo `GET /salud`, MUST exigir un JWT emitido por el realm de Keycloak configurado, con la audiencia del servicio. El tipo de usuario MUST leerse de los roles del realm y la verificación en dos pasos del claim `amr`. El servicio MUST NOT aceptar identidades enviadas por encabezados propios. (CLAUDE.md, RN-12, plan de microservicios criterio 4)

#### Scenario: Solicitud sin token
- **GIVEN** el servicio de Programas en marcha
- **WHEN** alguien llama a `GET /api/programas/pendientes-de-aprobacion` sin token
- **THEN** el servicio responde 401

#### Scenario: Token de otro emisor o vencido
- **GIVEN** un token firmado por otro emisor, o uno vencido
- **WHEN** se usa para registrar un programa
- **THEN** el servicio responde 401 y no registra nada

#### Scenario: Encabezado de identidad falso
- **GIVEN** una solicitud sin token con el encabezado `X-Test-Role: Direccion`
- **WHEN** intenta registrar un programa
- **THEN** el servicio responde 401

#### Scenario: Rol correcto sin verificación en dos pasos
- **GIVEN** un token válido con el rol `Direccion` y sin `otp` en `amr`
- **WHEN** intenta registrar un programa
- **THEN** el servicio responde 403

#### Scenario: Dirección con verificación en dos pasos
- **GIVEN** un token válido con el rol `Direccion` y `otp` en `amr`
- **WHEN** registra un programa válido
- **THEN** el servicio responde 201

### Requirement: Rutas bajo el prefijo del servicio
Todas las rutas de negocio del servicio de Programas MUST estar bajo `/api/programas`. Los donantes MUST estar en `/api/programas/donantes` y la consulta de aportes en `/api/programas/aportes`. (Plan de microservicios criterio 3)

#### Scenario: Donantes bajo el prefijo
- **GIVEN** un Administrador financiero con verificación en dos pasos
- **WHEN** registra un donante con `POST /api/programas/donantes`
- **THEN** el servicio responde 201

#### Scenario: Ruta anterior retirada
- **GIVEN** el mismo usuario
- **WHEN** llama a `POST /api/donantes`
- **THEN** el servicio responde 404

### Requirement: Eventos de integración en la misma transacción
Cada evento de dominio con traducción de integración MUST guardarse en el outbox en la misma transacción que el cambio que lo origina. Si la operación falla, MUST NOT quedar mensaje. Un proceso programado MUST entregar los mensajes pendientes por HTTP a cada destino configurado, con el sobre acordado (`eventoId`, `tipo`, `origen` = `Ascenso.Programas`, `ocurridoEn`, `correlacion`, `contenido`), y MUST reintentar los que fallen. El contenido MUST NOT llevar la identificación fiscal, el correo ni el teléfono del donante. (D-A3-01, D-A3-06, plan de microservicios criterio 5)

#### Scenario: Programa aprobado
- **GIVEN** un programa Pendiente de aprobación
- **WHEN** la Dirección lo aprueba
- **THEN** el outbox tiene un mensaje `ProgramaDeBecaAprobado` guardado en la misma transacción que el cambio de estado

#### Scenario: Operación rechazada
- **GIVEN** un ajuste que dejaría el disponible negativo
- **WHEN** se intenta registrar
- **THEN** no queda ningún mensaje en el outbox

#### Scenario: Entrega con el sobre acordado
- **GIVEN** un mensaje pendiente y un destino configurado
- **WHEN** corre el despachador
- **THEN** el destino recibe un `POST` con el sobre acordado y el mensaje queda marcado como enviado

#### Scenario: Destino caído
- **GIVEN** un mensaje pendiente y un destino que responde 500
- **WHEN** corre el despachador
- **THEN** el mensaje sigue pendiente, con un intento más y el error guardado, y se reintenta en la siguiente corrida

#### Scenario: Sin datos personales del donante
- **GIVEN** un donante cuyo correo cambia
- **WHEN** se publica `DonanteActualizado`
- **THEN** el contenido indica que cambió el campo `Correo` y no incluye el correo anterior ni el nuevo

### Requirement: Receptor de eventos idempotente
El servicio MUST exponer `POST /internos/eventos`, accesible solo con el rol `Integracion` (o Dirección con verificación en dos pasos). Un `eventoId` ya procesado MUST responder 200 sin volver a procesarse. Un `tipo` sin manejador MUST responder 200. (Plan de microservicios criterio 6)

#### Scenario: Evento duplicado
- **GIVEN** un evento ya recibido con un `eventoId`
- **WHEN** llega otra vez el mismo `eventoId`
- **THEN** el servicio responde 200 y no lo procesa de nuevo

#### Scenario: Tipo desconocido
- **GIVEN** un evento con un `tipo` que el servicio no maneja
- **WHEN** llega al receptor
- **THEN** el servicio responde 200 y lo registra como procesado

#### Scenario: Llamada sin el rol de integración
- **GIVEN** un token válido de Coordinador
- **WHEN** envía un evento al receptor
- **THEN** el servicio responde 403

### Requirement: Salud del servicio
El servicio MUST responder `GET /salud` con 200 sin exigir autenticación, para que el compose y el gateway sepan que está en marcha. (Plan de microservicios criterio 9)

#### Scenario: Servicio en marcha
- **GIVEN** el servicio de Programas arrancado
- **WHEN** alguien llama a `GET /salud` sin token
- **THEN** el servicio responde 200

### Requirement: Registro de una universidad aliada con su convenio
La Dirección MUST poder registrar una universidad aliada con nombre, identificación legal (RIF) única, un convenio con resumen, documento PDF y fechas de inicio y de fin, al menos una carrera con costo de matrícula de referencia mayor que cero para un periodo académico existente, un contacto designado y los datos bancarios para el pago directo. El convenio MUST nacer Vigente. El sistema MUST NOT registrar la universidad si alguno de esos datos falta o es inválido. (HU-30 pasos 1–7, CA-30.1)

#### Scenario: CA-30.1 Registro válido
- **GIVEN** un convenio del 2026-01-01 al 2028-12-31 con dos carreras de costo 1.200 en el periodo 2026-2
- **WHEN** la Dirección guarda la universidad
- **THEN** la universidad queda registrada con su convenio Vigente, sus dos carreras y sus dos costos

#### Scenario: CA-30.3 Sin carreras
- **GIVEN** un convenio sin carreras
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro e indica que se requiere al menos una carrera

#### Scenario: FA-2 Fechas inválidas
- **GIVEN** un convenio cuya fecha de fin es anterior o igual a la de inicio
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y señala las fechas

#### Scenario: FA-2 Costo inválido
- **GIVEN** una carrera con costo de matrícula 0 o negativo
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y señala el costo

#### Scenario: Convenio ya vencido
- **GIVEN** un convenio cuya fecha de fin ya pasó
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro

#### Scenario: Periodo académico inexistente
- **GIVEN** un costo asociado a un periodo académico que no existe
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro

#### Scenario: Integración académica con credenciales
- **GIVEN** una URL de API académica que incluye usuario y contraseña
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y no guarda la URL

### Requirement: Identificación legal única
El sistema MUST NOT registrar dos universidades con la misma identificación legal, aunque se escriba de otra forma, y MUST ofrecer abrir la existente. (CA-30.2, FA-1)

#### Scenario: CA-30.2 RIF repetido
- **GIVEN** una universidad registrada con RIF J-00012345-0
- **WHEN** la Dirección registra otra con RIF j000123450
- **THEN** el sistema rechaza el registro e informa el identificador de la universidad existente

#### Scenario: Registros simultáneos con el mismo RIF
- **GIVEN** dos registros simultáneos con el mismo RIF
- **WHEN** ambos se guardan
- **THEN** solo uno queda registrado y el otro recibe el rechazo por identificación duplicada

### Requirement: Documento del convenio en el almacén de archivos
El documento del convenio MUST ser un PDF y MUST quedar guardado en el servicio de archivos de la Fundación, asociado a la universidad. Si el registro falla después de guardar el documento, el sistema MUST borrarlo. (CA-30.5, RN-13)

#### Scenario: CA-30.5 Documento guardado
- **GIVEN** el PDF del convenio
- **WHEN** la Dirección guarda la universidad
- **THEN** el documento queda almacenado y la universidad guarda su referencia, tipo y tamaño

#### Scenario: Archivo que no es PDF
- **GIVEN** un archivo que no empieza con la firma de un PDF
- **WHEN** la Dirección guarda
- **THEN** el sistema rechaza el registro y no guarda el archivo

#### Scenario: Registro fallido después de guardar el documento
- **GIVEN** un registro cuyo RIF resulta duplicado al guardar
- **WHEN** el registro se rechaza
- **THEN** el documento guardado se borra

### Requirement: Renovación del convenio y carreras
La Dirección MUST poder renovar el convenio con nuevas fechas y documento; el anterior MUST conservarse en el historial y MUST haber un solo convenio Vigente. Agregar una carrera MUST exigir su costo de referencia. Retirar una carrera MUST impedir que se ofrezca para nuevas postulaciones y programas, sin afectar becas vigentes. (FA-3, FA-4)

#### Scenario: FA-3 Renovar un convenio vencido
- **GIVEN** una universidad con su convenio Vencido
- **WHEN** la Dirección registra un convenio nuevo del 2027-01-01 al 2029-12-31
- **THEN** el convenio nuevo queda Vigente, el anterior queda en el historial y la universidad vuelve a estar disponible

#### Scenario: Renovar con un convenio todavía Vigente
- **GIVEN** una universidad con su convenio Vigente
- **WHEN** la Dirección registra un convenio nuevo
- **THEN** el convenio anterior pasa a Vencido y queda un solo convenio Vigente

#### Scenario: FA-4 Agregar una carrera con su costo
- **GIVEN** una universidad con convenio Vigente
- **WHEN** la Dirección agrega la carrera Ingeniería Civil con costo 1.500 en 2026-2
- **THEN** la carrera queda activa con su costo

#### Scenario: FA-4 Agregar una carrera sin costo
- **GIVEN** una universidad con convenio Vigente
- **WHEN** la Dirección agrega una carrera sin costo de referencia
- **THEN** el sistema la rechaza

#### Scenario: FA-4 Retirar una carrera
- **GIVEN** una universidad con dos carreras activas
- **WHEN** la Dirección retira una
- **THEN** esa carrera deja de ofrecerse a postulantes y programas, y las demás siguen disponibles

#### Scenario: Retirar la última carrera activa
- **GIVEN** una universidad con una sola carrera activa
- **WHEN** la Dirección intenta retirarla
- **THEN** el sistema lo rechaza porque el convenio quedaría sin carreras

### Requirement: Vencimiento del convenio
Al pasar la fecha de fin, el sistema MUST cambiar el convenio a Vencido, MUST dejar de ofrecer la universidad para nuevos perfiles, programas y postulaciones, y MUST publicar `ConvenioVencido` con los programas que usan la universidad para notificar a la Dirección y a sus Coordinadores. Las becas vigentes MUST NOT cambiar de estado. (HU-30 paso 8, CA-30.4, FA-5)

#### Scenario: CA-30.4 Vencimiento
- **GIVEN** un convenio con fin 2026-12-31
- **WHEN** llega el 2027-01-01 y corre el proceso de vencimiento
- **THEN** el convenio queda Vencido y la universidad no aparece al consultar las universidades con convenio vigente

#### Scenario: La universidad deja de ofrecerse aunque el proceso no haya corrido
- **GIVEN** un convenio con fin 2026-12-31 todavía en estado Vigente
- **WHEN** se consultan las universidades disponibles el 2027-01-01
- **THEN** la universidad no aparece

#### Scenario: Aviso a los programas que la usan
- **GIVEN** dos programas cuya configuración incluye la universidad
- **WHEN** su convenio vence
- **THEN** `ConvenioVencido` incluye los identificadores de esos dos programas

#### Scenario: Proceso idempotente
- **GIVEN** un convenio ya Vencido
- **WHEN** el proceso de vencimiento vuelve a correr
- **THEN** no se registra un nuevo `ConvenioVencido`

### Requirement: Datos bancarios con código de un solo uso
Cambiar los datos bancarios de la universidad MUST exigir un código de un solo uso emitido para esos datos exactos. Los datos bancarios MUST guardarse cifrados y MUST NOT mostrarse completos en respuestas, eventos ni bitácora: solo los últimos 4 dígitos de la cuenta. (Nota de la HU-30, RN-11)

#### Scenario: Cambio con código válido
- **GIVEN** la Dirección pidió el código para una cuenta nueva
- **WHEN** confirma el cambio con el código correcto dentro de su vigencia
- **THEN** los datos bancarios cambian y se registra `DatosBancariosDeLaUniversidadCambiados` con la cuenta enmascarada

#### Scenario: Código incorrecto, vencido o ya usado
- **GIVEN** un código incorrecto, vencido o ya usado
- **WHEN** la Dirección confirma el cambio
- **THEN** los datos bancarios no cambian

#### Scenario: Código emitido para otros datos
- **GIVEN** un código pedido para una cuenta
- **WHEN** la Dirección confirma el cambio con una cuenta distinta
- **THEN** los datos bancarios no cambian

#### Scenario: Cuenta enmascarada en el detalle
- **GIVEN** una universidad con cuenta 01020123450000001234
- **WHEN** se consulta su detalle
- **THEN** la cuenta se muestra como ****1234

### Requirement: Universidades disponibles para otras áreas y para la configuración de programas
El sistema MUST ofrecer a la configuración de programas (HU-27) y al Área 1 solo las universidades con convenio Vigente cuya vigencia incluye el día de la consulta, con sus carreras activas. (HU-30 paso 7, CA-27.2, CA-27.3)

#### Scenario: Universidades con convenio vigente para el Área 1
- **GIVEN** una universidad disponible y otra con su convenio vencido
- **WHEN** el servicio del Área 1 consulta las universidades con convenio vigente
- **THEN** solo recibe la universidad disponible, con su identificador, nombre y estado del convenio

#### Scenario: Carreras de una universidad
- **GIVEN** una universidad disponible con una carrera activa y una retirada
- **WHEN** el Área 1 consulta sus carreras
- **THEN** solo recibe la carrera activa

#### Scenario: Universidad inexistente o no disponible
- **GIVEN** una universidad que no existe o cuyo convenio venció
- **WHEN** el Área 1 consulta sus carreras
- **THEN** el servicio responde que no existe

#### Scenario: La configuración de programas usa universidades reales
- **GIVEN** una universidad registrada con convenio Vigente
- **WHEN** el Coordinador consulta las universidades elegibles de su programa
- **THEN** la universidad aparece con sus carreras activas

### Requirement: Universidades aliadas administradas solo por la Dirección con verificación en dos pasos
Solo la Dirección con verificación en dos pasos MUST poder registrar universidades, renovar convenios, agregar o retirar carreras y cambiar datos bancarios. Las consultas de convenios para otras áreas MUST exigir el rol de integración o personal interno con verificación en dos pasos. (RN-12)

#### Scenario: El Coordinador no registra universidades
- **GIVEN** un usuario Coordinador con verificación en dos pasos
- **WHEN** intenta registrar una universidad
- **THEN** el sistema le niega el acceso

#### Scenario: Dirección sin verificación en dos pasos
- **GIVEN** un usuario Dirección sin verificación en dos pasos
- **WHEN** intenta registrar una universidad
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora y eventos sin datos personales ni bancarios
Cada registro, renovación, vencimiento, cambio de carreras y cambio de datos bancarios MUST quedar en la bitácora y en el outbox en la misma transacción que el cambio, sin el correo ni el teléfono del contacto designado ni el número de cuenta completo. (RN-03)

#### Scenario: RN-03 Todo o nada
- **GIVEN** un registro de universidad que falla al guardar
- **WHEN** se revierte la operación
- **THEN** no queda ni la universidad, ni su entrada de bitácora, ni su mensaje de outbox

#### Scenario: Datos personales y bancarios fuera de los eventos
- **GIVEN** una universidad registrada
- **WHEN** se publica `UniversidadAliadaRegistrada`
- **THEN** el contenido no incluye el correo ni el teléfono del contacto ni el número de cuenta

### Requirement: Costos de matrícula de referencia por periodo
La Dirección MUST poder registrar el costo de matrícula de referencia de una o varias carreras activas de una universidad con convenio Vigente para un periodo académico existente. Cada costo MUST ser mayor que cero y MUST NOT existir ya otro costo de esa carrera para ese periodo. El registro MUST ser todo o nada y MUST conservar los costos de los periodos anteriores. (HU-31 pasos 3–5, CA-31.1, FA-2, RD-10)

#### Scenario: CA-31.1 Nuevo periodo
- **GIVEN** una carrera con costo de 1.200 en 2026-2
- **WHEN** la Dirección registra 1.350 para 2027-1
- **THEN** ambos costos quedan en el historial de la carrera

#### Scenario: FA-2 Costo cero o negativo
- **GIVEN** una solicitud con un costo de 0 para una carrera
- **WHEN** la Dirección la registra
- **THEN** el sistema la rechaza, señala esa carrera y no registra ningún costo

#### Scenario: Costo ya registrado para el periodo
- **GIVEN** una carrera que ya tiene costo en 2027-1
- **WHEN** la Dirección registra otro costo de esa carrera para 2027-1
- **THEN** el sistema lo rechaza y señala la carrera

#### Scenario: Todo o nada
- **GIVEN** una solicitud con un costo válido y otro inválido
- **WHEN** la Dirección la registra
- **THEN** no se registra ninguno de los dos

#### Scenario: Universidad sin convenio Vigente
- **GIVEN** una universidad cuyo convenio está Vencido
- **WHEN** la Dirección registra costos
- **THEN** el sistema lo rechaza

#### Scenario: Carrera retirada o ajena
- **GIVEN** una carrera retirada o que no es de la universidad
- **WHEN** la Dirección registra su costo
- **THEN** el sistema lo rechaza y señala la carrera

#### Scenario: Periodo académico inexistente
- **GIVEN** un periodo académico que no existe
- **WHEN** la Dirección registra costos para ese periodo
- **THEN** el sistema lo rechaza

### Requirement: Corrección de un costo no usado
La Dirección MUST poder corregir un costo con justificación solo si todavía no se usó en ninguna oferta, renovación ni desembolso. Cada corrección MUST quedar en el historial del costo con el monto anterior, el nuevo, la justificación y quién la hizo. Un costo usado MUST NOT modificarse. (FA-1, CA-31.4, RD-10)

#### Scenario: FA-1 Corregir un costo no usado
- **GIVEN** un costo de 1.350 en 2027-1 que no se usó en ningún cálculo
- **WHEN** la Dirección lo corrige a 1.400 con la justificación "Error de transcripción"
- **THEN** el costo queda en 1.400 y su historial muestra la corrección de 1.350 a 1.400 con la justificación

#### Scenario: CA-31.4 Costo ya usado
- **GIVEN** un costo de 2026-2 usado en una oferta
- **WHEN** la Dirección intenta corregirlo
- **THEN** el sistema lo rechaza e informa que ese periodo ya tiene cálculos asociados

#### Scenario: Corrección sin justificación o al mismo monto
- **GIVEN** un costo no usado
- **WHEN** la Dirección lo corrige sin justificación o al mismo monto
- **THEN** el sistema lo rechaza

#### Scenario: Costo inexistente
- **GIVEN** una carrera sin costo para el periodo indicado
- **WHEN** la Dirección intenta corregirlo
- **THEN** el sistema responde que el costo no existe

### Requirement: Inmutabilidad de matrícula frente a la emisión de ofertas

El servicio MUST usar las ofertas persistidas con cobertura total o parcial como evidencia de que se usó el costo de la universidad, carrera y periodo. La corrección MUST conservar la bitácora vigente y respetar el orden de confirmación cuando concurra con la emisión.

#### Scenario: Oferta emitida con costo de matrícula

- **GIVEN** una oferta emitida con cobertura total o parcial
- **WHEN** la Dirección intenta corregir el costo utilizado
- **THEN** la API responde 409 con `Costo.YaUsadoEnCalculos`

#### Scenario: Oferta de monto fijo o emisión sin confirmar

- **GIVEN** una oferta de monto fijo o un intento de emisión sin confirmar
- **WHEN** la Dirección corrige el costo con una justificación y el costo carece de otros usos
- **THEN** se registra la corrección con su historial y bitácora

#### Scenario: Corrección concurrente con emisión

- **GIVEN** una emisión que calcula con matrícula y una corrección sobre el mismo costo
- **WHEN** ambas operaciones coinciden
- **THEN** si la emisión confirma primero, la corrección se rechaza
- **AND** si la corrección confirma primero, la emisión usa el monto corregido

### Requirement: Historial y costo de cada periodo
El sistema MUST mostrar, por carrera, el historial de costos por periodo con sus correcciones, y MUST ofrecer el costo de un periodo para calcular montos. Un costo nuevo MUST NOT cambiar el costo de los periodos anteriores. (HU-31 pasos 2 y 6, CA-31.2)

#### Scenario: Historial por carrera
- **GIVEN** una carrera con costos en 2026-2 y 2027-1, y una corrección en 2027-1
- **WHEN** la Dirección consulta los costos de la universidad
- **THEN** ve ambos periodos de la carrera y la corrección de 2027-1

#### Scenario: CA-31.2 Valor histórico intacto
- **GIVEN** un costo de 1.200 en 2026-2
- **WHEN** se registra el costo de 1.350 para 2027-1
- **THEN** el costo de 2026-2 sigue siendo 1.200 y el de 2027-1 es 1.350

#### Scenario: Periodo sin costo
- **GIVEN** una carrera sin costo para 2028-1
- **WHEN** se pide el costo de 2028-1
- **THEN** no hay costo para ese periodo

### Requirement: Costos administrados solo por la Dirección con verificación en dos pasos
Solo la Dirección con verificación en dos pasos MUST poder registrar y corregir costos. La consulta del historial MUST exigir Dirección o Coordinador con verificación en dos pasos. Cada registro y corrección MUST quedar en la bitácora y en el outbox en la misma transacción. (RN-03, RN-12)

#### Scenario: El Coordinador no registra costos
- **GIVEN** un usuario Coordinador con verificación en dos pasos
- **WHEN** intenta registrar costos
- **THEN** el sistema le niega el acceso

#### Scenario: Bitácora de la corrección
- **GIVEN** una corrección válida
- **WHEN** se confirma
- **THEN** la bitácora registra `CostoDeMatriculaCorregido` con el monto anterior, el nuevo y la justificación

### Requirement: Condiciones de otorgamiento para el ranking

Programas MUST ofrecer una consulta JWT de integración que devuelve el menor cupo entre el ciclo y el disponible del programa, el presupuesto disponible y el monto del primer periodo para cada postulación solicitada (HU-20, HU-33, D-A3-07).

#### Scenario: Estimación con el presupuesto y el cupo vigentes

- **GIVEN** un programa Vigente con reservas y postulaciones en evaluación de su ciclo
- **WHEN** Evaluación solicita las condiciones de otorgamiento con un JWT de integración
- **THEN** Programas devuelve `cupoDelCiclo`, `presupuestoDisponible` y `montosEstimados` con `postulacionId` y `montoEstimado`
- **AND** calcula cada monto con la cobertura y, cuando corresponda, con el costo de matrícula de la carrera en el periodo del ciclo
- **AND** conserva las reservas y el uso de costos de matrícula

#### Scenario: Datos insuficientes para calcular el ranking

- **WHEN** una postulación solicitada no pertenece al catálogo en evaluación del ciclo o falta un costo necesario
- **THEN** Programas devuelve un error de negocio con la postulación afectada y sin montos parciales

### Requirement: Reserva atómica de presupuesto y cupo
Antes de emitir una oferta o aprobar una renovación, el sistema MUST verificar sobre los datos transaccionales del programa Vigente que el monto no supera el presupuesto disponible y, si es una oferta, que queda cupo, y MUST reservarlos en la misma operación atómica. Una oferta MUST ocupar un cupo; una renovación MUST NOT ocuparlo. (HU-33 pasos 1–6, RN-04, RN-05)

#### Scenario: CA-33.1 Reserva válida
- **GIVEN** un programa con disponible de 5.000 y cupo disponible 1
- **WHEN** se reserva una oferta de 1.200
- **THEN** el disponible pasa a 3.800 y el cupo disponible a 0
- **AND** se registra PresupuestoReservado

#### Scenario: Renovación sin cupo
- **GIVEN** un programa sin cupo disponible y con presupuesto suficiente
- **WHEN** se reserva una renovación de 1.000
- **THEN** la reserva se acepta y el cupo disponible sigue en 0

#### Scenario: Programa no Vigente
- **GIVEN** un programa En configuración
- **WHEN** se pide una reserva
- **THEN** el sistema la rechaza con Programa.NoVigente y no registra ninguna reserva

#### Scenario: Reintento de la misma operación
- **GIVEN** una reserva ya aceptada con un identificador de operación
- **WHEN** llega otra vez la misma operación
- **THEN** se devuelve la misma reserva sin descontar otra vez ni registrar otro evento

### Requirement: Rechazo por presupuesto insuficiente o sin cupo
Si el monto supera el disponible o la oferta no tiene cupo, el sistema MUST NOT reservar, MUST registrar ReservaDePresupuestoRechazada con el monto pedido y el disponible, y MUST devolver el rechazo con ambos valores. (HU-33 FA-1, FA-2)

#### Scenario: CA-33.2 Monto excesivo
- **GIVEN** un disponible de 1.000
- **WHEN** se pide reservar 1.200
- **THEN** se rechaza y se informa "disponible: 1.000"
- **AND** se registra ReservaDePresupuestoRechazada

#### Scenario: CA-33.3 Sin cupo
- **GIVEN** cupo disponible 0 y presupuesto suficiente
- **WHEN** se pide reservar una oferta
- **THEN** se rechaza con el motivo "sin cupo disponible"

### Requirement: Reservas simultáneas
Si dos solicitudes compiten por el último saldo del mismo programa, el sistema MUST aceptar solo una: la segunda MUST esperar al bloqueo, recalcular el disponible y, si ya no alcanza, rechazarse. (HU-33 FA-3, RNF de concurrencia)

#### Scenario: CA-33.4 Concurrencia
- **GIVEN** un disponible de 1.500
- **WHEN** se emiten al mismo tiempo dos ofertas de 1.000
- **THEN** solo una se reserva y la otra se rechaza

### Requirement: Liberación de una reserva
Cuando una oferta se rechaza o expira, una renovación se rechaza o una beca se revoca, el sistema MUST restar el monto no desembolsado del comprometido, MUST liberar el cupo si la reserva lo ocupaba y MUST registrar PresupuestoLiberado. Liberar una reserva ya liberada MUST NOT repetir el efecto. (HU-33 FA-4, CA-36.4)

#### Scenario: CA-33.5 Liberación
- **GIVEN** una oferta de 1.200 con su reserva
- **WHEN** la oferta expira y se libera la reserva
- **THEN** el comprometido baja 1.200 y el cupo disponible sube 1
- **AND** se registra PresupuestoLiberado

#### Scenario: Liberar dos veces
- **GIVEN** una reserva ya liberada
- **WHEN** se pide liberarla otra vez
- **THEN** el comprometido y el cupo no cambian y no se registra otro evento

#### Scenario: Liberar un origen sin reserva
- **GIVEN** una oferta que no tiene reserva en el programa
- **WHEN** se pide liberar su reserva
- **THEN** el sistema responde Reserva.NoEncontrada

### Requirement: Disponible nunca negativo
El presupuesto disponible de un programa MUST ser igual al total menos el comprometido menos el desembolsado y MUST NOT ser menor que cero tras cualquier secuencia de reservas y liberaciones. (HU-33 postcondiciones, CA-33.6, INV-PRG-04)

#### Scenario: CA-33.6 Nunca negativo
- **GIVEN** cualquier secuencia de reservas y liberaciones
- **WHEN** se consulta el programa
- **THEN** el disponible no es menor que cero

#### Scenario: Consultar las reservas del programa
- **GIVEN** un programa con reservas Vigentes y Liberadas
- **WHEN** la Dirección, el Administrador financiero o el Coordinador responsable consulta sus reservas
- **THEN** ve el comprometido, el disponible, el cupo disponible y cada reserva con su estado
- **AND** un Coordinador de otro programa recibe acceso denegado

### Requirement: Cifras del presupuesto y del cupo por programa
El sistema MUST mostrar por programa el presupuesto total, el comprometido (ofertas emitidas, becas sin desembolsar y renovaciones pendientes), el desembolsado, el disponible (total − comprometido − desembolsado), el cupo y el cupo disponible (cupo − ofertas emitidas − becas vigentes que lo ocupan), con la fecha y hora del último cálculo. (HU-32 pasos 2 y 4, RF-12)

#### Scenario: CA-32.1 Cálculo
- **GIVEN** un programa con total 50.000, ofertas emitidas por 4.000, becas sin desembolsar por 10.000, renovaciones pendientes por 6.000 y desembolsado 12.000
- **WHEN** se consulta
- **THEN** el comprometido es 20.000 y el disponible 18.000

#### Scenario: CA-32.2 Cupo
- **GIVEN** un cupo de 10 con 2 ofertas emitidas y 6 becas vigentes
- **WHEN** se consulta
- **THEN** el cupo disponible es 2

#### Scenario: CA-32.3 Renovaciones cuentan
- **GIVEN** una solicitud de renovación pendiente de 3.000
- **WHEN** se consulta el programa
- **THEN** el disponible baja 3.000 antes de que se apruebe

#### Scenario: FA-2 Disponible en cero
- **GIVEN** un programa sin presupuesto disponible
- **WHEN** se lista
- **THEN** se marca como "sin presupuesto disponible"

### Requirement: Consistencia de cupo y alcance en la vista de presupuesto

El servicio MUST actualizar la vista y registrar la bitácora y el outbox en la transacción del programa cuando cambien sus cifras, estado o coordinador. La Dirección con 2FA MAY aumentar el cupo de un programa Vigente por la ruta de modificación.

#### Scenario: Aumento de cupo en un programa Vigente

- **GIVEN** un programa Vigente con cupo ocupado
- **WHEN** la Dirección con 2FA envía un aumento de cupo y mantiene los demás datos
- **THEN** aumentan el cupo total y el disponible y la bitácora registra los cupos anterior y nuevo

#### Scenario: Modificación no permitida en un programa Vigente

- **WHEN** la Dirección intenta reducir el cupo o cambiar otro dato del programa Vigente
- **THEN** la modificación se rechaza y la vista conserva las cifras anteriores

#### Scenario: Alta y reasignación visibles al confirmar

- **WHEN** se registra un programa o se cambia su coordinador
- **THEN** la vista refleja el alta o el nuevo responsable en la misma transacción
- **AND** el coordinador anterior pierde acceso al detalle del historial de ese programa

#### Scenario: Instalación sobre datos existentes

- **GIVEN** filas de presupuesto faltantes o desactualizadas
- **WHEN** se aplica la migración
- **THEN** la vista refleja las cifras, estado y coordinador actuales de cada programa

### Requirement: Programas visibles según el rol
La Dirección y el Administrador financiero MUST ver todos los programas; el Coordinador MUST ver solo los programas de los que es responsable y MUST NOT acceder al detalle de otro programa. Todos MUST haber iniciado sesión con verificación en dos pasos. (HU-32 precondiciones, CA-32.5, FA-1, FA-3, RN-12)

#### Scenario: CA-32.5 Alcance
- **GIVEN** un Coordinador responsable de un programa y otros programas de otros coordinadores
- **WHEN** consulta la lista
- **THEN** solo ve los programas de los que es responsable

#### Scenario: FA-1 Sin programas
- **GIVEN** un Coordinador sin programas
- **WHEN** consulta la lista
- **THEN** la lista está vacía

#### Scenario: FA-3 Coordinador de otro programa
- **GIVEN** un Coordinador que no es responsable de un programa
- **WHEN** pide su detalle
- **THEN** el sistema le niega el acceso

#### Scenario: Detalle con aportes por donante
- **GIVEN** un programa con aportes de dos donantes y un ajuste
- **WHEN** el Administrador financiero pide el detalle
- **THEN** ve el desglose del comprometido y el neto aportado por cada donante

### Requirement: Cifras actualizadas sin recargar
Cada evento que cambia las cifras de un programa (aporte, ajuste, reserva, liberación, registro, aprobación) MUST actualizar el modelo de consulta en la misma transacción y MUST publicar PresupuestoDelProgramaActualizado con las cifras nuevas para que las pantallas abiertas se actualicen sin recargar. (HU-32 paso 5, CA-32.4)

#### Scenario: CA-32.4 Actualización en vivo
- **GIVEN** la pantalla de un programa abierta
- **WHEN** se reserva una oferta de 1.000 en ese programa
- **THEN** se publica PresupuestoDelProgramaActualizado con el disponible 1.000 menor
- **AND** la consulta muestra el disponible nuevo

### Requirement: Emisión de la oferta de beca
El sistema MUST emitir una oferta solo para una postulación seleccionada en un ranking emitido o propuesta desde la lista de espera, sin marca de discrepancia y sin otra oferta vigente, por el Coordinador responsable del programa Vigente con verificación en dos pasos. Al emitirla MUST revalidar el no doble beneficio, calcular el monto del primer periodo con la cobertura y el costo de matrícula vigente, reservar presupuesto y cupo, generar la carta de otorgamiento en PDF, guardarla en Firebase, crear la oferta Emitida con lo prometido copiado y su fecha límite, y registrar OfertaEmitida. (HU-34 pasos 1–8, RF-15)

#### Scenario: CA-34.1 Emisión válida
- **GIVEN** una postulación seleccionada de un programa de cobertura parcial al 50 % y un costo de referencia de 1.200
- **WHEN** el Coordinador emite la oferta
- **THEN** la oferta queda Emitida con monto 600 por periodo
- **AND** el comprometido del programa sube 600
- **AND** se registra OfertaEmitida para que la postulación quede Otorgada

#### Scenario: CA-34.2 Carta completa
- **GIVEN** una oferta emitida
- **WHEN** se revisa su carta
- **THEN** el PDF contiene nombre, programa, monto, duración, condiciones de permanencia y fecha límite, y está guardado en Firebase

#### Scenario: CA-34.3 Sin saltar etapas
- **GIVEN** una postulación En verificación (no seleccionada)
- **WHEN** se intenta emitir una oferta
- **THEN** se rechaza con Oferta.PostulacionNoSeleccionada

#### Scenario: CA-34.4 Fuera del corte
- **GIVEN** una postulación en la lista de espera que no fue propuesta
- **WHEN** se intenta emitir
- **THEN** se rechaza

#### Scenario: Oferta repetida
- **GIVEN** una postulación que ya tiene una oferta Emitida
- **WHEN** se intenta emitir otra
- **THEN** se rechaza con Oferta.YaExisteParaLaPostulacion

#### Scenario: Fecha límite
- **GIVEN** un programa con 10 días para responder
- **WHEN** se emite una oferta
- **THEN** la fecha límite es el final del décimo día siguiente, hora de Caracas

### Requirement: Ofertas que no se emiten
El sistema MUST NOT emitir la oferta cuando el no doble beneficio la impide, cuando la reserva de presupuesto o cupo se rechaza, o cuando falta el costo de matrícula del periodo; en cada caso MUST informar el motivo, MUST dejar la postulación En evaluación (o rechazada por doble beneficio) y MUST registrar la constancia correspondiente. (HU-34 FA-1, FA-2, FA-3)

#### Scenario: CA-34.5 Doble beneficio
- **GIVEN** un postulante que obtuvo una beca de cobertura completa después de postular
- **WHEN** se emite una oferta de cobertura completa
- **THEN** no se emite y se registra PostulacionRechazadaPorDobleBeneficio

#### Scenario: Regla A sin acumulación
- **GIVEN** un postulante con una beca vigente en el mismo periodo y un programa que no permite acumulación
- **WHEN** se emite la oferta
- **THEN** no se emite por no doble beneficio

#### Scenario: CA-34.6 Presupuesto agotado
- **GIVEN** un disponible menor que el monto
- **WHEN** se emite
- **THEN** no se emite, se informa el disponible y la postulación sigue En evaluación

#### Scenario: FA-3 Falta el costo de matrícula
- **GIVEN** una carrera sin costo de matrícula para el periodo
- **WHEN** se emite una oferta de cobertura total
- **THEN** no se emite y se registra CostoDeMatriculaFaltante

### Requirement: Emisión todo o nada y en lote
Si la carta no se genera o no se guarda, el sistema MUST deshacer la emisión completa: sin oferta, sin reserva y sin cambio de estado. En una emisión múltiple, cada postulación MUST procesarse por separado y el sistema MUST informar cuántas se emitieron y cuáles no, con su motivo. (HU-34 FA-4, FA-6)

#### Scenario: CA-34.7 Todo o nada
- **GIVEN** una falla al guardar la carta
- **WHEN** se emite la oferta
- **THEN** no existe oferta, la postulación sigue en la bandeja y no hay reserva

#### Scenario: FA-6 Emisión múltiple
- **GIVEN** tres postulaciones, una de ellas sin presupuesto suficiente
- **WHEN** el Coordinador las emite juntas
- **THEN** se emiten dos y el resultado indica la tercera con su motivo

### Requirement: Aceptación de la oferta de beca
El sistema MUST aceptar la respuesta a una oferta Emitida solo del postulante dueño y antes de su fecha límite según la hora del servidor, y MUST revalidar la regla B de no doble beneficio. Al aceptar MUST cambiar la oferta a Aceptada, MUST registrar OfertaAceptada con el identificador de la beca para que el Área 5 la cree en Otorgada (y la active si el programa no exige compromiso), MUST habilitar al Becario y, si el programa exige compromiso, MUST crear el compromiso Pendiente con su fecha límite de entrega. La postulación MUST seguir Otorgada. (HU-35 pasos 3–8, FA-1, RF-16, RD-11)

#### Scenario: CA-35.1 Aceptar sin compromiso
- **GIVEN** una oferta Emitida de un programa que no exige compromiso
- **WHEN** el postulante acepta antes de la fecha límite
- **THEN** la oferta queda Aceptada
- **AND** se registra OfertaAceptada sin compromiso para que el Área 5 cree la beca y la active

#### Scenario: CA-35.2 Aceptar con compromiso
- **GIVEN** un programa que exige compromiso
- **WHEN** el postulante acepta
- **THEN** el compromiso queda Pendiente con su fecha límite de entrega y no habilita desembolsos

#### Scenario: Becario único
- **GIVEN** un postulante que ya es becario por otra oferta
- **WHEN** acepta una segunda oferta
- **THEN** se reutiliza el mismo becario

#### Scenario: CA-35.4 Fuera de plazo
- **GIVEN** una fecha límite 2026-12-10 23:59
- **WHEN** el postulante acepta el 2026-12-11 00:05
- **THEN** se rechaza la respuesta con Oferta.Vencida

#### Scenario: CA-35.6 Doble beneficio
- **GIVEN** un postulante con una beca de cobertura completa vigente
- **WHEN** acepta otra oferta de cobertura completa
- **THEN** no se acepta, la oferta sigue Emitida y se informa el motivo

#### Scenario: Oferta de otro postulante
- **GIVEN** una oferta de otro postulante
- **WHEN** un postulante intenta responderla
- **THEN** se rechaza con Oferta.NoEsDelPostulante

### Requirement: Rechazo de la oferta de beca
Al rechazar una oferta Emitida dentro de su plazo, el sistema MUST cambiarla a Rechazada con el motivo opcional del postulante, MUST liberar su reserva de presupuesto y cupo y MUST registrar OfertaRechazada. No MUST crearse beca y la postulación MUST seguir Otorgada. (HU-35 FA-2, CA-35.3, CA-35.5)

#### Scenario: CA-35.3 Rechazar
- **GIVEN** una oferta de 600
- **WHEN** el postulante la rechaza
- **THEN** la oferta queda Rechazada, el comprometido baja 600 y el cupo sube 1
- **AND** se registra OfertaRechazada para proponer al siguiente de la lista de espera

#### Scenario: CA-35.5 Postulación intacta
- **GIVEN** una oferta rechazada
- **WHEN** se revisan los eventos publicados
- **THEN** no hay ningún cambio de estado de la postulación

### Requirement: Respuestas sin efecto
Una segunda respuesta a una oferta ya Aceptada o Rechazada MUST NOT tener efecto y el sistema MUST informar su estado; dos respuestas simultáneas MUST aplicarse solo una vez. (HU-35 FA-5)

#### Scenario: FA-5 Respuesta repetida
- **GIVEN** una oferta ya Aceptada
- **WHEN** el postulante la rechaza
- **THEN** no cambia y se informa que ya está Aceptada

### Requirement: Expiración automática de ofertas no respondidas
Al pasar la fecha límite de respuesta, el sistema MUST cambiar cada oferta que siga Emitida a Expirada, MUST liberar su reserva de presupuesto y cupo y MUST registrar OfertaExpirada y PresupuestoLiberado con el actor Sistema para que se proponga al siguiente de la lista de espera. Una oferta expirada MUST NOT quedar como Rechazada. (HU-36, RF-15, RF-16)

#### Scenario: CA-36.1 Expiración
- **GIVEN** una oferta Emitida de 600 con fecha límite 2026-12-10 23:59 sin respuesta
- **WHEN** corre el proceso después de esa hora
- **THEN** queda Expirada y el comprometido baja 600

#### Scenario: CA-36.2 Llamado al siguiente
- **GIVEN** una oferta que expira
- **WHEN** el proceso la procesa
- **THEN** se registra OfertaExpirada para que el Área 2 proponga al siguiente de la lista de espera

#### Scenario: CA-36.5 Expirada no es Rechazada
- **GIVEN** una oferta vencida sin respuesta
- **WHEN** expira
- **THEN** su estado es Expirada

#### Scenario: Oferta todavía en plazo
- **GIVEN** una oferta Emitida cuya fecha límite no ha pasado
- **WHEN** corre el proceso
- **THEN** sigue Emitida

### Requirement: Expiración sin duplicados y respetando las respuestas a tiempo
El proceso MUST procesar solo las ofertas que siguen Emitidas: una oferta aceptada o rechazada antes de su fecha límite MUST NOT expirar, y correr el proceso más de una vez MUST NOT liberar la reserva dos veces. (HU-36 FA-1, FA-3)

#### Scenario: CA-36.3 Respuesta a tiempo
- **GIVEN** una aceptación registrada a las 23:58 del último día
- **WHEN** corre el proceso
- **THEN** la oferta no expira

#### Scenario: CA-36.4 Sin duplicados
- **GIVEN** que el proceso corre dos veces
- **WHEN** termina la segunda corrida
- **THEN** la reserva se liberó una sola vez

### Requirement: Carga del compromiso firmado
El sistema MUST permitir al becario dueño cargar el compromiso firmado mientras esté Pendiente o Rechazado y su beca Otorgada, MUST validar formato y tamaño (PDF, JPG o PNG, hasta 10 MB), MUST guardarlo en Firebase asociado a la beca como una versión nueva sin borrar las anteriores, MUST cambiar el compromiso a En revisión y MUST registrar CompromisoCargado. (HU-37 pasos 3–5, RF-17, RD-01)

#### Scenario: CA-37.1 Carga válida
- **GIVEN** un compromiso Pendiente
- **WHEN** el becario carga un PDF firmado
- **THEN** queda En revisión, el archivo está en Firebase y se registra CompromisoCargado para notificar al Coordinador

#### Scenario: CA-37.2 Recarga tras rechazo
- **GIVEN** un compromiso Rechazado
- **WHEN** el becario carga una versión nueva
- **THEN** queda En revisión y la versión rechazada se conserva

#### Scenario: FA-1 Archivo inválido
- **GIVEN** un archivo que no es PDF, JPG ni PNG o que supera 10 MB
- **WHEN** el becario lo carga
- **THEN** no se guarda y se indican los formatos y el tamaño permitidos

#### Scenario: FA-4 Compromiso ya en revisión
- **GIVEN** un compromiso En revisión
- **WHEN** el becario intenta otra carga
- **THEN** se rechaza hasta que el Coordinador resuelva

#### Scenario: CA-37.5 Programa sin compromiso
- **GIVEN** una beca de un programa que no exige compromiso
- **WHEN** se busca la acción de carga
- **THEN** no existe compromiso para esa beca

#### Scenario: Descargar el compromiso
- **GIVEN** un compromiso Pendiente
- **WHEN** el becario lo descarga
- **THEN** recibe un PDF con las obligaciones del programa, sus datos y los de su beca

### Requirement: Desembolsos bloqueados sin compromiso aprobado
Mientras el compromiso de una beca no esté Aprobado, el sistema MUST informar que la beca no habilita desembolsos; una beca de un programa sin compromiso MUST habilitarlos. (RN-17, CA-37.3)

#### Scenario: CA-37.3 Bloqueo de desembolsos
- **GIVEN** un compromiso En revisión
- **WHEN** el Área 4 consulta si la beca habilita desembolsos
- **THEN** la respuesta es que no

#### Scenario: Programa sin compromiso habilita desembolsos
- **GIVEN** una beca sin compromiso
- **WHEN** se consulta
- **THEN** la respuesta es que sí

### Requirement: Verificación de beca y obligación de compromiso

El servicio MUST comprobar la oferta aceptada de la beca antes de informar que satisface el requisito de compromiso para desembolsos.

#### Scenario: Beca desconocida

- **WHEN** se consulta un identificador sin oferta aceptada en Programas
- **THEN** la API responde 404

#### Scenario: Compromiso obligatorio ausente

- **GIVEN** la oferta aceptada exige compromiso y falta su registro
- **WHEN** se consulta la habilitación
- **THEN** la respuesta informa que el requisito impide desembolsar

#### Scenario: Beca exenta confirmada

- **GIVEN** la oferta aceptada quedó exenta de compromiso
- **WHEN** se consulta la habilitación
- **THEN** la respuesta informa que el requisito de compromiso se satisface

### Requirement: Alerta de compromiso no entregado a tiempo
Cuando un compromiso Pendiente o Rechazado supera su fecha límite de entrega, el sistema MUST registrar CompromisoNoEntregadoATiempo una sola vez para alertar al Coordinador; la beca MUST seguir Otorgada y el becario MUST poder cargarlo todavía. (HU-37 FA-3, CA-37.4)

#### Scenario: CA-37.4 Vencimiento
- **GIVEN** un compromiso Pendiente con fecha límite vencida
- **WHEN** corre el proceso diario
- **THEN** se registra CompromisoNoEntregadoATiempo y el compromiso sigue admitiendo la carga

#### Scenario: Alerta una sola vez
- **GIVEN** un compromiso ya alertado
- **WHEN** el proceso corre otra vez
- **THEN** no se registra otra alerta

### Requirement: Aprobación del compromiso
El sistema MUST permitir al Coordinador responsable del programa, con verificación en dos pasos y sin conflicto declarado con el becario, aprobar un compromiso En revisión de una beca Otorgada; al aprobarlo MUST cambiarlo a Aprobado, MUST habilitar los desembolsos de la beca y MUST registrar CompromisoAprobado para que la beca pase de Otorgada a Activa. (HU-38 pasos 3–6, RF-17, RN-17, RN-02)

#### Scenario: CA-38.1 Aprobación activa la beca
- **GIVEN** un compromiso En revisión de una beca Otorgada
- **WHEN** el Coordinador lo aprueba
- **THEN** el compromiso queda Aprobado y se registra CompromisoAprobado para activar la beca

#### Scenario: CA-38.2 Habilita desembolsos
- **GIVEN** una beca con el compromiso aprobado
- **WHEN** el Área 4 consulta si habilita desembolsos
- **THEN** la respuesta es que sí

#### Scenario: CA-38.5 Sin atajos
- **GIVEN** un compromiso Pendiente (no cargado)
- **WHEN** el Coordinador intenta aprobarlo
- **THEN** no se permite

#### Scenario: FA-3 Beca ya no Otorgada
- **GIVEN** una beca revocada mientras el compromiso estaba en revisión
- **WHEN** el Coordinador aprueba
- **THEN** no se aprueba y se informa que la beca ya no está Otorgada

#### Scenario: Conflicto declarado
- **GIVEN** un Coordinador que declaró conflicto con el becario
- **WHEN** intenta aprobar su compromiso
- **THEN** el servidor lo rechaza y el compromiso no aparece en su bandeja

### Requirement: Rechazo del compromiso con motivo
Al rechazar un compromiso En revisión, el sistema MUST exigir un motivo, MUST cambiarlo a Rechazado manteniendo la beca Otorgada y los desembolsos bloqueados, y MUST registrar CompromisoRechazado con el motivo y la fecha límite para volver a cargarlo. (HU-38 FA-1, FA-2)

#### Scenario: CA-38.3 Rechazo con motivo
- **GIVEN** un compromiso En revisión
- **WHEN** el Coordinador lo rechaza con el motivo "falta la firma"
- **THEN** queda Rechazado, los desembolsos siguen bloqueados y el becario recibe el motivo

#### Scenario: CA-38.4 Motivo obligatorio
- **GIVEN** un rechazo sin motivo
- **WHEN** se confirma
- **THEN** no se registra

### Requirement: Bandeja de compromisos por revisar
El sistema MUST mostrar al Coordinador los compromisos En revisión de sus programas con el becario, el programa, el archivo y la fecha de carga, sin los becarios con los que declaró conflicto. (HU-38 pasos 1–2)

#### Scenario: Bandeja del Coordinador
- **GIVEN** compromisos En revisión de su programa y de otro programa
- **WHEN** el Coordinador abre la bandeja
- **THEN** solo ve los de su programa

### Requirement: Historial de postulaciones y becas
El sistema MUST permitir consultar el historial de postulaciones y becas por persona (identificación), por programa o por periodo académico, en orden cronológico, con el estado de cada una con el nombre del PRD, sus montos, su total desembolsado, su cumplimiento académico y su motivo de finalización, sin datos socioeconómicos. (HU-39 pasos 1–3, RF-18, FA-1, FA-3)

#### Scenario: CA-39.1 Por persona
- **GIVEN** una persona con una postulación Retirada en 2025-2 y una beca Activa en 2026-1
- **WHEN** se consulta por su identificación
- **THEN** aparecen ambas en orden cronológico con su estado y motivo

#### Scenario: CA-39.2 Por programa y por periodo
- **GIVEN** un programa con 12 becas en 2026-1
- **WHEN** se consulta por ese programa y ese periodo
- **THEN** aparecen las 12

#### Scenario: FA-1 Sin resultados
- **GIVEN** una identificación sin postulaciones ni becas
- **WHEN** se consulta
- **THEN** el resultado está vacío

#### Scenario: Desembolsos y devoluciones
- **GIVEN** una beca con dos desembolsos pagados y uno devuelto
- **WHEN** se consulta
- **THEN** el total desembolsado descuenta el devuelto

### Requirement: Beca vigente señalada
En la consulta por persona, el sistema MUST indicar si tiene hoy alguna beca vigente (Otorgada, Activa, Suspendida o Renovada) y si es de cobertura completa. (HU-39 paso 4, RN-01)

#### Scenario: CA-39.3 Beca vigente señalada
- **GIVEN** una persona con una beca de cobertura completa Suspendida
- **WHEN** se consulta
- **THEN** se indica que tiene una beca vigente de cobertura completa

### Requirement: Alcance del historial según el rol
El sistema MUST mostrar al Coordinador el detalle completo de sus programas y, de otros programas, solo programa, periodo, estado y cobertura; la Dirección y el Administrador financiero MUST ver el detalle completo; cualquier otro rol MUST recibir acceso denegado. (HU-39 FA-2, FA-4, RN-12)

#### Scenario: CA-39.4 Alcance
- **GIVEN** un Coordinador del programa A
- **WHEN** consulta una beca del programa B
- **THEN** no ve montos ni cumplimiento académico

#### Scenario: CA-39.5 Acceso denegado
- **GIVEN** un miembro del comité evaluador
- **WHEN** intenta consultar el historial
- **THEN** se le niega el acceso

### Requirement: Reserva vinculada a la beca al aceptar

Al aceptar una oferta, el servicio MUST asociar su reserva vigente a la beca dentro de la misma transacción. El identificador de la reserva y las cifras totales de presupuesto y cupo se conservan.

#### Scenario: Aceptación con reserva vigente

- **GIVEN** una oferta emitida con su reserva vigente
- **WHEN** el postulante titular acepta la oferta
- **THEN** la reserva queda identificada por la beca y la vista mueve su monto de ofertas emitidas a becas sin desembolsar
- **AND** el monto total comprometido, el disponible y el cupo ocupado conservan sus valores

#### Scenario: Oferta sin reserva vigente

- **WHEN** el postulante intenta aceptar una oferta cuya reserva se liberó o falta
- **THEN** el sistema responde 409 y no confirma la aceptación ni sus efectos

#### Scenario: Reservas de ofertas aceptadas previamente

- **WHEN** se aplica la migración sobre datos existentes
- **THEN** las reservas de ofertas aceptadas quedan vinculadas a su beca y la vista refleja el desglose corregido

### Requirement: Desembolsos netos en el historial

El historial MUST descontar el monto efectivamente devuelto de cada desembolso. Las devoluciones MUST aplicarse una sola vez por evento, independientemente del orden de llegada.

#### Scenario: Devolución parcial

- **GIVEN** un desembolso pagado de 600 y una devolución parcial de 150
- **WHEN** se consulta la beca
- **THEN** el historial refleja un desembolso neto de 450

#### Scenario: Devolución recibida antes del pago

- **WHEN** la devolución se procesa antes del pago asociado
- **THEN** queda registrada y se descuenta cuando llega el pago

#### Scenario: Eventos concurrentes y reentregados

- **WHEN** llegan devoluciones distintas para el mismo desembolso y una se reentrega
- **THEN** cada devolución distinta se aplica una vez y el desembolso neto es como mínimo cero

#### Scenario: Datos anteriores

- **WHEN** se migra un desembolso que ya estaba marcado como devuelto
- **THEN** conserva su importe neto previo

### Requirement: Pagos y devoluciones en el presupuesto del programa

El agregado de Programa MUST imputar pagos sobre reservas vigentes de beca hasta el saldo pendiente y revertir devoluciones hasta el saldo neto del pago original. MUST conservar los identificadores de operación y rechazar su reutilización con datos diferentes (RN-04, HU-32, HU-33).

#### Scenario: Pago y devolución parcial en una reserva vigente

- **GIVEN** una reserva de beca por 1.200
- **WHEN** se imputa un pago de 600 y se devuelve 150 de ese pago
- **THEN** quedan 750 comprometidos y 450 desembolsados
- **AND** repetir cualquiera de las operaciones conserva los saldos

#### Scenario: Devolución de un pago sobre una reserva liberada

- **WHEN** se registra una devolución válida después de liberar la reserva
- **THEN** baja el desembolsado y sube el disponible por el mismo monto
- **AND** no se restablece el comprometido ni se vuelve a ocupar el cupo

### Requirement: Universidad de la oferta aceptada para Gestión de la Beca

Para HU-35 (RF-16), el servicio Programas MUST incluir en el evento de integración `OfertaAceptada` el `universidadId` de la oferta aceptada, sea obligatorio o no el compromiso. El `becaId` del evento MUST coincidir con el de la aceptación. La aceptación y el registro del evento en el outbox MUST confirmarse en la misma transacción.

#### Scenario: CA-35.1 Oferta exenta de compromiso

- **GIVEN** una oferta Emitida cuya universidad está registrada en la oferta y cuyo programa no exige compromiso
- **WHEN** el postulante titular acepta la oferta
- **THEN** `OfertaAceptada` contiene `universidadId`, el `becaId` de la aceptación y `exigeCompromiso` en `false`

#### Scenario: CA-35.2 Oferta con compromiso obligatorio

- **GIVEN** una oferta Emitida cuya universidad está registrada en la oferta y cuyo programa exige compromiso
- **WHEN** el postulante titular acepta la oferta
- **THEN** `OfertaAceptada` contiene `universidadId`, el `becaId` de la aceptación y `exigeCompromiso` en `true`
- **AND** el compromiso queda `Pendiente` para esa misma beca

### Requirement: Entrega autenticada de eventos de otorgamiento a Gestión de Becas

Con el destino dedicado habilitado, Programas MUST enviar `OfertaAceptada` y `CompromisoAprobado` desde su outbox a Gestión de Becas con el JWT de servicio obtenido de Keycloak. El sobre MUST conservar su `eventoId` y contenido. (RF-16, RF-17, HU-35 y HU-38)

#### Scenario: Entrega autenticada de cada evento

- **GIVEN** un evento de aceptación o aprobación y la integración configurada
- **WHEN** el despachador procesa el evento
- **THEN** el receptor dedicado recibe el evento con un encabezado Bearer y los demás destinos conservan sus publicaciones

#### Scenario: Destino dedicado repetido en la lista general

- **GIVEN** la URL dedicada también está en `EVENTOS_DESTINOS`
- **WHEN** el despachador entrega el evento
- **THEN** esa URL recibe solo la solicitud autenticada

#### Scenario: Fallo al obtener el token o entregar el evento

- **WHEN** Keycloak o el receptor devuelve un error
- **THEN** el mensaje queda pendiente de reintento con el mismo `eventoId`

### Requirement: Entrega autenticada de rechazos a Evaluación

Con el destino dedicado configurado, Programas MUST entregar `OfertaRechazada` a Evaluación desde su outbox usando un JWT de servicio de Keycloak. MUST conservar el `eventoId`, `cicloId` y `montoLiberado` del rechazo, incluso cuando el monto es cero. (HU-35, RF-16 y HU-24, RF-10)

#### Scenario: La oferta libera su reserva

- **WHEN** se rechaza una oferta y se liberan 1.200
- **THEN** el trabajo recurrente entrega el evento autenticado y Evaluación propone al primer candidato que cabe en ese importe

#### Scenario: La reserva ya estaba liberada

- **WHEN** se rechaza una oferta cuya reserva ya fue liberada
- **THEN** el trabajo recurrente entrega el evento autenticado con monto cero y Evaluación conserva la lista

### Requirement: Valor predeterminado del despacho recurrente de Programas

Programas SHALL habilitar Hangfire si falta `Hangfire__Habilitado` o el valor está vacío o solo tiene espacios. Si el valor es `false`, SHALL omitir el registro de los trabajos recurrentes.

#### Scenario: Configuración vacía del entorno local

- **WHEN** Programas arranca con `Hangfire__Habilitado` vacío
- **THEN** registra el despacho recurrente del outbox sin error de conversión

#### Scenario: Desactivación explícita de Hangfire

- **WHEN** Programas arranca con `Hangfire__Habilitado=false`
- **THEN** no registra el despacho recurrente

### Requirement: Entrega autenticada del vencimiento de oferta a Evaluación

Cuando el destino autenticado de Evaluación esté configurado, el despachador de Programas SHALL entregar `OfertaExpirada` con el JWT del cliente de servicio de Evaluación y preservar `eventoId`, `cicloId` y `montoLiberado`, incluido cero.

#### Scenario: Vencimiento con reserva vigente

- **WHEN** el trabajo programado expira una oferta y libera 1.200 del ciclo
- **THEN** el outbox entrega automáticamente a Evaluación un `OfertaExpirada` autenticado con `montoLiberado` de 1.200, y Evaluación propone a la primera postulación elegible dentro del monto

#### Scenario: Vencimiento tras liberar la reserva

- **WHEN** el trabajo programado expira una oferta cuya reserva ya fue liberada
- **THEN** el outbox entrega automáticamente a Evaluación un `OfertaExpirada` autenticado con `montoLiberado` cero y la lista de espera conserva su estado

### Requirement: Entrega autenticada de la emisión de oferta a Evaluación

Con el destino autenticado de Evaluación habilitado, Programas SHALL entregar automáticamente `OfertaEmitida` desde su outbox con el JWT del cliente de Evaluación, conservando `eventoId`, `ofertaId`, `cicloId` y `postulacionId`. El envío a Postulaciones SHALL conservar su configuración y sus credenciales.

#### Scenario: Emisión de una oferta de reemplazo

- **WHEN** el Coordinador emite una oferta para una postulación en estado `Propuesta` en la lista de espera
- **THEN** Evaluación recibe `OfertaEmitida` y retira la postulación de las pendientes al pasarla a `Llamada`, preservando las demás entradas

#### Scenario: Envío a dos destinatarios autenticados

- **WHEN** Evaluación y Postulaciones están configurados como destinos
- **THEN** ambos reciben el mismo `eventoId` mediante el JWT de su cliente y Evaluación recibe una sola entrega por intento

### Requirement: Monto liberado al cerrar una oferta

Programas MUST publicar `cicloId` y `montoLiberado` en `OfertaRechazada` y `OfertaExpirada`. El monto MUST ser el que realmente libera esa operación. El cierre, la bitácora, el outbox y la liberación que corresponda MUST confirmarse en la misma transacción. (HU-35 CA-35.3, HU-36 CA-36.1 y CA-36.4, RF-15, RF-16)

#### Scenario: Rechazo de oferta con reserva vigente

- **GIVEN** una oferta Emitida con reserva vigente
- **WHEN** el postulante titular la rechaza dentro del plazo
- **THEN** `OfertaRechazada` contiene el ciclo de la oferta y el importe de su liberación

#### Scenario: Vencimiento de oferta con reserva vigente

- **GIVEN** una oferta que sigue Emitida con plazo vencido y reserva vigente
- **WHEN** el proceso programado la expira y vuelve a ejecutarse
- **THEN** se registra un único `OfertaExpirada` con el ciclo y el importe liberado

#### Scenario: Cierre sin nueva liberación

- **WHEN** se cierra una oferta cuya reserva falta o ya está liberada
- **THEN** el evento de cierre informa un `montoLiberado` de cero

### Requirement: Nombre del becario en BecarioHabilitado
Al emitir `BecarioHabilitado`, `Ascenso.Programas` MUST incluir el campo opcional `nombre` con el nombre del postulante cuando esté disponible en su bandeja de seleccionadas, sin incluir `identificacion`, correo ni datos socioeconómicos (RD-25).

#### Scenario: Becario habilitado con nombre disponible
- **GIVEN** una oferta aceptada cuya postulación seleccionada tiene `NombreDelPostulante`
- **WHEN** se habilita al becario y se traduce `BecarioHabilitado`
- **THEN** el contenido incluye `nombre` y omite `identificacion`, correo y datos sensibles

### Requirement: Consulta interna de responsables del programa
`Ascenso.Programas` MUST exponer `GET /internos/programas/{programaId}/responsables` protegido con rol `Integracion`, conservando `/responsable` singular. Debe resolver `nombre` y `correo` del coordinador contra Administración y responder `503` si Administración no está disponible.

#### Scenario: Responsables resueltos o fallo de Administración
- **GIVEN** un programa existente con coordinador responsable
- **WHEN** Comunicaciones invoca `/internos/programas/{programaId}/responsables` con JWT `Integracion`
- **THEN** responde `200` con `{ programaId, coordinadores: [{ usuarioId, nombre, correo }] }`, o `503` si Administración falla

### Requirement: Consulta interna de uso de periodo en Programas
`Ascenso.Programas` MUST exponer `GET /internos/periodos/{codigo}/en-uso` protegido con rol `Integracion` o `ServicioInterno`. Debe validar el formato `AAAA-N`, resolver el periodo en Calendario y reportar `enUso: true` si existen programas, aportes, reservas, ofertas, costos o historial ligados. (CA-78.6)

#### Scenario: Periodo en uso, libre o inválido
- **GIVEN** un periodo con formato `AAAA-N`
- **WHEN** Administración consulta `GET /internos/periodos/{codigo}/en-uso` con JWT válido
- **THEN** responde `200` con `enUso` correcto, `400` para formato inválido y `503` si Calendario no responde

### Requirement: Documentos de soporte de auditoría en Programas
`Ascenso.Programas` MUST exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con rol `Integracion` (y `azp` configurado si existe) para servir `CartaDeOtorgamiento` (por `becaId`) y `ConvenioConUniversidad` (por `convenioId`) como `application/pdf`.

#### Scenario: Descarga de carta o convenio
- **GIVEN** una oferta aceptada con `becaId` o un convenio existente con archivo en almacén
- **WHEN** Reportería solicita el documento con JWT válido
- **THEN** responde `200` con `application/pdf` y `Content-Disposition: attachment`, `400` para `Guid.Empty` y `404` si no existe

### Requirement: Emisión idempotente de aperturas académicas
`Ascenso.Programas` MUST emitir `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` desde programas `Vigente` configurados usando `eventoId` determinista en su outbox y entrega autenticada hacia Gestión de Becas, sin emitir aperturas parciales si Calendario falla.

#### Scenario: Apertura sin duplicados ante reejecución
- **GIVEN** un programa `Vigente` con plazos y ventana configurados y un periodo actual en Calendario
- **WHEN** se ejecuta el proceso de apertura dos veces
- **THEN** el outbox registra una sola vez cada evento con el mismo `eventoId` determinista y `desde < hasta`

### Requirement: Presupuesto por periodo y convenio universitario para Área 4
`Ascenso.Programas` MUST aceptar rol `Integracion` en `GET /api/programas/presupuesto`, `GET /api/programas/{id}/presupuesto?periodo={AAAA-N}` y `GET /api/programas/universidades/{id}`. El presupuesto con `periodo` MUST devolver `cifras` y `aportesPorDonante` en la raíz filtrados al periodo y moneda `USD`.

#### Scenario: Consulta M2M de presupuesto por periodo y convenio
- **GIVEN** un programa con aportes y reservas en un periodo y una universidad aliada
- **WHEN** Desembolsos consulta con JWT `Integracion`
- **THEN** el presupuesto devuelve `cifras` y `aportesPorDonante` del periodo y la universidad devuelve `disponible` y `datosBancarios` enmascarados

### Requirement: Configuración académica por programa y universidad para Área 5
`Ascenso.Programas` MUST exponer `GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica` protegido con rol `Integracion`, devolviendo escala, condiciones, coordinador, vigencia de convenio, intercambio de datos, renovación y duración máxima de pausa.

#### Scenario: Consulta de configuración académica válida o no elegible
- **GIVEN** un programa configurado y una universidad aliada elegible
- **WHEN** Gestión de Becas invoca el endpoint con JWT `Integracion`
- **THEN** responde `200` con los campos del contrato y `404` si falta el programa, la configuración o la elegibilidad

### Requirement: Aceptación del emisor público de Keycloak en despliegue contenedorizado

Cuando se configure el emisor público de Keycloak, Programas MUST aceptar tokens cuyo `iss` sea ese
emisor además del emisor interno del realm, manteniendo la validación de firma, audiencia y
vencimiento, y MUST rechazar cualquier otro emisor. (RF-37)

#### Scenario: Token del navegador con emisor público

- **GIVEN** Programas en Compose con `PROGRAMAS_KEYCLOAK_ISSUER=http://localhost:8080/realms/ascenso`
- **WHEN** el portal envía un token de un usuario emitido por ese emisor público
- **THEN** Programas valida el token y responde según el rol y los claims del usuario

#### Scenario: Token de servicio con emisor interno

- **GIVEN** el mismo Programas con el emisor público configurado
- **WHEN** Evaluación o Gestión de Becas envía un token `client_credentials` emitido con el emisor
  interno del realm
- **THEN** Programas acepta el token autenticado para la consulta o el evento de integración

#### Scenario: Token de otro emisor

- **WHEN** llega un token firmado por un emisor distinto al público y al interno configurados
- **THEN** Programas responde `401` y no procesa la operación

#### Scenario: Sin emisor público configurado

- **GIVEN** Programas sin `PROGRAMAS_KEYCLOAK_ISSUER`
- **WHEN** se valida un token
- **THEN** solo se acepta el emisor interno del realm, como antes del cambio
