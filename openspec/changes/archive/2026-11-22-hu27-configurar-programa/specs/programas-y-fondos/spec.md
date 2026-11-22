## ADDED Requirements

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
