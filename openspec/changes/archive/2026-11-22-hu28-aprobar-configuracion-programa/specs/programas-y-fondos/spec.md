## ADDED Requirements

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
