# evaluacion Specification

## Purpose
Evaluación de postulaciones del Área 2 (Evaluación y Comité): comité evaluador, rúbrica, asignación, evaluación, consolidación y ranking, casos límite y lista de espera (RF-06 a RF-10; HU-14 a HU-25). Modelo de dominio en `docs/ddd/area-2/`.

## Requirements

### Requirement: Conformación del comité evaluador
El sistema MUST permitir al Coordinador responsable conformar un comité evaluador por programa con miembros internos o externos registrados como usuarios, MUST registrar una jefatura del comité y MUST advertir cuando el comité tiene menos de dos miembros activos. (RF-06, HU-14)

Los miembros agregados MUST quedar activos y MUST recibir la notificación de su incorporación al comité del programa.

#### Scenario: CA-14.1 Conformación
- **GIVEN** un programa sin comité
- **WHEN** el Coordinador agrega un miembro interno y uno externo
- **THEN** el comité queda con dos miembros activos
- **AND** ambos reciben notificación de su incorporación
- **AND** se registra MiembroAgregadoAlComite por cada uno

#### Scenario: Agregar varios miembros a la vez
- **GIVEN** un comité con un miembro activo
- **WHEN** el Coordinador selecciona tres usuarios con rol de Miembro del comité evaluador y elige Agregar
- **THEN** los tres quedan como miembros activos del comité y cada uno recibe su notificación

### Requirement: Consulta de los miembros del comité
Al abrir el comité de un programa, el sistema MUST mostrar, por cada miembro, su nombre, su tipo (interno o externo), si está activo o inactivo y si es la jefatura. (HU-14 paso 2)

#### Scenario: Ver el comité
- **GIVEN** un comité con un miembro interno activo que es la jefatura y un miembro externo inactivo
- **WHEN** el Coordinador abre el Comité evaluador del programa
- **THEN** ve ambos miembros con su nombre, su tipo, su condición de activo o inactivo, y cuál es la jefatura

### Requirement: Un comité por programa sin miembros duplicados
Un programa MUST tener un único comité, y una misma persona MAY integrar comités de distintos programas. Agregar a una persona que ya es miembro activo del comité MUST NOT duplicarla; agregar a un miembro inactivo MUST reactivarlo conservando su historial. (HU-14 FA-5, RD-37)

#### Scenario: FA-5 Miembro en varios comités
- **GIVEN** una persona que es miembro activo del comité del programa A
- **WHEN** el Coordinador del programa B la agrega a su comité
- **THEN** queda como miembro activo de ambos comités

#### Scenario: Miembro ya activo
- **GIVEN** un comité donde una persona ya es miembro activo
- **WHEN** el Coordinador intenta agregarla de nuevo
- **THEN** el comité no la duplica y no se registra un nuevo MiembroAgregadoAlComite

#### Scenario: Reincorporar a un miembro inactivo (RD-37)
- **GIVEN** un comité donde una persona figura como miembro inactivo
- **WHEN** el Coordinador la agrega de nuevo
- **THEN** vuelve a quedar como miembro activo, conservando su historial, sin duplicarse
- **AND** se registra MiembroAgregadoAlComite y recibe la notificación de su incorporación

### Requirement: Advertencia de mínimo de miembros activos
Al guardar cambios en el comité, si quedan menos de dos miembros activos, el sistema MUST guardar los cambios y MUST mostrar la advertencia "El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones". La advertencia MUST NOT impedir la operación. (RN-07, HU-14 FA-1)

#### Scenario: CA-14.2 Advertencia de mínimo
- **GIVEN** un comité con un solo miembro activo
- **WHEN** el Coordinador guarda
- **THEN** los cambios quedan guardados
- **AND** se muestra la advertencia "El comité necesita al menos dos miembros activos para cumplir el mínimo de evaluaciones"

#### Scenario: Sin advertencia con dos o más activos
- **GIVEN** un comité con dos miembros activos
- **WHEN** el Coordinador guarda
- **THEN** no se muestra la advertencia de mínimo

#### Scenario: Advertencia tras desactivar
- **GIVEN** un comité con dos miembros activos
- **WHEN** el Coordinador desactiva a uno de ellos
- **THEN** se muestra la advertencia de mínimo

### Requirement: Solo usuarios con rol de Miembro del comité evaluador
La búsqueda para agregar miembros MUST ofrecer solo los usuarios con el rol de Miembro del comité evaluador. El sistema MUST rechazar en el servidor la incorporación de una persona sin ese rol, aunque la solicitud llegue directamente a la API. (HU-14 FA-2)

#### Scenario: FA-2 Persona sin rol de evaluador
- **GIVEN** una persona registrada sin el rol de Miembro del comité evaluador
- **WHEN** el Coordinador la busca para agregarla
- **THEN** no aparece en los resultados
- **AND** el sistema indica que debe darse de alta primero como Miembro del comité evaluador (Área 7)

#### Scenario: Llamada directa con una persona sin rol
- **GIVEN** una persona sin el rol de Miembro del comité evaluador
- **WHEN** se envía directamente a la API la solicitud de agregarla al comité
- **THEN** el servidor la rechaza y el comité no cambia

### Requirement: Una sola jefatura del comité
El comité MUST tener como máximo una jefatura a la vez, y la jefatura MUST ser un miembro activo del comité. Una nueva designación MUST reemplazar a la anterior y MUST registrar JefaturaDelComiteDesignada con la jefatura anterior, si la había. (HU-14 paso 6, FA-4)

#### Scenario: Designar la jefatura
- **GIVEN** un comité con dos miembros activos y sin jefatura
- **WHEN** el Coordinador designa a uno de ellos como jefatura
- **THEN** ese miembro queda como jefatura del comité
- **AND** se registra JefaturaDelComiteDesignada

#### Scenario: CA-14.3 Una jefatura
- **GIVEN** un comité con jefatura asignada
- **WHEN** se designa a otro miembro
- **THEN** solo el nuevo queda como jefatura

#### Scenario: Jefatura que no es miembro activo
- **GIVEN** una persona inactiva en el comité, o que no es miembro del comité
- **WHEN** el Coordinador intenta designarla como jefatura
- **THEN** el sistema rechaza la designación y la jefatura no cambia

### Requirement: Desactivación de un miembro del comité
El Coordinador MUST poder desactivar a un miembro del comité. El miembro desactivado MUST conservarse en el comité como inactivo, con su historial; el sistema MUST registrar MiembroDesactivadoDelComite y MUST notificar al miembro su retiro del comité. Si el miembro desactivado era la jefatura, el comité MUST quedar sin jefatura. (HU-14 FA-3, RD-38)

#### Scenario: Desactivar a la jefatura
- **GIVEN** un comité cuya jefatura es un miembro activo
- **WHEN** el Coordinador desactiva a ese miembro
- **THEN** el comité queda sin jefatura y el miembro queda inactivo

### Requirement: Anulación de evaluaciones al desactivar un miembro
Al desactivar a un miembro, el sistema MUST cambiar a Anuladas sus evaluaciones Asignadas o En borrador del programa del comité, MUST conservar sin cambios sus evaluaciones Enviadas y MUST alertar al Coordinador que esas postulaciones necesitan reasignación (HU-16). La alerta MUST dejar de mostrarse cuando la postulación vuelve a tener su mínimo de evaluaciones válidas. (HU-14 FA-3, CA-14.4, RD-39, RD-54)

#### Scenario: CA-14.4 Desactivación
- **GIVEN** un miembro con una evaluación Asignada y otra Enviada
- **WHEN** se le desactiva
- **THEN** la Asignada pasa a Anulada y la Enviada se conserva
- **AND** el Coordinador recibe la alerta de que esa postulación necesita reasignación
- **AND** se registra MiembroDesactivadoDelComite y el miembro recibe la notificación de su retiro

#### Scenario: Evaluación En borrador
- **GIVEN** un miembro con una evaluación En borrador
- **WHEN** se le desactiva
- **THEN** esa evaluación pasa a Anulada

#### Scenario: Desactivación solo afecta al programa del comité
- **GIVEN** una persona miembro de los comités de los programas A y B, con evaluaciones Asignadas en ambos
- **WHEN** el Coordinador del programa A la desactiva de su comité
- **THEN** solo se anulan sus evaluaciones del programa A y sigue activa en el comité del programa B

#### Scenario: Alerta resuelta por reasignación (RD-54)
- **GIVEN** una postulación con una evaluación Anulada por desactivación del miembro y otra válida
- **WHEN** el Coordinador le asigna un evaluador sustituto
- **THEN** la postulación deja de aparecer en la alerta de reasignación

### Requirement: Acceso restringido al Coordinador responsable
Solo el Coordinador responsable del programa, con sesión iniciada con verificación en dos pasos, MUST poder consultar y modificar el comité evaluador de ese programa. El servidor MUST verificar esta condición en cada operación a partir del token de la sesión, y MUST negar el acceso en cualquier otro caso sin modificar el comité. (HU-14 precondiciones, CA-14.5)

#### Scenario: CA-14.5 Alcance
- **GIVEN** un Coordinador que no es responsable del programa
- **WHEN** intenta modificar su comité
- **THEN** se le niega el acceso y el comité no cambia

#### Scenario: Sesión sin verificación en dos pasos
- **GIVEN** un Coordinador responsable del programa con una sesión iniciada sin verificación en dos pasos
- **WHEN** intenta agregar un miembro al comité
- **THEN** se le niega el acceso

### Requirement: Bitácora de los cambios del comité
Cada cambio en el comité MUST quedar en la bitácora, con el actor, el programa, el miembro afectado, la fecha y la hora, mediante los registros MiembroAgregadoAlComite, MiembroDesactivadoDelComite y JefaturaDelComiteDesignada. El registro MUST guardarse junto con el cambio: si no puede registrarse, el cambio MUST NOT confirmarse. Los registros MUST NOT poder editarse ni eliminarse. (RN-03, RF-35, HU-14 Bitácora)

#### Scenario: Registro en bitácora de una incorporación
- **GIVEN** un Coordinador responsable del programa
- **WHEN** agrega un miembro al comité
- **THEN** la bitácora contiene MiembroAgregadoAlComite con el Coordinador, el programa, el miembro, la fecha y la hora

#### Scenario: Falla al registrar en bitácora
- **GIVEN** un Coordinador que designa una jefatura
- **WHEN** el registro en la bitácora no puede guardarse
- **THEN** la jefatura no cambia y la operación informa el error

#### Scenario: Registro no editable
- **GIVEN** un registro MiembroAgregadoAlComite en la bitácora
- **WHEN** alguien intenta modificarlo o eliminarlo
- **THEN** el sistema lo rechaza y el registro se conserva sin cambios

### Requirement: Notificación al miembro del comité
El miembro MUST ser notificado de su incorporación y de su retiro del comité del programa. La notificación MUST enviarse solo si el cambio quedó guardado, y una falla al enviarla MUST NOT revertir el cambio. (HU-14 Notificación, RF-31)

#### Scenario: Cambio rechazado no deja rastro
- **GIVEN** una designación de jefatura que el sistema rechaza
- **WHEN** termina la operación
- **THEN** no se registra JefaturaDelComiteDesignada ni se envía notificación

#### Scenario: Falla de la notificación
- **GIVEN** un Coordinador que agrega un miembro al comité
- **WHEN** el envío de la notificación falla
- **THEN** el miembro queda agregado y la notificación se reintenta

### Requirement: Guardar la rúbrica del ciclo como Vigente
El Coordinador responsable MUST poder definir la rúbrica de un ciclo de postulación de su programa: uno o más criterios con nombre, descripción para el evaluador, peso en porcentaje y rango de puntuación (mínimo y máximo); el umbral de discrepancia; y, si el programa lo usa, el puntaje mínimo de aprobación. Al guardar una rúbrica válida en Borrador, el sistema MUST dejarla Vigente y MUST registrar RubricaGuardada. (RF-07, HU-15 pasos 3 a 7, RD-08)

#### Scenario: CA-15.1 Rúbrica válida
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda tres criterios con pesos 40, 40 y 20 y rango 0–10, umbral 20 y sin puntaje mínimo
- **THEN** la rúbrica queda Vigente con esos criterios
- **AND** se registra RubricaGuardada

#### Scenario: Rúbrica con puntaje mínimo de aprobación
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda criterios válidos con umbral 15 y puntaje mínimo de aprobación 60
- **THEN** la rúbrica queda Vigente con umbral 15 y puntaje mínimo 60

#### Scenario: Rúbrica nueva al abrir el ciclo
- **GIVEN** un ciclo de postulación del programa para el que nunca se guardó una rúbrica
- **WHEN** el Coordinador abre la Rúbrica de evaluación del ciclo
- **THEN** ve la rúbrica en Borrador, sin criterios

### Requirement: Los pesos suman exactamente 100
El sistema MUST NOT dejar Vigente una rúbrica cuyos pesos no sumen exactamente 100, sin tolerancia. En ese caso MUST informar "La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%" y la rúbrica MUST conservar su estado y su contenido anteriores. (RN-06a, HU-15 FA-1)

#### Scenario: CA-15.2 Suma distinta de 100
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda criterios con pesos 40, 40 y 15
- **THEN** la rúbrica no queda Vigente y sigue en Borrador
- **AND** se informa "La suma de los pesos debe ser exactamente 100%. Suma actual: 95%"

#### Scenario: Rúbrica sin criterios
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda sin ningún criterio
- **THEN** la rúbrica no queda Vigente y se informa "Suma actual: 0%"

### Requirement: Peso y rango válidos en cada criterio
Cada criterio MUST tener un peso mayor que cero y un rango cuyo mínimo sea mayor o igual que cero y cuyo máximo sea mayor que el mínimo. Si algún criterio no cumple, el sistema MUST rechazar el guardado indicando el criterio afectado, y la rúbrica MUST NOT cambiar. (HU-15 paso 6, FA-2)

#### Scenario: CA-15.3 Rango inválido
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda un criterio "Ensayo" con rango 10–5
- **THEN** el guardado se rechaza indicando el criterio "Ensayo" y la rúbrica sigue en Borrador

#### Scenario: Rango con máximo igual al mínimo
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda un criterio con rango 5–5
- **THEN** el guardado se rechaza indicando ese criterio

#### Scenario: Valores negativos
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda un criterio con rango −1–10
- **THEN** el guardado se rechaza indicando ese criterio

#### Scenario: Peso cero
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda un criterio con peso 0, aunque el resto sume 100
- **THEN** el guardado se rechaza indicando ese criterio

### Requirement: Umbral y puntaje mínimo entre 0 y 100
El umbral de discrepancia MUST estar entre 0 y 100, ambos incluidos, en puntos sobre 100. El puntaje mínimo de aprobación es opcional y, si se indica, MUST estar entre 0 y 100. Si alguno está fuera de ese intervalo, el sistema MUST rechazar el guardado sin cambiar la rúbrica. (HU-15 pasos 4 y 6, RD-08)

#### Scenario: Umbral fuera de rango
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda criterios válidos con umbral 101
- **THEN** el guardado se rechaza indicando el umbral

#### Scenario: Puntaje mínimo fuera de rango
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda criterios válidos con puntaje mínimo de aprobación −5
- **THEN** el guardado se rechaza indicando el puntaje mínimo

### Requirement: Nombres de criterio únicos y valores con dos decimales
Cada criterio MUST tener nombre y descripción, y el nombre MUST ser único dentro de la rúbrica, sin distinguir mayúsculas ni espacios en los extremos (RD-42). Pesos, límites del rango, umbral y puntaje mínimo MUST admitir hasta 2 decimales, y los valores con más decimales MUST rechazarse (RD-43).

#### Scenario: Criterio repetido
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda dos criterios llamados "Ensayo" y " ensayo "
- **THEN** el guardado se rechaza indicando el nombre repetido

#### Scenario: Pesos con decimales
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda tres criterios con pesos 33,33, 33,33 y 33,34
- **THEN** la rúbrica queda Vigente

#### Scenario: Más de dos decimales
- **GIVEN** la rúbrica de un ciclo en Borrador
- **WHEN** el Coordinador guarda un criterio con peso 33,333
- **THEN** el guardado se rechaza indicando ese criterio

### Requirement: Modificar la rúbrica Vigente antes de la primera asignación
Mientras la rúbrica esté Vigente, el Coordinador MUST poder modificar sus criterios, pesos, rangos, umbral y puntaje mínimo. El sistema MUST repetir todas las validaciones y, si hay cambios, MUST registrar RubricaModificada y la rúbrica MUST seguir Vigente. (HU-15 FA-3)

#### Scenario: Modificación válida
- **GIVEN** una rúbrica Vigente con pesos 40, 40 y 20
- **WHEN** el Coordinador cambia los pesos a 50, 30 y 20 y guarda
- **THEN** la rúbrica sigue Vigente con los nuevos pesos
- **AND** se registra RubricaModificada

#### Scenario: Modificación inválida conserva la versión Vigente (RD-40)
- **GIVEN** una rúbrica Vigente con pesos 40, 40 y 20
- **WHEN** el Coordinador cambia los pesos a 40, 40 y 15 y guarda
- **THEN** se informa "Suma actual: 95%"
- **AND** la rúbrica sigue Vigente con los pesos 40, 40 y 20, sin volver a Borrador

#### Scenario: Guardar sin cambios (RD-44)
- **GIVEN** una rúbrica Vigente
- **WHEN** el Coordinador la guarda sin cambiar nada
- **THEN** la rúbrica sigue Vigente y no se registra RubricaModificada

### Requirement: La primera asignación congela la rúbrica
Cuando se registra la primera asignación de evaluadores del ciclo, el sistema MUST cambiar la rúbrica de Vigente a Congelada y MUST registrar RubricaCongelada una sola vez. El sistema MUST NOT registrar la primera asignación si la rúbrica no está Vigente. La primera asignación MUST además fijar la fecha límite de revisión y abrir el periodo de revisión del ciclo. (RD-06, HU-15 paso 8, HU-16 paso 8, RD-41, RD-47)

#### Scenario: CA-15.4 Congelamiento
- **GIVEN** una rúbrica Vigente
- **WHEN** se registra la primera asignación de evaluadores del ciclo
- **THEN** la rúbrica queda Congelada
- **AND** se registra RubricaCongelada

#### Scenario: CA-16.5 Congela la rúbrica
- **GIVEN** una rúbrica Vigente y ninguna asignación en el ciclo
- **WHEN** el Coordinador registra la primera asignación con una fecha límite de revisión futura
- **THEN** la rúbrica queda Congelada
- **AND** el periodo de revisión queda abierto con esa fecha límite

#### Scenario: Asignaciones posteriores
- **GIVEN** una rúbrica Congelada por la primera asignación
- **WHEN** se registra otra asignación de evaluadores del ciclo
- **THEN** la rúbrica sigue Congelada y no se registra otro RubricaCongelada

#### Scenario: Asignar sin rúbrica Vigente (RD-41)
- **GIVEN** una rúbrica en Borrador
- **WHEN** se intenta registrar la primera asignación de evaluadores del ciclo
- **THEN** se rechaza informando que el ciclo necesita una rúbrica Vigente
- **AND** la rúbrica sigue en Borrador

### Requirement: Rúbrica Congelada inmutable
El sistema MUST rechazar cualquier intento de agregar, quitar o cambiar criterios, pesos, rangos, umbral o puntaje mínimo de una rúbrica Congelada, MUST informar "La rúbrica está congelada porque la evaluación del ciclo ya comenzó" y la rúbrica MUST NOT cambiar. (RN-06b, HU-15 FA-4)

#### Scenario: CA-15.5 Inmutable congelada
- **GIVEN** una rúbrica Congelada
- **WHEN** el Coordinador intenta cambiar un peso
- **THEN** se rechaza con "La rúbrica está congelada porque la evaluación del ciclo ya comenzó"
- **AND** la rúbrica no cambia y no se registra RubricaModificada

#### Scenario: Agregar un criterio a una rúbrica Congelada
- **GIVEN** una rúbrica Congelada
- **WHEN** el Coordinador intenta agregar un criterio
- **THEN** se rechaza y la rúbrica no cambia

### Requirement: Copia de la rúbrica del ciclo anterior
Al abrir la rúbrica de un ciclo en Borrador, el sistema MUST ofrecer como punto de partida la rúbrica Vigente o Congelada del ciclo más reciente del mismo programa, si existe: criterios, pesos, rangos, umbral y puntaje mínimo. La copia MUST NOT cambiar ninguna rúbrica hasta que el Coordinador guarde. (HU-15 paso 2, Nota, RD-45)

#### Scenario: Ofrecer la rúbrica del ciclo anterior
- **GIVEN** un programa cuyo ciclo anterior tiene una rúbrica Congelada con tres criterios, umbral 20 y puntaje mínimo 60
- **WHEN** el Coordinador abre la rúbrica del ciclo actual, en Borrador, y pide la rúbrica del ciclo anterior
- **THEN** recibe esos tres criterios con sus pesos y rangos, el umbral 20 y el puntaje mínimo 60
- **AND** la rúbrica del ciclo actual sigue en Borrador sin criterios

#### Scenario: El ciclo anterior no se altera
- **GIVEN** una rúbrica del ciclo actual guardada a partir de la copia del ciclo anterior y luego modificada
- **WHEN** se consulta la rúbrica del ciclo anterior
- **THEN** conserva sus criterios, pesos y rangos originales

#### Scenario: Programa sin rúbrica anterior
- **GIVEN** un programa sin ciclos anteriores con rúbrica Vigente o Congelada
- **WHEN** el Coordinador abre la rúbrica del ciclo actual
- **THEN** no se le ofrece ninguna rúbrica para copiar

### Requirement: Acceso a la rúbrica restringido al Coordinador responsable
Solo el Coordinador responsable del programa, con sesión iniciada con verificación en dos pasos, MUST poder consultar y modificar la rúbrica de un ciclo del programa. El servidor MUST verificarlo en cada operación a partir del token, y MUST negar el acceso a cualquier otro usuario sin cambiar la rúbrica. (HU-15 precondiciones, CA-15.6, RF-37)

#### Scenario: CA-15.6 Finanzas no edita
- **GIVEN** un usuario con rol de Administrador financiero
- **WHEN** intenta modificar una rúbrica
- **THEN** se le niega el acceso y la rúbrica no cambia

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador que no es responsable del programa
- **WHEN** intenta modificar la rúbrica de un ciclo de ese programa
- **THEN** se le niega el acceso y la rúbrica no cambia

#### Scenario: Sesión sin verificación en dos pasos
- **GIVEN** un Coordinador responsable del programa con sesión sin verificación en dos pasos
- **WHEN** intenta guardar la rúbrica
- **THEN** se le niega el acceso

### Requirement: La rúbrica pertenece a un ciclo existente del programa
El sistema MUST aceptar la rúbrica solo para un ciclo de postulación existente (HU-03) que pertenezca al programa indicado. Si el ciclo no existe o es de otro programa, MUST responder que el ciclo no se encontró, sin revelar datos de otros programas ni cambiar ninguna rúbrica. (HU-15 precondiciones, RD-46)

#### Scenario: Ciclo inexistente
- **GIVEN** un identificador de ciclo que no corresponde a ningún ciclo de postulación
- **WHEN** el Coordinador intenta guardar su rúbrica
- **THEN** se informa que el ciclo no se encontró y no se guarda nada

#### Scenario: Ciclo de otro programa (RD-46)
- **GIVEN** un Coordinador responsable del programa A y un ciclo que pertenece al programa B
- **WHEN** intenta abrir o guardar la rúbrica de ese ciclo indicando el programa A
- **THEN** se informa que el ciclo no se encontró y la rúbrica del programa B no cambia

### Requirement: Bitácora de los cambios de la rúbrica
Los registros RubricaGuardada, RubricaModificada y RubricaCongelada MUST quedar en la bitácora con el actor, el programa, el ciclo, el contenido de la rúbrica, la fecha y la hora. El registro MUST guardarse junto con el cambio: si no puede registrarse, el cambio MUST NOT confirmarse. Un guardado rechazado MUST NOT dejar registro. (RN-03, RF-35, HU-15 Bitácora)

#### Scenario: Registro de una rúbrica guardada
- **GIVEN** un Coordinador responsable del programa
- **WHEN** guarda una rúbrica válida
- **THEN** la bitácora contiene RubricaGuardada con el Coordinador, el programa, el ciclo, los criterios con sus pesos y rangos, el umbral, el puntaje mínimo, la fecha y la hora

#### Scenario: Guardado rechazado no deja rastro
- **GIVEN** una rúbrica con pesos que suman 95
- **WHEN** el Coordinador intenta guardarla
- **THEN** no se registra RubricaGuardada ni RubricaModificada

### Requirement: Asignar evaluadores a las postulaciones En evaluación
El Coordinador responsable MUST poder asignar una o varias postulaciones En evaluación de un ciclo de su programa a miembros del comité. Por cada par postulación–evaluador, el sistema MUST crear una evaluación Asignada, MUST registrar EvaluadorAsignado y MUST notificar al evaluador la postulación asignada y la fecha límite de revisión. (RF-06, HU-16 pasos 4, 7 y 9)

#### Scenario: CA-16.1 Asignación válida
- **GIVEN** una postulación En evaluación sin evaluaciones y un comité con dos miembros activos sin conflicto
- **WHEN** el Coordinador asigna la postulación a esos dos miembros
- **THEN** se crean dos evaluaciones Asignadas, una por cada evaluador
- **AND** se registra EvaluadorAsignado por cada una
- **AND** ambos evaluadores son notificados con la postulación y la fecha límite de revisión

#### Scenario: Varias postulaciones a la vez
- **GIVEN** dos postulaciones En evaluación del ciclo
- **WHEN** el Coordinador asigna ambas a los mismos dos evaluadores
- **THEN** cada postulación queda con dos evaluaciones Asignadas

### Requirement: Mínimo de dos evaluaciones válidas por postulación
Cada postulación asignada MUST quedar con al menos dos evaluaciones válidas, contando las que ya tenía y sin contar las Anuladas. Si quedaría con una sola y no hay excepción autorizada, el sistema MUST NOT asignar y MUST informar "Debe justificar la excepción de evaluador único". Seleccionar una postulación sin elegir ningún evaluador MUST rechazarse. (RN-07, RD-07, HU-16 paso 6)

#### Scenario: CA-16.2 Mínimo de dos
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador selecciona un solo evaluador, sin justificación, y confirma
- **THEN** no se asigna
- **AND** se informa "Debe justificar la excepción de evaluador único"

#### Scenario: Completar el mínimo con una evaluación existente
- **GIVEN** una postulación con una evaluación Asignada y una Anulada
- **WHEN** el Coordinador le asigna un evaluador más
- **THEN** la postulación queda con dos evaluaciones válidas, sin pedir justificación

#### Scenario: Postulación sin evaluadores elegidos
- **GIVEN** una postulación seleccionada para asignar
- **WHEN** el Coordinador confirma sin elegir ningún evaluador para ella
- **THEN** no se asigna y se informa que debe elegir al menos un evaluador

### Requirement: Excepción de evaluador único justificada
Si una postulación quedaría con una sola evaluación válida, el Coordinador MUST poder autorizar la excepción de evaluador único con una justificación no vacía. El sistema MUST asignar, MUST registrar ExcepcionDeEvaluadorUnicoAutorizada con la justificación y, desde entonces, el mínimo de esa postulación en el ciclo MUST ser uno. Una justificación vacía o de solo espacios MUST rechazarse. (RN-07, RN-03, HU-16 FA-1, FA-2, RD-53)

#### Scenario: CA-16.3 Excepción justificada
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador selecciona un evaluador con la justificación "Comité reducido por licencia de un miembro" y confirma
- **THEN** se crea una evaluación Asignada
- **AND** la bitácora registra ExcepcionDeEvaluadorUnicoAutorizada con esa justificación

#### Scenario: FA-2 Justificación vacía
- **GIVEN** una postulación que quedaría con una sola evaluación
- **WHEN** el Coordinador confirma con la justificación "   "
- **THEN** no se asigna y se informa "Debe justificar la excepción de evaluador único"

#### Scenario: Excepción ya autorizada
- **GIVEN** una postulación con la excepción de evaluador único autorizada, cuya única evaluación fue Anulada
- **WHEN** el Coordinador le asigna un evaluador sustituto sin justificación
- **THEN** se asigna y no se registra otra ExcepcionDeEvaluadorUnicoAutorizada

#### Scenario: Justificación innecesaria
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador le asigna dos evaluadores y escribe además una justificación
- **THEN** se asigna sin registrar ExcepcionDeEvaluadorUnicoAutorizada

### Requirement: Solo evaluadores activos y sin conflicto
Para cada postulación, el sistema MUST ofrecer solo miembros activos del comité del programa sin conflicto declarado con el postulante en el mismo ciclo. Si se envía a la API un evaluador que no es miembro activo o que tiene conflicto, el servidor MUST rechazar la asignación. (RN-02, HU-16 paso 5, RD-51, RD-52)

#### Scenario: CA-16.4 Conflicto excluido
- **GIVEN** un miembro activo que declaró conflicto con el postulante en otra postulación del mismo ciclo
- **WHEN** el Coordinador consulta los evaluadores disponibles para una postulación de ese postulante
- **THEN** ese miembro no aparece como opción

#### Scenario: Miembro inactivo excluido
- **GIVEN** un miembro inactivo del comité
- **WHEN** el Coordinador consulta los evaluadores disponibles
- **THEN** ese miembro no aparece como opción

#### Scenario: Evaluador con conflicto enviado a la API
- **GIVEN** un miembro con conflicto declarado con el postulante en el ciclo
- **WHEN** se envía directamente a la API la asignación de esa postulación a ese miembro
- **THEN** el servidor la rechaza indicando el evaluador no disponible y no se crea ninguna evaluación

#### Scenario: Conflicto de otro ciclo
- **GIVEN** un miembro que declaró conflicto con el postulante en un ciclo anterior
- **WHEN** el Coordinador consulta los evaluadores disponibles en el ciclo actual
- **THEN** ese miembro aparece como opción

### Requirement: Un evaluador no se repite en la misma postulación
Un evaluador MUST NOT tener dos evaluaciones de la misma postulación, aunque la anterior esté Anulada. El sistema MUST NOT ofrecerlo de nuevo y, si se elige repetido o ya asignado, MUST omitirlo antes de validar el mínimo. (HU-16 FA-6, RD-50)

#### Scenario: FA-6 Evaluador duplicado en la selección
- **GIVEN** una postulación sin evaluaciones
- **WHEN** el Coordinador elige al mismo evaluador dos veces y a otro evaluador
- **THEN** se crean dos evaluaciones, una por evaluador

#### Scenario: Evaluador ya asignado
- **GIVEN** una postulación con una evaluación Asignada al evaluador A
- **WHEN** el Coordinador elige al evaluador A otra vez, sin otro evaluador
- **THEN** A se omite, no se crea ninguna evaluación y la postulación sigue con una válida

#### Scenario: Evaluador con evaluación Anulada
- **GIVEN** un miembro activo cuya evaluación de una postulación fue Anulada
- **WHEN** el Coordinador consulta los evaluadores disponibles para esa postulación
- **THEN** ese miembro no aparece como opción

### Requirement: Sin evaluadores disponibles
Si para una postulación todos los miembros activos tienen conflicto o ya fueron asignados, el sistema MUST informar que debe incorporar un miembro al comité (HU-14) o autorizar la excepción de evaluador único. (HU-16 FA-4)

#### Scenario: FA-4 Sin evaluadores disponibles
- **GIVEN** un comité cuyos miembros activos tienen conflicto con el postulante o ya están asignados a la postulación
- **WHEN** el Coordinador consulta los evaluadores disponibles para esa postulación
- **THEN** la lista está vacía
- **AND** se informa que debe incorporar un miembro al comité o autorizar la excepción de evaluador único

### Requirement: Asignación atómica de postulaciones del ciclo
El sistema MUST asignar solo postulaciones del ciclo indicado que estén En evaluación. Si alguna postulación del lote no lo está o no cumple las reglas de asignación, MUST NOT asignar ninguna del lote y MUST informar cuál falló y por qué. (HU-16 paso 4, RD-48, RD-49)

#### Scenario: Una postulación del lote falla
- **GIVEN** dos postulaciones seleccionadas, una con dos evaluadores y otra con uno solo y sin justificación
- **WHEN** el Coordinador confirma
- **THEN** no se crea ninguna evaluación
- **AND** se informa que la segunda postulación necesita la justificación de la excepción

#### Scenario: Postulación que no está En evaluación
- **GIVEN** una postulación que no está En evaluación en el ciclo, o que es de otro ciclo
- **WHEN** se intenta asignarla
- **THEN** se rechaza y no se crea ninguna evaluación

### Requirement: Fecha límite de revisión en la primera asignación
En la primera asignación del ciclo, el Coordinador MUST fijar la fecha límite de revisión, que MUST ser posterior al momento de asignar. La primera asignación MUST abrir el periodo de revisión con esa fecha. Las asignaciones posteriores MUST NOT pedirla ni cambiarla. (HU-16 paso 2, RD-47)

#### Scenario: Primera asignación sin fecha límite
- **GIVEN** un ciclo sin asignaciones y con rúbrica Vigente
- **WHEN** el Coordinador asigna sin indicar la fecha límite de revisión
- **THEN** no se asigna y se informa que debe indicar la fecha límite de revisión

#### Scenario: Fecha límite pasada
- **GIVEN** un ciclo sin asignaciones
- **WHEN** el Coordinador indica una fecha límite anterior al momento actual
- **THEN** no se asigna y se informa que la fecha límite debe ser futura

#### Scenario: Asignación posterior conserva la fecha
- **GIVEN** un ciclo cuya primera asignación fijó la fecha límite
- **WHEN** el Coordinador asigna otra postulación indicando otra fecha
- **THEN** se asigna y la fecha límite de revisión no cambia

### Requirement: No se asigna con la revisión cerrada
El sistema MUST NOT asignar evaluadores mediante HU-16 si el periodo de revisión del ciclo está cerrado, y MUST informar que la revisión del ciclo ya se cerró. La única excepción MUST ser la asignación de una evaluación adicional solicitada conforme a HU-22, sin reabrir el periodo ni alterar su fecha límite. (HU-16 precondiciones, RD-55; HU-22, RD-91)

#### Scenario: Periodo de revisión cerrado
- **GIVEN** un ciclo con el periodo de revisión cerrado
- **WHEN** el Coordinador intenta asignar una postulación mediante HU-16
- **THEN** no se asigna y se informa que la revisión del ciclo está cerrada

#### Scenario: RD-91 Excepción de evaluación adicional
- **GIVEN** un ciclo con revisión Cerrada, ranking Preliminar y una postulación En discrepancia
- **WHEN** el Coordinador solicita una adicional válida conforme a HU-22
- **THEN** se crea la evaluación Asignada con su fecha límite propia
- **AND** el periodo sigue Cerrado y la fecha límite de revisión no cambia

### Requirement: Bandeja de asignación del ciclo
Al abrir la asignación de evaluadores del ciclo, el sistema MUST mostrar el estado de la rúbrica, si es la primera asignación, la fecha límite si ya existe y cada postulación En evaluación con sus evaluaciones válidas y Anuladas, su mínimo y si Requiere reasignación. (HU-16 pasos 1 a 3, FA-3)

#### Scenario: Ver la bandeja
- **GIVEN** un ciclo con dos postulaciones En evaluación, una con dos evaluaciones Asignadas y otra sin evaluaciones
- **WHEN** el Coordinador abre la asignación de evaluadores del ciclo
- **THEN** ve ambas postulaciones con 2 y 0 evaluaciones válidas
- **AND** ve que el ciclo ya tiene fecha límite de revisión

### Requirement: Postulación que requiere reasignación
Una postulación MUST marcarse "Requiere reasignación" cuando tiene al menos una evaluación Anulada y sus evaluaciones válidas son menos que su mínimo: dos, o uno con excepción. La marca MUST desaparecer cuando se le asigna un sustituto que completa el mínimo. (HU-16 FA-3, CA-16.6, RD-54)

#### Scenario: CA-16.6 Reasignación
- **GIVEN** una postulación con una evaluación Anulada por conflicto y una válida
- **WHEN** el Coordinador consulta la bandeja
- **THEN** la postulación aparece como "Requiere reasignación"

#### Scenario: Sustituto asignado
- **GIVEN** una postulación que Requiere reasignación, con una evaluación Anulada y una válida
- **WHEN** el Coordinador le asigna un evaluador sustituto
- **THEN** la postulación queda con dos evaluaciones válidas y deja de Requerir reasignación

#### Scenario: Anulada con el mínimo cubierto
- **GIVEN** una postulación con una evaluación Anulada y dos válidas
- **WHEN** el Coordinador consulta la bandeja
- **THEN** la postulación no aparece como "Requiere reasignación"

### Requirement: Acceso a la asignación restringido al Coordinador responsable
Solo el Coordinador responsable del programa, con sesión iniciada con verificación en dos pasos, MUST poder consultar la bandeja y asignar evaluadores en los ciclos del programa. El servidor MUST verificarlo en cada operación a partir del token y MUST negar el acceso a cualquier otro usuario sin crear evaluaciones. Un ciclo de otro programa MUST tratarse como inexistente. (RF-37, RD-46)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador que no es responsable del programa
- **WHEN** intenta asignar evaluadores en un ciclo de ese programa
- **THEN** se le niega el acceso y no se crea ninguna evaluación

#### Scenario: Miembro del comité intenta asignar
- **GIVEN** un usuario con rol de Miembro del comité evaluador
- **WHEN** intenta asignar evaluadores
- **THEN** se le niega el acceso

#### Scenario: Sesión sin verificación en dos pasos
- **GIVEN** un Coordinador responsable del programa con sesión sin verificación en dos pasos
- **WHEN** intenta asignar evaluadores
- **THEN** se le niega el acceso

### Requirement: Bitácora y notificación de la asignación
Los registros EvaluadorAsignado y ExcepcionDeEvaluadorUnicoAutorizada MUST quedar en la bitácora con el actor, el programa, el ciclo, la postulación, el evaluador o la justificación, la fecha y la hora, en la misma transacción que la asignación. Una asignación rechazada MUST NOT dejar registro ni notificación, y una falla al notificar MUST NOT revertir la asignación. (RN-03, RF-35, RF-31)

#### Scenario: Registro de la asignación
- **GIVEN** un Coordinador responsable del programa
- **WHEN** asigna una postulación a dos evaluadores
- **THEN** la bitácora contiene dos EvaluadorAsignado con el Coordinador, el programa, el ciclo, la postulación, el evaluador, la fecha límite, la fecha y la hora

#### Scenario: Asignación rechazada no deja rastro
- **GIVEN** una asignación rechazada por falta de justificación
- **WHEN** termina la operación
- **THEN** no se registra EvaluadorAsignado ni ExcepcionDeEvaluadorUnicoAutorizada y no se envía notificación

#### Scenario: Asignación simultánea del mismo evaluador
- **GIVEN** dos operaciones simultáneas que asignan la misma postulación al mismo evaluador
- **WHEN** ambas se confirman
- **THEN** solo una crea la evaluación y la otra informa que el caso fue modificado por otra persona

### Requirement: Declaración de conflicto previa al expediente
Antes de mostrarle el expediente y la rúbrica de una postulación asignada, el sistema MUST exigir al evaluador una declaración de conflicto de interés, con o sin conflicto. Hasta registrarla, el sistema MUST mostrarle solo el nombre del postulante, su universidad y su carrera, y MUST rechazar en el servidor cualquier pedido del expediente. (RN-02, HU-17 pasos 1 y 2, CA-17.1)

#### Scenario: CA-17.1 Declaración previa
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador abre la postulación
- **THEN** ve el nombre del postulante, su universidad y su carrera
- **AND** no ve el expediente ni la rúbrica hasta registrar su declaración

#### Scenario: Pedido directo del expediente sin declaración
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador pide el expediente directamente a la API
- **THEN** el servidor lo rechaza indicando que primero debe declarar el conflicto de interés

### Requirement: Declaración sin conflicto
Cuando el evaluador declara que no tiene conflicto de interés con el postulante, el sistema MUST registrar DeclaracionSinConflictoRegistrada con el evaluador, la postulación, la fecha y la hora, y MUST mostrarle el expediente y la rúbrica del ciclo. La declaración sin conflicto MUST registrarse una sola vez: repetirla MUST NOT cambiar su fecha ni registrar otro evento. (HU-17 pasos 3 a 5, CA-17.2, RD-57)

#### Scenario: CA-17.2 Sin conflicto
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador declara "No tengo conflicto de interés con este postulante" y confirma
- **THEN** la bitácora registra DeclaracionSinConflictoRegistrada con el evaluador, la postulación, la fecha y la hora
- **AND** el evaluador ve el expediente y la rúbrica

#### Scenario: Declarar sin conflicto dos veces (RD-57)
- **GIVEN** una evaluación con la declaración sin conflicto ya registrada
- **WHEN** el evaluador vuelve a declarar sin conflicto
- **THEN** la declaración conserva su fecha original y no se registra otro DeclaracionSinConflictoRegistrada

### Requirement: Declaración con conflicto
Cuando el evaluador declara conflicto de interés, MUST indicar la causa (parentesco, relación académica, relación laboral, relación personal u otra) y una explicación no vacía para cualquier causa. Al registrarla, el sistema MUST anular la evaluación, retirarla de su bandeja, no mostrarle el expediente y registrar ConflictoDeInteresDeclarado con la causa y la explicación y EvaluacionAnulada. (RN-02, HU-17 FA-1, FA-3, CA-17.3, RD-59)

#### Scenario: CA-17.3 Con conflicto
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador declara conflicto por parentesco con una explicación y confirma
- **THEN** la evaluación queda Anulada y la postulación sale de su bandeja
- **AND** se registran ConflictoDeInteresDeclarado y EvaluacionAnulada
- **AND** el Coordinador recibe la alerta de que la postulación requiere reasignación

#### Scenario: FA-3 Explicación vacía
- **GIVEN** una evaluación Asignada
- **WHEN** el evaluador declara conflicto por parentesco con la explicación "   "
- **THEN** no se registra nada, la evaluación sigue Asignada y se le pide la explicación

#### Scenario: Explicación obligatoria para cualquier causa (RD-59)
- **GIVEN** una evaluación Asignada
- **WHEN** el evaluador declara conflicto por relación laboral sin explicación
- **THEN** no se registra nada y se le pide la explicación

#### Scenario: Sin acceso al expediente tras declarar conflicto
- **GIVEN** una evaluación Anulada por conflicto
- **WHEN** el evaluador pide el expediente
- **THEN** el servidor lo rechaza

### Requirement: Conflicto descubierto después de abrir el expediente
Con el periodo de revisión abierto, el evaluador MUST poder declarar conflicto aunque su evaluación esté En borrador o Enviada, aunque antes haya declarado sin conflicto. Se aplica la declaración con conflicto y, si estaba Enviada, la evaluación Anulada MUST dejar de contar para el mínimo y el consolidado. (HU-17 FA-2, CA-17.4, RD-07)

#### Scenario: CA-17.4 Conflicto tras enviar
- **GIVEN** una evaluación Enviada con el periodo de revisión abierto
- **WHEN** el evaluador declara conflicto de interés
- **THEN** la evaluación queda Anulada
- **AND** deja de contar para el mínimo y el consolidado de la postulación

#### Scenario: Conflicto en borrador
- **GIVEN** una evaluación En borrador con la declaración sin conflicto registrada
- **WHEN** el evaluador declara conflicto de interés
- **THEN** la evaluación queda Anulada y se registra ConflictoDeInteresDeclarado

### Requirement: La declaración con conflicto es definitiva
Una evaluación Anulada MUST NOT admitir ninguna nueva declaración: el evaluador no puede volver a declarar sin conflicto ni repetir el conflicto, y la evaluación sigue Anulada. (RN-03, RD-58)

#### Scenario: Declarar sin conflicto después de un conflicto
- **GIVEN** una evaluación Anulada por conflicto
- **WHEN** el evaluador intenta declarar sin conflicto
- **THEN** el sistema lo rechaza y la evaluación sigue Anulada

#### Scenario: Declarar sobre una evaluación anulada por desactivación
- **GIVEN** una evaluación Anulada porque el miembro fue desactivado
- **WHEN** el evaluador intenta declarar
- **THEN** el sistema lo rechaza

### Requirement: Sin declaraciones con la revisión cerrada
Con el periodo de revisión cerrado, el sistema MUST NOT registrar declaraciones de evaluaciones ordinarias y MUST sugerir informar al Coordinador por mensajería. Solo una adicional de HU-22 MUST permitir declarar antes de su envío y hasta su fecha límite; una adicional vencida o ya Enviada MUST rechazarlas. El vencimiento de la fecha límite de revisión, sin cierre, MUST NOT impedir declarar. (HU-17 FA-5, RD-62; HU-22, RD-91)

#### Scenario: FA-5 Periodo de revisión cerrado
- **GIVEN** una evaluación Asignada ordinaria de un ciclo con el periodo de revisión cerrado
- **WHEN** el evaluador intenta declarar conflicto de interés
- **THEN** no se registra nada y se le sugiere informar al Coordinador por mensajería

#### Scenario: Fecha límite vencida con el periodo abierto (RD-62)
- **GIVEN** una evaluación Asignada cuya fecha límite de revisión ya pasó, con el periodo de revisión abierto
- **WHEN** el evaluador declara sin conflicto
- **THEN** la declaración se registra

#### Scenario: RD-91 Declaración de una adicional vigente
- **GIVEN** una adicional Asignada o En borrador, con revisión Cerrada y fecha límite propia no vencida
- **WHEN** su evaluador registra la declaración con o sin conflicto antes de enviarla
- **THEN** la declaración se acepta conforme a HU-17 y la revisión permanece Cerrada

#### Scenario: Declaración de una adicional vencida o enviada
- **GIVEN** una adicional vencida o ya Enviada con la revisión Cerrada
- **WHEN** su evaluador intenta registrar o cambiar una declaración
- **THEN** el sistema lo rechaza y la evaluación no cambia

### Requirement: Exclusión futura del miembro con conflicto
Un miembro que declaró conflicto con un postulante MUST quedar excluido como evaluador de cualquier otra postulación de ese postulante en el mismo ciclo. (RN-02, HU-17 CA-17.5, RD-52)

#### Scenario: CA-17.5 Exclusión futura
- **GIVEN** un miembro que declaró conflicto con un postulante en una postulación del ciclo
- **WHEN** el Coordinador asigna evaluadores a otra postulación de ese postulante en el ciclo
- **THEN** ese miembro no aparece como opción

### Requirement: Bandeja del evaluador
El Miembro del comité MUST ver en su bandeja sus evaluaciones no Anuladas de todos los programas en que integra el comité, con el nombre del postulante, la universidad, la carrera, el estado, si ya declaró y la fecha límite aplicable: la de revisión para una ordinaria o la fecha propia para una adicional. (HU-17 paso 1, RD-60; HU-22, RD-91)

#### Scenario: Ver la bandeja
- **GIVEN** un evaluador con una evaluación Asignada en el programa A, otra en el programa B y una Anulada
- **WHEN** abre su bandeja
- **THEN** ve las dos evaluaciones no Anuladas con el nombre, la universidad y la carrera del postulante
- **AND** no ve la evaluación Anulada

#### Scenario: Fecha límite de una adicional
- **GIVEN** un ciclo con revisión Cerrada y una adicional cuya fecha límite propia aún no vence
- **WHEN** el miembro abre su bandeja
- **THEN** la adicional aparece como Asignada o En borrador y muestra su fecha límite propia, no la fecha de revisión del ciclo

### Requirement: Acceso del evaluador a su evaluación
Solo el evaluador asignado, con rol de Miembro del comité y sesión con verificación en dos pasos, MUST poder declarar sobre su evaluación y ver su expediente. El servidor MUST verificarlo a partir del token en cada operación. Para cualquier otro usuario, la evaluación MUST responderse como no encontrada, sin revelar que existe. (RF-37, RD-56)

#### Scenario: Evaluación de otro evaluador
- **GIVEN** una evaluación asignada a otro miembro del comité
- **WHEN** un evaluador intenta declarar sobre ella o ver su expediente
- **THEN** se informa que la evaluación no se encontró y nada cambia

#### Scenario: Sesión sin verificación en dos pasos
- **GIVEN** el evaluador asignado con una sesión sin verificación en dos pasos
- **WHEN** intenta declarar
- **THEN** se le niega el acceso

#### Scenario: Coordinador intenta declarar
- **GIVEN** un usuario con rol de Coordinador de programa
- **WHEN** intenta abrir la bandeja del evaluador o declarar
- **THEN** se le niega el acceso

### Requirement: Bitácora inmutable de las declaraciones
Los registros DeclaracionSinConflictoRegistrada, ConflictoDeInteresDeclarado, con la causa y la explicación, y EvaluacionAnulada MUST quedar en la bitácora en la misma transacción que la declaración, y MUST NOT poder editarse ni borrarse. Una declaración rechazada MUST NOT dejar registro. (RN-03, RF-35, CA-17.6)

#### Scenario: CA-17.6 Bitácora inmutable
- **GIVEN** una declaración registrada en la bitácora
- **WHEN** cualquier usuario intenta editarla o borrarla
- **THEN** no se permite y el registro se conserva

#### Scenario: Declaración rechazada no deja rastro
- **GIVEN** una declaración de conflicto con la explicación vacía
- **WHEN** termina la operación
- **THEN** no se registra ConflictoDeInteresDeclarado ni EvaluacionAnulada

### Requirement: Alerta de reasignación sin datos del conflicto
Al declarar conflicto, el Coordinador MUST recibir la alerta "postulación requiere reasignación por conflicto de interés", que MUST NOT incluir la causa ni la explicación; estas quedan solo en la bitácora. Una falla al notificar MUST NOT revertir la declaración. (HU-17 Notificación, RF-31, RD-61)

#### Scenario: Alerta sin la explicación (RD-61)
- **GIVEN** un evaluador que declara conflicto por parentesco con una explicación
- **WHEN** se publica la alerta al Coordinador
- **THEN** la alerta identifica la postulación y el motivo conflicto de interés, sin la causa ni la explicación

### Requirement: Guardar el borrador de la evaluación
El evaluador MUST poder guardar lo ingresado en su evaluación sin completar todos los criterios: puntuaciones sin comentario, comentarios sin puntuación o criterios sin tocar. Cada guardado MUST reemplazar el borrador anterior, y la evaluación MUST quedar En borrador. Guardar el borrador MUST NOT registrar eventos en la bitácora del negocio. (RF-08, HU-18 FA-1, RD-65)

#### Scenario: FA-1 Guardar un borrador incompleto
- **GIVEN** una evaluación Asignada con la declaración sin conflicto registrada y una rúbrica de 3 criterios
- **WHEN** el evaluador guarda el borrador con la puntuación de un criterio, sin comentario
- **THEN** la evaluación queda En borrador con esa puntuación
- **AND** no se registra ningún evento en la bitácora

#### Scenario: Guardar otra vez reemplaza el borrador
- **GIVEN** una evaluación En borrador con notas en dos criterios
- **WHEN** el evaluador guarda el borrador con notas solo en el tercer criterio
- **THEN** el borrador queda solo con la nota del tercer criterio

#### Scenario: El evaluador recupera su borrador
- **GIVEN** una evaluación En borrador con notas guardadas
- **WHEN** el evaluador vuelve a abrir la postulación
- **THEN** ve sus puntuaciones y comentarios guardados junto con el expediente y la rúbrica

### Requirement: Enviar la evaluación completa
Cuando el evaluador envía su evaluación con todos los criterios completos, el sistema MUST calcular el puntaje del evaluador como la suma de cada nota normalizada a su rango por el peso del criterio, sobre 100, redondeada a 2 decimales. La evaluación MUST quedar Enviada con ese puntaje, y el sistema MUST mostrarla como evaluada en la bandeja. (RF-08, HU-18 pasos 4 a 9, CA-18.1)

#### Scenario: CA-18.1 Envío válido
- **GIVEN** una rúbrica de 3 criterios con rango 0–10 y pesos 40, 40 y 20
- **WHEN** el evaluador envía las notas 8, 6 y 10, con comentarios
- **THEN** la evaluación queda Enviada con puntaje 76,00

#### Scenario: Enviar sin borrador previo
- **GIVEN** una evaluación Asignada con la declaración sin conflicto registrada
- **WHEN** el evaluador envía todas las notas completas
- **THEN** la evaluación queda Enviada

#### Scenario: La bandeja muestra la evaluación como evaluada
- **GIVEN** una evaluación recién Enviada
- **WHEN** el evaluador abre su bandeja
- **THEN** la postulación aparece con la evaluación Enviada

### Requirement: Todos los criterios puntuados y comentados para enviar
El sistema MUST aceptar el envío solo si todos los criterios de la rúbrica tienen una puntuación y un comentario no vacío. Si falta alguno, MUST NOT enviar, MUST señalar los criterios incompletos con el mensaje "Debe puntuar y comentar todos los criterios antes de enviar" y MUST NOT guardar nada de lo enviado. (HU-18 FA-2, CA-18.2, RD-66)

#### Scenario: CA-18.2 Criterio faltante
- **GIVEN** una evaluación En borrador
- **WHEN** el evaluador la envía con un criterio sin puntuar
- **THEN** el envío se rechaza señalando ese criterio
- **AND** la evaluación sigue En borrador con su borrador anterior

#### Scenario: Criterio sin comentario
- **GIVEN** una evaluación Asignada
- **WHEN** el evaluador la envía con todas las puntuaciones y un comentario en blanco
- **THEN** el envío se rechaza señalando ese criterio y la evaluación sigue Asignada

### Requirement: Puntuación dentro del rango del criterio
Toda puntuación ingresada, al guardar el borrador o al enviar, MUST estar dentro del rango de su criterio y MUST corresponder a un criterio de la rúbrica del ciclo. Si no, el sistema MUST rechazar el guardado o el envío completo, indicando el rango permitido del criterio. La puntuación MUST admitir hasta 2 decimales, y el comentario hasta 2000 caracteres. (HU-18 FA-3, CA-18.3, RD-64, RD-67)

#### Scenario: CA-18.3 Fuera de rango
- **GIVEN** un criterio con rango 0–10
- **WHEN** el evaluador ingresa 12 y envía
- **THEN** el envío se rechaza indicando que el rango permitido es de 0 a 10

#### Scenario: Fuera de rango en el borrador
- **GIVEN** un criterio con rango 0–10
- **WHEN** el evaluador guarda el borrador con 12 en ese criterio
- **THEN** el guardado se rechaza y el borrador anterior no cambia

#### Scenario: Criterio que no es de la rúbrica
- **GIVEN** una evaluación con la declaración sin conflicto registrada
- **WHEN** el evaluador guarda una nota para un criterio que no pertenece a la rúbrica del ciclo
- **THEN** el guardado se rechaza

### Requirement: Declaración sin conflicto previa a evaluar
El sistema MUST rechazar el guardado y el envío de una evaluación sin la declaración sin conflicto registrada, indicando que primero debe declarar el conflicto de interés. (RN-02, HU-18 precondiciones, RD-63)

#### Scenario: Enviar sin declarar
- **GIVEN** una evaluación Asignada sin declaración
- **WHEN** el evaluador intenta guardar el borrador o enviar
- **THEN** el sistema lo rechaza indicando que primero debe declarar el conflicto de interés

### Requirement: Sin guardar ni enviar con la revisión cerrada
Con el periodo cerrado, el sistema MUST NOT guardar ni enviar evaluaciones ordinarias y MUST informar que la revisión terminó. Solo una adicional de HU-22 MUST aceptar borrador y envío antes de su fecha límite; una adicional vencida MUST rechazarlos. El vencimiento de la fecha límite de revisión, sin cierre del periodo, MUST NOT impedirlo. (HU-18 FA-4, RD-68; HU-22, RD-91)

#### Scenario: FA-4 Periodo de revisión cerrado
- **GIVEN** una evaluación En borrador ordinaria y el periodo de revisión del ciclo cerrado
- **WHEN** el evaluador intenta enviar o guardar
- **THEN** el sistema lo rechaza informando que la revisión del ciclo terminó

#### Scenario: Fecha límite vencida con el periodo abierto (RD-68)
- **GIVEN** el periodo de revisión abierto con la fecha límite ya vencida
- **WHEN** el evaluador envía su evaluación completa
- **THEN** la evaluación queda Enviada

#### Scenario: RD-91 Envío de una adicional vigente
- **GIVEN** una adicional Asignada o En borrador con declaración sin conflicto, revisión Cerrada y fecha propia no vencida
- **WHEN** el miembro guarda su borrador o envía la evaluación completa
- **THEN** el sistema lo acepta aplicando las mismas validaciones de HU-18 y la revisión permanece Cerrada

#### Scenario: Adicional vencida no admite notas
- **GIVEN** una adicional Asignada o En borrador cuya fecha límite propia venció
- **WHEN** el miembro intenta guardar o enviar
- **THEN** el sistema lo rechaza sin cambiar notas, puntaje ni estado y la discrepancia sigue pendiente

### Requirement: La evaluación Enviada no se modifica
Una evaluación Enviada MUST NOT admitir un nuevo borrador ni un nuevo envío: el sistema MUST rechazarlos informando que ya fue enviada, y sus notas y su puntaje MUST NOT cambiar. (HU-18 postcondiciones, CA-18.5)

#### Scenario: CA-18.5 Inmodificable
- **GIVEN** una evaluación Enviada
- **WHEN** el evaluador intenta cambiar una puntuación
- **THEN** el sistema lo rechaza y la evaluación conserva sus notas y su puntaje

### Requirement: Doble envío de la misma evaluación
Si la misma evaluación se envía dos veces, aun al mismo tiempo (doble clic o dos pestañas), solo el primer envío MUST tener efecto, y el segundo MUST informar que la evaluación ya fue enviada. (HU-18 FA-5, RD-70)

#### Scenario: FA-5 Doble envío simultáneo
- **GIVEN** una evaluación En borrador con todas las notas completas
- **WHEN** el evaluador envía la evaluación dos veces al mismo tiempo
- **THEN** un envío deja la evaluación Enviada y se registra un solo EvaluacionEnviada
- **AND** el otro informa que la evaluación ya fue enviada

### Requirement: La evaluación Anulada no se envía
Si la evaluación pasó a Anulada mientras el evaluador la completaba, por desactivación del miembro o por conflicto de interés, el sistema MUST rechazar el guardado y el envío. (HU-18 FA-6)

#### Scenario: FA-6 Evaluación anulada mientras evaluaba
- **GIVEN** una evaluación que pasó a Anulada porque el miembro fue desactivado
- **WHEN** el evaluador intenta enviarla
- **THEN** el sistema lo rechaza informando que la evaluación está anulada

### Requirement: Ceguera entre evaluadores
Mientras el periodo de revisión esté abierto, el sistema MUST NOT mostrar a un evaluador las puntuaciones, los comentarios ni el puntaje de otros evaluadores de la misma postulación. El evaluador MUST ver solo sus propias notas y su puntaje. (RN-08, HU-18 paso 2, CA-18.4, RD-69)

#### Scenario: CA-18.4 Ciego entre evaluadores
- **GIVEN** dos evaluaciones de la misma postulación, una de ellas Enviada
- **WHEN** el otro evaluador abre la postulación con el periodo abierto
- **THEN** no ve la puntuación, el comentario ni el puntaje de la primera
- **AND** ve solo sus propias notas

### Requirement: Evaluaciones independientes bajo concurrencia
Las evaluaciones de distintos evaluadores de una misma postulación MUST registrarse de forma independiente: dos envíos simultáneos MUST dejar ambas evaluaciones Enviadas sin que ninguna sobrescriba a la otra. (RNF de consistencia bajo concurrencia, CA-18.6)

#### Scenario: CA-18.6 Concurrencia
- **GIVEN** dos evaluadores con evaluaciones completas de la misma postulación
- **WHEN** envían sus evaluaciones al mismo tiempo
- **THEN** ambas quedan Enviadas, cada una con sus propias notas y su puntaje

### Requirement: Bitácora del envío sin las notas
Al enviar una evaluación, el sistema MUST registrar EvaluacionEnviada en la bitácora inmutable con el evaluador, la postulación, el puntaje, la fecha y la hora. La bitácora y los eventos publicados MUST NOT incluir las puntuaciones ni los comentarios por criterio, que quedan solo en la evaluación. El envío MUST NOT generar notificaciones. (RN-03, RN-08, HU-18 Bitácora)

#### Scenario: Envío registrado en la bitácora
- **GIVEN** una evaluación completa
- **WHEN** el evaluador la envía
- **THEN** la bitácora registra EvaluacionEnviada con el evaluador, la postulación, el puntaje, la fecha y la hora
- **AND** el registro no contiene puntuaciones ni comentarios por criterio

#### Scenario: Envío rechazado sin rastro
- **GIVEN** una evaluación con un criterio sin comentario
- **WHEN** el evaluador la envía
- **THEN** no se registra nada en la bitácora

### Requirement: Solo el evaluador asignado registra su evaluación
Solo el evaluador asignado, con rol de Miembro del comité y verificación en dos pasos, MUST poder guardar o enviar su evaluación. Para cualquier otro usuario, la evaluación MUST responderse como inexistente y quedar sin cambios. (RF-37, RD-56)

#### Scenario: Evaluación de otro evaluador
- **GIVEN** una evaluación asignada a otro evaluador
- **WHEN** un Miembro del comité intenta enviarla
- **THEN** el servidor responde que no existe y la evaluación no cambia

#### Scenario: Sin verificación en dos pasos
- **GIVEN** el evaluador asignado autenticado sin segundo factor
- **WHEN** intenta guardar su borrador
- **THEN** el servidor niega el acceso

### Requirement: Avance de revisión sin puntuaciones
El Coordinador responsable MUST poder consultar el avance de revisión del ciclo: por cada postulación En evaluación, cuántas evaluaciones están Asignadas, En borrador, Enviadas y Anuladas, su mínimo, los evaluadores con evaluaciones pendientes y si puede cerrarse. Con el periodo abierto, el avance MUST NOT mostrar puntuaciones, comentarios ni puntajes. (RF-08, HU-19 pasos 1 y 2, CA-19.6, RD-76)

#### Scenario: CA-19.6 Coordinador sin puntuaciones antes del cierre
- **GIVEN** el periodo de revisión abierto y una evaluación Enviada
- **WHEN** el Coordinador consulta el avance
- **THEN** ve las cantidades por estado de cada postulación
- **AND** no ve puntuaciones, comentarios ni puntajes

#### Scenario: Avance con pendientes
- **GIVEN** una postulación con una evaluación Enviada y otra En borrador de Ana Pérez
- **WHEN** el Coordinador consulta el avance
- **THEN** ve 1 Enviada y 1 En borrador, con Ana Pérez entre los evaluadores pendientes, y que el ciclo no puede cerrarse

### Requirement: Cerrar el periodo de revisión
Cuando ninguna evaluación válida está pendiente y cada postulación En evaluación tiene el mínimo de evaluaciones Enviadas, el Coordinador MUST poder cerrar el periodo de revisión. El sistema MUST cerrarlo, registrar PeriodoDeRevisionCerrado y notificar el cierre a los evaluadores con evaluaciones Enviadas en el ciclo. (RF-08, HU-19 pasos 3 a 9, CA-19.1, RD-79)

#### Scenario: CA-19.1 Cierre válido
- **GIVEN** un ciclo cuyas postulaciones tienen todas al menos dos evaluaciones Enviadas y ninguna pendiente
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado
- **AND** se registra PeriodoDeRevisionCerrado con los evaluadores del ciclo para notificarlos

#### Scenario: Una sola evaluación con excepción autorizada
- **GIVEN** una postulación con excepción de evaluador único y una evaluación Enviada
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado

#### Scenario: Una Anulada no impide el cierre
- **GIVEN** una postulación con dos evaluaciones Enviadas y una Anulada por conflicto
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado

### Requirement: Las evaluaciones pendientes impiden el cierre
Si alguna evaluación válida está Asignada o En borrador, el sistema MUST NOT cerrar el periodo y MUST informar "Existen {N} evaluaciones pendientes de envío" con la postulación y el evaluador de cada una. Las evaluaciones Anuladas MUST NOT contarse como pendientes. (HU-19 FA-1, CA-19.2, RD-72)

#### Scenario: CA-19.2 Pendientes bloquean
- **GIVEN** una evaluación En borrador
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el periodo sigue abierto
- **AND** se informa que existe 1 evaluación pendiente de envío, con su postulación y su evaluador

### Requirement: Postulaciones bajo el mínimo impiden el cierre
Si alguna postulación En evaluación tiene menos evaluaciones Enviadas que su mínimo, o ninguna evaluación, el sistema MUST NOT cerrar el periodo y MUST indicar esas postulaciones. Una postulación con alguna Anulada y bajo el mínimo MUST mostrarse como Requiere reasignación; una sin evaluaciones, como Sin evaluaciones asignadas. (HU-19 FA-2, RD-54, RD-73)

#### Scenario: FA-2 Postulación bajo el mínimo tras una anulación
- **GIVEN** una postulación con una evaluación Enviada y otra Anulada por conflicto, sin excepción
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el periodo sigue abierto, se indica la postulación y el avance la muestra como Requiere reasignación

#### Scenario: Postulación sin evaluaciones (RD-73)
- **GIVEN** una postulación En evaluación sin ninguna evaluación asignada
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el periodo sigue abierto y el avance la muestra como Sin evaluaciones asignadas

### Requirement: Solo cuentan las postulaciones En evaluación
El avance y el cierre MUST considerar solo las postulaciones del ciclo que están En evaluación según el contexto de Postulaciones. Las evaluaciones de postulaciones que ya no están En evaluación MUST NOT impedir el cierre. (HU-19 Requisito, RD-71)

#### Scenario: Postulación que salió de evaluación
- **GIVEN** una evaluación Asignada de una postulación que ya no está En evaluación y las demás postulaciones completas
- **WHEN** el Coordinador cierra la revisión
- **THEN** el periodo de revisión queda cerrado

### Requirement: El cierre es definitivo
Un periodo de revisión cerrado MUST NOT reabrirse. Intentar cerrarlo otra vez MUST rechazarse informando que ya está cerrado, e intentar cerrar un periodo que no se inició MUST rechazarse informando que la revisión no comenzó. (HU-19 postcondiciones, RD-74)

#### Scenario: Cerrar dos veces
- **GIVEN** el periodo de revisión cerrado
- **WHEN** el Coordinador intenta cerrarlo de nuevo
- **THEN** el sistema lo rechaza informando que la revisión ya está cerrada

#### Scenario: Cerrar sin asignaciones
- **GIVEN** un ciclo sin ninguna asignación de evaluadores
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** el sistema lo rechaza informando que la revisión no comenzó

### Requirement: Sin cambios en las evaluaciones tras el cierre
Con el periodo cerrado, el sistema MUST rechazar envíos y borradores ordinarios, sus declaraciones y las asignaciones de HU-16. MUST aceptar únicamente las operaciones de una adicional HU-22 expresamente permitidas antes de su fecha límite, sin reabrir el periodo. Las Enviadas MUST conservarse sin cambios. (HU-19 Requisito, CA-19.5, RD-55; HU-22, RD-91)

#### Scenario: CA-19.5 Sin nuevos envíos
- **GIVEN** el periodo de revisión cerrado
- **WHEN** un evaluador intenta enviar una evaluación ordinaria
- **THEN** el sistema lo rechaza informando que la revisión del ciclo terminó

#### Scenario: Sin asignaciones tras el cierre
- **GIVEN** el periodo de revisión cerrado
- **WHEN** el Coordinador intenta asignar un evaluador mediante HU-16
- **THEN** el sistema lo rechaza informando que la revisión del ciclo está cerrada

#### Scenario: Excepción limitada a la adicional
- **GIVEN** una adicional vigente solicitada conforme a HU-22
- **WHEN** el miembro declara, guarda o envía antes de su fecha límite
- **THEN** solo esa evaluación admite la operación
- **AND** las demás evaluaciones y el periodo Cerrado no cambian

### Requirement: Visibilidad cruzada para el evaluador
Con el periodo cerrado, el evaluador ordinario cuya evaluación está Enviada MUST poder ver las demás evaluaciones Enviadas con nombre, notas, comentarios y puntaje; las Anuladas MUST NOT mostrarse. El evaluador adicional MUST NOT recibir nunca puntuaciones previas por esta vía, incluso tras enviar. Con el periodo abierto, MUST rechazarse. (RN-08, HU-19 CA-19.3, RD-75; HU-22 CA-22.5)

#### Scenario: CA-19.3 Visibilidad cruzada
- **GIVEN** el periodo cerrado y dos evaluaciones ordinarias Enviadas de una postulación, de Ana Pérez y Luis Gómez
- **WHEN** Ana Pérez abre las puntuaciones del comité de esa postulación
- **THEN** ve las puntuaciones, los comentarios y el puntaje de Luis Gómez, con su nombre, junto a los suyos

#### Scenario: Puntuaciones cruzadas con el periodo abierto
- **GIVEN** el periodo de revisión abierto
- **WHEN** un evaluador pide las puntuaciones del comité de su postulación
- **THEN** el sistema lo rechaza informando que se muestran al cerrar la revisión

#### Scenario: CA-22.5 El adicional no recibe puntuaciones cruzadas
- **GIVEN** el periodo cerrado y una adicional Asignada o ya Enviada
- **WHEN** su evaluador solicita directamente las puntuaciones del comité
- **THEN** el servidor le niega el acceso a las puntuaciones anteriores
- **AND** no recibe sus notas, comentarios ni puntajes, aunque su propia adicional ya esté Enviada

### Requirement: Sin acceso a puntuaciones de lo no evaluado
Con el periodo cerrado, el sistema MUST negar a un evaluador las puntuaciones de una postulación que no evaluó: si la evaluación es de otro evaluador, MUST responderse como inexistente; si su propia evaluación está Anulada, MUST negarse el acceso. (RN-02, RN-08, HU-19 CA-19.4, RD-56, RD-75)

#### Scenario: CA-19.4 Sin acceso a lo no evaluado
- **GIVEN** el periodo cerrado y una postulación que el evaluador no evaluó
- **WHEN** intenta ver sus puntuaciones
- **THEN** el sistema niega el acceso

#### Scenario: Evaluación propia anulada por conflicto
- **GIVEN** el periodo cerrado y la evaluación propia Anulada por conflicto de interés
- **WHEN** el evaluador pide las puntuaciones del comité de esa postulación
- **THEN** el sistema niega el acceso

### Requirement: Coordinador con todas las puntuaciones tras el cierre
Con el periodo cerrado, el avance de revisión MUST mostrar al Coordinador responsable todas las evaluaciones Enviadas de cada postulación, con el evaluador, las puntuaciones, los comentarios y el puntaje. (HU-19 paso 8, RD-76)

#### Scenario: El Coordinador ve las puntuaciones tras el cierre
- **GIVEN** el periodo de revisión cerrado
- **WHEN** el Coordinador consulta el avance
- **THEN** ve cada evaluación Enviada con su evaluador, sus puntuaciones, sus comentarios y su puntaje

### Requirement: Alerta de fecha límite vencida
Cuando vence la fecha límite de revisión con el periodo abierto y evaluaciones pendientes, un proceso programado MUST registrar FechaLimiteDeRevisionVencida con la cantidad de pendientes, una sola vez por ciclo, para notificar al Coordinador. El periodo MUST NOT cerrarse solo. (RF-26, HU-19 FA-3, RD-78)

#### Scenario: FA-3 Fecha límite vencida con pendientes
- **GIVEN** el periodo abierto, la fecha límite vencida y dos evaluaciones pendientes
- **WHEN** se ejecuta el proceso programado
- **THEN** se registra FechaLimiteDeRevisionVencida con 2 pendientes y el periodo sigue abierto

#### Scenario: La alerta no se repite
- **GIVEN** un ciclo cuya alerta de vencimiento ya se registró
- **WHEN** el proceso programado se ejecuta otra vez
- **THEN** no se registra otra alerta

#### Scenario: Sin pendientes no hay alerta
- **GIVEN** el periodo abierto, la fecha límite vencida y ninguna evaluación pendiente
- **WHEN** se ejecuta el proceso programado
- **THEN** no se registra ninguna alerta

### Requirement: Cierre consistente bajo concurrencia
El cierre MUST evaluar el avance sin cruzarse con envíos, declaraciones ni asignaciones en curso del mismo ciclo: lo que termina antes del cierre MUST contarse, y lo que llega después MUST encontrar el periodo cerrado. (RNF de consistencia bajo concurrencia, RD-77)

#### Scenario: Cierre y envío simultáneos
- **GIVEN** un ciclo con una única evaluación pendiente
- **WHEN** el evaluador la envía al mismo tiempo que el Coordinador cierra la revisión
- **THEN** o el envío se registra y el cierre se acepta, o el cierre se rechaza por la pendiente; nunca queda el periodo cerrado con una evaluación pendiente

### Requirement: Bitácora del cierre
El cierre MUST quedar en la bitácora inmutable como PeriodoDeRevisionCerrado con el Coordinador, el ciclo y la fecha y hora; la alerta de vencimiento, como FechaLimiteDeRevisionVencida con el sistema como actor. Un cierre rechazado MUST NOT dejar registro. (RN-03, HU-19 Bitácora)

#### Scenario: Cierre registrado en la bitácora
- **GIVEN** un ciclo listo para cerrar
- **WHEN** el Coordinador cierra la revisión
- **THEN** la bitácora registra PeriodoDeRevisionCerrado con el Coordinador como actor

#### Scenario: Cierre rechazado sin rastro
- **GIVEN** un ciclo con una evaluación pendiente
- **WHEN** el Coordinador intenta cerrar la revisión
- **THEN** no se registra nada en la bitácora

### Requirement: Acceso al cierre restringido al Coordinador responsable
Solo el Coordinador responsable del programa, con verificación en dos pasos, MUST poder consultar el avance y cerrar el periodo de revisión. (RF-37, HU-19 precondiciones, RD-46)

#### Scenario: Coordinador de otro programa
- **GIVEN** un Coordinador que no es responsable del programa
- **WHEN** intenta cerrar la revisión del ciclo
- **THEN** el servidor niega el acceso y el periodo sigue abierto

#### Scenario: Miembro del comité en el avance
- **GIVEN** un Miembro del comité autenticado
- **WHEN** consulta el avance de revisión
- **THEN** el servidor niega el acceso

### Requirement: Consolidar evaluaciones y calcular puntaje consolidado
Con el periodo de revisión Cerrado, el sistema MUST consolidar cada postulación En evaluación promediando sus evaluaciones Enviadas (sin Anuladas, 2 decimales `AwayFromZero`), detectar discrepancias (`máx − mín > umbral`) y ordenar de mayor a menor; con revisión abierta MUST rechazar. (RF-09, HU-20, CA-20.1, CA-20.2, FA-1, RD-07, RD-81, RD-83)

#### Scenario: CA-20.1 Consolidado excluyendo evaluaciones Anuladas
- **GIVEN** un ciclo con periodo de revisión Cerrado y una postulación con dos evaluaciones Enviadas de 76,00 y 82,00 y una Anulada de 40,00
- **WHEN** el Coordinador consolida las evaluaciones
- **THEN** el puntaje consolidado de la postulación es 79,00

#### Scenario: CA-20.2 Orden descendente por puntaje consolidado
- **GIVEN** postulaciones En evaluación con puntajes consolidados 79,00, 85,50 y 70,25
- **WHEN** el Coordinador consolida las evaluaciones
- **THEN** el ranking queda ordenado en posiciones 1: 85,50; 2: 79,00; 3: 70,25

#### Scenario: FA-1 Revisión abierta bloquea la consolidación
- **GIVEN** un ciclo cuyo periodo de revisión está Abierto
- **WHEN** el Coordinador intenta consolidar las evaluaciones
- **THEN** el sistema lo rechaza informando que primero debe cerrarse el periodo de revisión

### Requirement: Separar postulaciones bajo el puntaje mínimo de aprobación
Si la rúbrica del ciclo tiene un puntaje mínimo de aprobación, el sistema MUST marcar las postulaciones cuyo puntaje consolidado sea estrictamente inferior como BajoPuntajeMinimo antes de recorrer cupo y presupuesto, de modo que MUST NOT consumir cupo ni presupuesto ni entrar a la lista de espera. Si la rúbrica no define puntaje mínimo, todas las postulaciones En evaluación son elegibles. (HU-20 paso 5, CA-20.6, RD-08, RD-82)

#### Scenario: Postulación bajo el puntaje mínimo no consume cupo ni presupuesto
- **GIVEN** una rúbrica con puntaje mínimo 60,00, cupo 1 y dos postulaciones con 55,00 y 70,00
- **WHEN** el Coordinador consolida las evaluaciones
- **THEN** la de 70,00 queda DentroDelCorte y la de 55,00 queda marcada BajoPuntajeMinimo sin consumir cupo ni entrar a lista de espera

### Requirement: Ubicar la línea de corte por cupo y presupuesto y detectar casos límite
El sistema MUST consultar cupo, presupuesto y montos estimados al Área 3 (`ICondicionesDelPrograma`) y ubicar la línea de corte acumulando cupo y monto sobre las elegibles, detectando empates (FA-3), presupuesto insuficiente (FA-4) y falta de cupo o presupuesto (FA-5) en el ranking Preliminar con `RankingConsolidado`. (RF-09, HU-20, CA-20.3, CA-20.4, FA-3 a FA-5, RD-80, RD-83, RD-84)

#### Scenario: CA-20.3 Corte por cupo
- **GIVEN** un cupo de 2 y presupuesto suficiente para 4 postulaciones elegibles
- **WHEN** se consolida el ranking
- **THEN** la línea de corte queda después de la posición 2, las posiciones 1 y 2 quedan DentroDelCorte y las posiciones 3 y 4 en ListaDeEspera

#### Scenario: CA-20.4 Corte por presupuesto
- **GIVEN** un cupo de 5, un presupuesto disponible de 3.000,00 y becas estimadas de 1.000,00 cada una para 5 postulaciones elegibles
- **WHEN** se consolida el ranking
- **THEN** la línea de corte queda después de la posición 3 con presupuesto usado 3.000,00 y cupo usado 3

#### Scenario: FA-3 Empate en la línea de corte
- **GIVEN** cupo 2 y tres postulaciones con puntajes 90,00, 80,00 y 80,00
- **WHEN** se consolida el ranking
- **THEN** el sistema registra un caso límite de tipo Empate con las dos postulaciones de 80,00 y 1 cupo en disputa

#### Scenario: FA-4 Presupuesto insuficiente con cupo restante
- **GIVEN** cupo 3, presupuesto disponible 2.500,00 y postulaciones con montos estimados 1.000,00, 1.000,00 y 800,00
- **WHEN** se consolida el ranking
- **THEN** la línea de corte queda en la posición 2, se registra un caso límite de tipo PresupuestoInsuficiente con presupuesto restante 500,00 y la posición 3 queda en ListaDeEspera

#### Scenario: FA-5 Sin cupo ni presupuesto disponible
- **GIVEN** un ciclo con cupo 0 o presupuesto disponible 0,00
- **WHEN** se consolida el ranking
- **THEN** la línea de corte queda en 0, todas las postulaciones elegibles quedan en ListaDeEspera y el ranking incluye la alerta "Sin cupo o presupuesto disponible para otorgar becas en este ciclo"

### Requirement: Consultar y recalcular un ranking Preliminar
El Coordinador responsable MUST poder consultar el ranking del ciclo con su estado, posiciones, discrepancias, monto estimado, ubicación, casos límite, alertas, cupo y presupuesto restantes y si puede emitirse. Mientras esté Preliminar, volver a consolidar MUST recalcularlo con las evaluaciones vigentes, MUST reevaluar las marcas resueltas mediante EvaluacionAdicional y MUST conservar sin reevaluar únicamente las resueltas por DecisionJustificada; si ya está Emitido, MUST rechazarse. (HU-20 paso 7, FA-6, CA-20.7, RD-85, RD-87; HU-21 FA-3)

#### Scenario: FA-6 Recalcular ranking Preliminar
- **GIVEN** un ranking Preliminar existente para el ciclo
- **WHEN** el Coordinador ejecuta nuevamente la consolidación
- **THEN** el ranking Preliminar se recalcula con las condiciones y evaluaciones vigentes y se registra RankingConsolidado

#### Scenario: CA-20.7 Ranking Emitido no se recalcula
- **GIVEN** un ranking Emitido para el ciclo
- **WHEN** el Coordinador intenta recalcular la consolidación
- **THEN** el sistema lo rechaza informando que el ranking ya fue emitido y no puede modificarse

#### Scenario: HU-21 FA-3 Reevaluar tras una EvaluacionAdicional
- **GIVEN** un ranking Preliminar con una discrepancia asociada a EvaluacionAdicional y una nueva evaluación Enviada
- **WHEN** el Coordinador vuelve a consolidar
- **THEN** el sistema calcula nuevamente la discrepancia con todas las evaluaciones Enviadas vigentes
- **AND** marca En discrepancia si el nuevo resultado supera el umbral

#### Scenario: HU-21 FA-3 Conservar una DecisionJustificada
- **GIVEN** un ranking Preliminar con una discrepancia resuelta por DecisionJustificada
- **WHEN** el Coordinador vuelve a consolidar
- **THEN** la resolución justificada se conserva y la postulación no vuelve a quedar pendiente por esa discrepancia
- **AND** no se registra un nuevo DiscrepanciaDetectada para esa postulación

### Requirement: Emitir el ranking definitivo
El Coordinador MUST poder emitir el ranking Preliminar indicando una fecha futura de vigencia de la lista de espera. El sistema MUST bloquear si hay discrepancias o empates en el corte sin resolver (no por `PresupuestoInsuficiente`), dejarlo Emitido e inmutable, conformar atómicamente la `ListaDeEspera` del ciclo y registrar `RankingEmitido`, `ListaDeEsperaConformada` y `PostulacionRechazada` por cada `BajoPuntajeMinimo`. (RF-09, RF-10, RF-29, CA-20.5 a CA-20.7, CA-24.1, FA-2, FA-3, RD-08, RD-84, RD-85, RD-102)

#### Scenario: CA-20.5 Bloqueo por discrepancia sin resolver
- **GIVEN** un ranking Preliminar con una postulación En discrepancia sin resolver
- **WHEN** el Coordinador intenta emitir el ranking
- **THEN** el sistema lo rechaza listando la postulación en discrepancia y el ranking sigue Preliminar

#### Scenario: Bloqueo por empate en la línea de corte sin resolver
- **GIVEN** un ranking Preliminar con un caso límite de Empate sin resolver
- **WHEN** el Coordinador intenta emitir el ranking
- **THEN** el sistema lo rechaza listando las postulaciones empatadas y el ranking sigue Preliminar

#### Scenario: CA-20.6 Emisión válida rechaza postulaciones bajo puntaje mínimo
- **GIVEN** un ranking Preliminar sin discrepancias ni empates pendientes, con una postulación de 85,00 DentroDelCorte, una de 70,00 en ListaDeEspera y una de 55,00 BajoPuntajeMinimo (mínimo 60,00)
- **WHEN** el Coordinador emite el ranking con una fecha de vigencia futura
- **THEN** el ranking queda Emitido y se registra RankingEmitido con seleccionadas, lista de espera y vigencia
- **AND** se conforma la `ListaDeEspera` con la de 70,00 en posición 1 y se registra `ListaDeEsperaConformada`
- **AND** se registra PostulacionRechazada para la postulación de 55,00 y esta no figura en la lista de espera

#### Scenario: PresupuestoInsuficiente sin resolver no bloquea la emisión
- **GIVEN** un ranking Preliminar sin discrepancias ni empates, con un caso límite informativo de PresupuestoInsuficiente
- **WHEN** el Coordinador emite el ranking con una fecha de vigencia futura
- **THEN** el ranking queda Emitido respetando la línea de corte propuesta

### Requirement: Concurrencia, bitácora y acceso del ranking
Solo el Coordinador responsable del programa o, en consulta y casos límite, la Jefatura activa del comité con `amr: otp` MUST acceder al ranking del ciclo; ciclos de otro programa MUST responder 404. Consolidación, emisión y resolución de casos límite MUST consultar puertos externos fuera del bloqueo y serializarse con `FOR UPDATE` sobre el ciclo. Toda operación exitosa MUST ir a la bitácora; los rechazos MUST NOT dejar registro. (RF-35, RF-37, RN-03, RD-46, RD-86, RD-99, RD-101)

#### Scenario: Coordinador de otro programa o sin 2FA
- **GIVEN** un Coordinador que no tiene a cargo el programa o un Coordinador sin verificación en dos pasos
- **WHEN** intenta consolidar, consultar o emitir el ranking
- **THEN** el servidor niega el acceso (403) y no modifica el ranking

#### Scenario: Miembro del comité no accede al ranking del Coordinador
- **GIVEN** un Miembro del comité evaluador autenticado sin jefatura (o cualquier miembro intentando consolidar o emitir)
- **WHEN** intenta consultar, consolidar, emitir o resolver casos límite del ranking
- **THEN** el servidor niega el acceso (403)

#### Scenario: Jefatura activa del comité consulta el ranking Preliminar
- **GIVEN** un miembro activo designado como Jefatura del comité autenticado con `amr: otp`
- **WHEN** consulta `GET /ranking` del ciclo de su programa
- **THEN** recibe el ranking con sus posiciones y casos límite pendientes, pero no puede consolidar ni emitir

#### Scenario: Bitácora atómica de emisión y rechazo limpio
- **GIVEN** un ranking Preliminar con una discrepancia sin resolver
- **WHEN** el Coordinador intenta emitirlo
- **THEN** no se registra ningún evento en la bitácora

### Requirement: Conformar la lista de espera al emitir el ranking
Al emitirse el ranking, el sistema MUST conformar la lista de espera del ciclo en la misma transacción con las postulaciones elegibles bajo el corte en posiciones `1, 2, 3…`, conservando su estado `En evaluación`, y MUST registrar `ListaDeEsperaConformada` en bitácora y outbox con cada posición y la vigencia para notificar a cada postulante. (RF-10, CA-24.1, CA-24.2, CA-24.6, RD-102)

#### Scenario: CA-24.1 Conformación ordenada
- **GIVEN** un ranking Preliminar con línea de corte en la posición 10 y 6 postulaciones debajo sobre el puntaje mínimo
- **WHEN** el Coordinador emite el ranking con una fecha de vigencia futura
- **THEN** la lista de espera del ciclo se conforma con esas 6 postulaciones en posiciones 1 a 6
- **AND** se registra `ListaDeEsperaConformada` en bitácora y outbox en la misma transacción

#### Scenario: CA-24.2 La postulación sigue En evaluación
- **GIVEN** una postulación registrada en la lista de espera tras emitirse el ranking
- **WHEN** se consulta su estado en el contexto de Postulaciones o Evaluación
- **THEN** sigue `En evaluación` sin cambios de estado ni eventos hacia Postulaciones

#### Scenario: CA-24.6 Notificación al postulante en outbox
- **GIVEN** un ranking emitido con postulaciones en lista de espera y vigencia al 2026-12-30
- **WHEN** se confirma la emisión
- **THEN** `ListaDeEsperaConformada` en el outbox incluye cada postulante con su posición y la vigencia 2026-12-30

#### Scenario: Emisión sin postulaciones en lista de espera
- **GIVEN** un ranking emitido donde todas las postulaciones elegibles quedaron dentro del corte o bajo el mínimo
- **WHEN** se emite el ranking
- **THEN** se conforma la lista de espera vacía con su vigencia y `ListaDeEsperaConformada` registra 0 entradas

### Requirement: Proponer siguiente postulante al liberarse cupo y presupuesto
Al recibirse una liberación de cupo (`OfertaRechazada`, `OfertaExpirada`, `BecaRevocada`) sobre una lista vigente y abierta, el sistema MUST buscar la primera entrada `EnEspera` cuyo monto quepa en el presupuesto liberado, marcarla `Propuesta` sin emitir oferta ni saltar entradas pendientes, y registrar `PostulanteDeListaDeEsperaPropuesto`. (RF-10, RF-16, D-06, CA-24.3 a CA-24.5, FA-5, RD-103)

#### Scenario: CA-24.3 Propuesta de la primera entrada
- **GIVEN** una lista vigente con la primera entrada `EnEspera` de monto 1.000,00
- **WHEN** expira una oferta y libera 1.000,00
- **THEN** la primera entrada queda en estado `Propuesta` y se registra `PostulanteDeListaDeEsperaPropuesto` en bitácora y outbox para el Coordinador

#### Scenario: CA-24.4 Salta la que no cabe en el presupuesto liberado
- **GIVEN** una lista vigente con posición 1 (`EnEspera`, monto 1.000,00) y posición 2 (`EnEspera`, monto 700,00)
- **WHEN** se libera un cupo con presupuesto de 800,00
- **THEN** la posición 1 permanece `EnEspera`, la posición 2 pasa a `Propuesta` y se registra `PostulanteDeListaDeEsperaPropuesto` para la posición 2

#### Scenario: CA-24.5 y FA-5 Sin autoasignación ni salto automático
- **GIVEN** una entrada marcada `Propuesta` cuyo Coordinador aún no emite carta ni decide en Área 3
- **WHEN** llega una segunda liberación o se consulta la lista
- **THEN** la entrada propuesta sigue visible como `Propuesta`
- **AND** no se emite oferta automática y la siguiente liberación solo evalúa entradas en estado `EnEspera`

### Requirement: Casos alternos de lista vacía, monto insuficiente y lista vencida
Si al liberarse cupo no existen entradas `EnEspera`, el sistema MUST registrar `CupoReintegradoPorListaVacia` para informar al Coordinador. Si ninguna entrada `EnEspera` cabe en el presupuesto liberado, MUST registrar `PresupuestoLiberadoInsuficienteParaListaDeEspera` con ambos montos. Si llegó la fecha de vigencia (`hoy >= Vigencia.Hasta`) o la lista está cerrada, MUST NOT proponer a nadie. (FA-1 a FA-3, RD-105)

#### Scenario: FA-1 Lista vacía reintegra cupo y presupuesto
- **GIVEN** una lista de espera vigente sin entradas en estado `EnEspera`
- **WHEN** se libera un cupo con presupuesto de 1.000,00
- **THEN** no se propone a nadie y se registra `CupoReintegradoPorListaVacia` con el monto liberado en bitácora y outbox

#### Scenario: FA-2 Ninguna postulación cabe en el monto liberado
- **GIVEN** una lista vigente cuya primera entrada `EnEspera` tiene monto 1.000,00
- **WHEN** se libera un cupo con presupuesto de 800,00
- **THEN** ninguna entrada cambia a `Propuesta` y se registra `PresupuestoLiberadoInsuficienteParaListaDeEspera` indicando 800,00 liberados y 1.000,00 de la primera

#### Scenario: FA-3 Lista vencida no propone a nadie
- **GIVEN** una lista de espera cuya fecha de vigencia ya llegó o venció (`hoy >= Vigencia.Hasta`) o que ya está cerrada
- **WHEN** llega una liberación de cupo y presupuesto
- **THEN** el sistema no propone ninguna postulación ni emite eventos de propuesta

### Requirement: Retirar postulación de la lista al emitirse la oferta
Al recibirse `OfertaEmitida` desde Área 3 para una postulación de la lista, el sistema MUST marcar su entrada como `Llamada`, retirándola de las pendientes y conservando el orden relativo y posiciones de las demás. Si la postulación no figura en la lista o ya estaba `Llamada`, MUST terminar de forma idempotente sin error. (HU-24 paso 7, RD-104)

#### Scenario: Postulación propuesta sale al emitirse su oferta
- **GIVEN** una lista con posición 1 (`EnEspera`), posición 2 (`Propuesta`) y posición 3 (`EnEspera`)
- **WHEN** el Área 3 notifica `OfertaEmitida` para la posición 2
- **THEN** la posición 2 pasa a estado `Llamada`
- **AND** las posiciones 1 y 3 permanecen `EnEspera` conservando su orden relativo

#### Scenario: Oferta emitida de postulación fuera de la lista
- **GIVEN** una lista conformada y un evento `OfertaEmitida` de una postulación ya seleccionada dentro del corte
- **WHEN** se procesa el evento
- **THEN** no se modifica ninguna entrada de la lista y el evento queda registrado como procesado

### Requirement: Consulta, seguridad, idempotencia y concurrencia de la lista de espera
Solo el Coordinador responsable con JWT y `amr: otp` MUST poder consultar la lista (`FA-4`: posición, postulante, puntaje, monto, estado y vigencia). Los endpoints de integración MUST exigir rol autorizado; los eventos MUST ser idempotentes por `EventoId` y serializarse con `FOR UPDATE` sobre el ciclo, sin revertirse ante fallo del outbox. (RF-35, RF-37, RN-03, RD-106, RD-107)

#### Scenario: FA-4 Consulta de la lista de espera
- **GIVEN** una lista de espera conformada para el ciclo de un programa
- **WHEN** el Coordinador responsable autenticado con `amr: otp` consulta la lista de espera
- **THEN** recibe la fecha de vigencia, si está vigente o cerrada, y cada entrada con posición, postulante, puntaje consolidado, monto estimado y estado

#### Scenario: Acceso restringido al Coordinador responsable con 2FA
- **GIVEN** un Coordinador de otro programa, un miembro del comité o un usuario sin `amr: otp`
- **WHEN** intenta consultar `GET /lista-de-espera`
- **THEN** el servidor responde 403 o 404 según el alcance sin exponer entradas

#### Scenario: Evento duplicado es idempotente
- **GIVEN** un evento de liberación de cupo ya procesado con el mismo `EventoId`
- **WHEN** el evento vuelve a recibirse por redespacho HTTP o mensajería
- **THEN** no se propone una segunda postulación ni se duplican registros en bitácora ni outbox

#### Scenario: Dos liberaciones simultáneas no proponen la misma postulación
- **GIVEN** una lista con entradas 1 y 2 de monto 1.000,00 cada una y dos eventos distintos de liberación de 1.000,00 ejecutándose al mismo tiempo
- **WHEN** ambos comandos se procesan en paralelo
- **THEN** cada liberación propone una postulación distinta (primero la 1 y luego la 2), sin proponer dos veces la misma

### Requirement: Calcular la discrepancia entre evaluadores
Durante la consolidación, el sistema MUST calcular para cada postulación En evaluación la diferencia entre el mayor y el menor puntaje de sus evaluaciones Enviadas, excluir las Anuladas y expresar el resultado con dos decimales. Con una sola evaluación MUST NOT calcular discrepancia. (RF-09, HU-21 pasos 1 y 2, FA-2, RD-07)

#### Scenario: CA-21.3 Tres evaluaciones
- **GIVEN** una postulación con evaluaciones Enviadas de 70,00, 75,00 y 95,00 y un umbral de 20,00
- **WHEN** se consolida el ciclo
- **THEN** la discrepancia calculada es 25,00

#### Scenario: FA-2 Una sola evaluación por excepción de evaluador único
- **GIVEN** una postulación con excepción de evaluador único y una sola evaluación Enviada
- **WHEN** se consolida el ciclo
- **THEN** no hay discrepancia que medir y la consolidación continúa con la siguiente postulación

#### Scenario: Las evaluaciones Anuladas no participan
- **GIVEN** una postulación con evaluaciones Enviadas de 85,00 y 60,00 y una evaluación Anulada de 10,00
- **WHEN** se consolida el ciclo
- **THEN** la discrepancia se calcula como 85,00 menos 60,00 y no como 85,00 menos 10,00

### Requirement: Marcar En discrepancia al superar el umbral
El sistema MUST marcar En discrepancia y guardar la discrepancia calculada solo cuando esta supere estrictamente el umbral de la rúbrica del ciclo. Una diferencia menor o igual al umbral MUST NOT producir la marca. La consulta del ranking MUST exponer la marca derivada como EnDiscrepancia. (RF-09, HU-21 paso 3, FA-1, CA-21.1 a CA-21.3, RD-90)

#### Scenario: CA-21.1 Supera el umbral
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 85,00 y 60,00
- **WHEN** se consolida el ciclo
- **THEN** la postulación queda En discrepancia con discrepancia 25,00 y EnDiscrepancia verdadero

#### Scenario: CA-21.2 Igual al umbral
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 80,00 y 60,00
- **WHEN** se consolida el ciclo
- **THEN** la postulación no queda En discrepancia y EnDiscrepancia es falso

#### Scenario: CA-21.3 Se usa el rango completo de puntajes
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 70,00, 75,00 y 95,00
- **WHEN** se consolida el ciclo
- **THEN** la postulación queda En discrepancia con discrepancia 25,00

### Requirement: En discrepancia es una marca y no un estado
En discrepancia MUST ser una marca derivada de la posición del ranking y MUST NOT cambiar el estado de la postulación, que permanece En evaluación. Una postulación con discrepancia sin resolver MUST NOT quedar en un ranking Emitido. (HU-21 CA-21.5 y postcondiciones, RN-09, RD-90)

#### Scenario: CA-21.5 La postulación conserva su estado
- **GIVEN** una postulación En evaluación cuya posición quedó En discrepancia
- **WHEN** se consultan la marca y el estado de la postulación
- **THEN** la posición aparece En discrepancia
- **AND** la postulación sigue En evaluación

#### Scenario: Discrepancia pendiente bloquea la emisión
- **GIVEN** un ranking Preliminar con una postulación En discrepancia sin resolver
- **WHEN** el Coordinador intenta emitir el ranking
- **THEN** el sistema lo rechaza y el ranking permanece Preliminar

### Requirement: Bitácora de cada discrepancia detectada
Por cada postulación marcada, el sistema MUST registrar DiscrepanciaDetectada con postulación, puntajes considerados, discrepancia y umbral, en la misma transacción que la consolidación. Una postulación no marcada o una consolidación rechazada MUST NOT generar ese registro. (RN-03, RF-35, HU-21 paso 4 y Bitácora)

#### Scenario: Registro completo de la discrepancia
- **GIVEN** un umbral de 20,00 y evaluaciones Enviadas de 85,00 y 60,00
- **WHEN** se confirma la consolidación
- **THEN** la bitácora contiene DiscrepanciaDetectada con la postulación, los puntajes 85,00 y 60,00, discrepancia 25,00 y umbral 20,00

#### Scenario: Sin marca no hay registro de detección
- **GIVEN** una postulación cuya discrepancia es igual al umbral
- **WHEN** se confirma la consolidación
- **THEN** no se registra DiscrepanciaDetectada para esa postulación

#### Scenario: La bitácora y la marca son atómicas
- **GIVEN** una consolidación que detecta una discrepancia
- **WHEN** el registro en bitácora no puede confirmarse
- **THEN** la consolidación tampoco se confirma

### Requirement: Resumen de discrepancias de cada consolidación
Al terminar una consolidación exitosa, RankingConsolidado MUST incluir la lista de discrepancias pendientes detectadas en esa ejecución, con postulación, nombre, discrepancia y umbral, o una lista vacía si no hay ninguna, sin notas ni puntajes individuales. Los mensajes anteriores sin ese resumen o con el campo nulo MUST interpretarse con lista vacía. (HU-21 paso 5, RD-88, RD-89)

#### Scenario: Resumen con dos postulaciones
- **GIVEN** una consolidación que marca dos postulaciones
- **WHEN** se registra RankingConsolidado
- **THEN** su resumen contiene ambas postulaciones con la discrepancia y el umbral de cada una

#### Scenario: Resumen sin discrepancias
- **GIVEN** una consolidación sin postulaciones En discrepancia
- **WHEN** se registra RankingConsolidado
- **THEN** su resumen de discrepancias está vacío

#### Scenario: Mensaje anterior sin resumen o con campo nulo
- **GIVEN** un RankingConsolidado publicado antes de incorporar el resumen o con `"discrepancias": null`
- **WHEN** se deserializa el mensaje
- **THEN** la propiedad Discrepancias es una lista vacía no nula

### Requirement: Una alerta al Coordinador por consolidación
Al terminar una consolidación con discrepancias pendientes, el sistema MUST publicar en el outbox un único evento RankingConsolidado con la lista completa para alertar en segundo plano al Coordinador; sin pendientes, MUST publicar la lista vacía. Una falla temporal del outbox MUST NOT revertir la consolidación ni las marcas, conservando el mensaje para reintento. (HU-21 paso 5, CA-21.4, RF-29, D-A2-09, RD-88)

#### Scenario: CA-21.4 Una alerta con ambas postulaciones
- **GIVEN** una consolidación que marca dos postulaciones
- **WHEN** termina la consolidación
- **THEN** el outbox registra un único evento RankingConsolidado cuya lista Discrepancias contiene ambas postulaciones con su discrepancia y el umbral

#### Scenario: Consolidación sin discrepancias
- **GIVEN** una consolidación sin discrepancias pendientes
- **WHEN** termina la consolidación
- **THEN** el outbox registra RankingConsolidado con la lista Discrepancias vacía

#### Scenario: Falla de entrega sin reversión
- **GIVEN** una consolidación confirmada con discrepancias en bitácora y outbox
- **WHEN** falla temporalmente el despacho del outbox hacia Comunicaciones
- **THEN** la consolidación, las marcas y la bitácora permanecen guardadas
- **AND** el mensaje en outbox se conserva pendiente para reintento sin duplicar el evento de origen

### Requirement: Consulta de la discrepancia y sus opciones
El Coordinador responsable MUST poder consultar una postulación En discrepancia con sus evaluaciones Enviadas, evaluadores, puntuaciones, comentarios, puntajes y consolidado. La consulta MUST indicar la fecha límite de una adicional pendiente y los miembros elegibles; si no hay ninguno, MUST ofrecer solo confirmar el puntaje o incorporar un miembro (HU-14). (HU-22 paso 1, FA-3)

#### Scenario: El Coordinador revisa las evaluaciones
- **GIVEN** un ranking Preliminar con una postulación En discrepancia y evaluaciones Enviadas de 85,00 y 60,00 con comentarios
- **WHEN** el Coordinador abre la discrepancia
- **THEN** ve ambas evaluaciones con evaluador, puntuaciones, comentarios y puntaje, el consolidado 72,50 y las dos formas de resolución disponibles

#### Scenario: FA-3 Sin miembros disponibles
- **GIVEN** una postulación En discrepancia cuyos miembros activos ya la evaluaron o tienen conflicto con el postulante
- **WHEN** el Coordinador abre la discrepancia
- **THEN** la lista de miembros elegibles está vacía
- **AND** solo se le ofrece confirmar el puntaje con justificación o incorporar un miembro mediante HU-14

### Requirement: Solicitud de una evaluación adicional
Con la postulación En discrepancia y el ranking Preliminar, el Coordinador MUST poder elegir un miembro activo que no tenga conflicto ni ninguna evaluación previa de esa postulación y fijar una fecha límite futura. El sistema MUST crear una evaluación Asignada, registrar `EvaluacionAdicionalSolicitada` y publicar el aviso al miembro con esa fecha. (RN-02, RN-03, HU-22 pasos 2 y 3)

#### Scenario: Solicitud válida con revisión Cerrada
- **GIVEN** una postulación En discrepancia, el ranking Preliminar y un tercer miembro activo sin conflicto ni evaluación previa
- **WHEN** el Coordinador solicita una adicional con fecha límite futura
- **THEN** la evaluación queda Asignada sin reabrir la revisión ni cambiar su fecha límite
- **AND** se registra `EvaluacionAdicionalSolicitada` y se publica el aviso al miembro con la fecha límite propia

#### Scenario: Miembro no elegible
- **GIVEN** un miembro inactivo, con conflicto o con una evaluación previa de la postulación, incluida una Anulada
- **WHEN** se solicita directamente una adicional para ese miembro
- **THEN** el servidor rechaza la solicitud y no crea evaluación, bitácora ni aviso

#### Scenario: Fecha límite no futura
- **GIVEN** un miembro elegible
- **WHEN** el Coordinador fija una fecha límite anterior o igual al momento actual
- **THEN** la solicitud se rechaza sin crear la evaluación

### Requirement: Resolución mediante una evaluación adicional
Al enviarse a tiempo la adicional asignada, el sistema MUST incluir su puntaje con todas las demás evaluaciones Enviadas, recalcular el consolidado y el ranking Preliminar, quitar entonces la marca y registrar `DiscrepanciaResuelta` con forma `EvaluacionAdicional`. Una consolidación posterior MUST reevaluar esa resolución conforme a RD-87. (HU-22 paso 5, CA-22.1, RD-92)

#### Scenario: CA-22.1 Evaluación adicional
- **GIVEN** una postulación con evaluaciones Enviadas de 85,00 y 60,00, umbral 20,00 y marca En discrepancia
- **WHEN** el tercer evaluador envía a tiempo su evaluación adicional con puntaje 70,00
- **THEN** el consolidado es 71,67, la marca se quita y el ranking sigue Preliminar recalculado
- **AND** se registra `DiscrepanciaResuelta` con forma `EvaluacionAdicional`

#### Scenario: RD-92 La diferencia restante no impide la resolución inmediata
- **GIVEN** el caso CA-22.1, cuya diferencia entre 85,00 y 60,00 sigue siendo 25,00 tras la adicional
- **WHEN** termina el envío que resuelve
- **THEN** la posición queda con `EnDiscrepancia` falso y forma `EvaluacionAdicional`, aunque 25,00 supere el umbral

#### Scenario: Una consolidación posterior reevalúa
- **GIVEN** la discrepancia anterior ya resuelta mediante `EvaluacionAdicional`
- **WHEN** el Coordinador ejecuta después otra consolidación con los mismos tres puntajes y umbral 20,00
- **THEN** la discrepancia de 25,00 vuelve a quedar pendiente conforme a HU-21 FA-3

### Requirement: Confirmación del puntaje con decisión justificada
El Coordinador MUST poder confirmar el consolidado de una postulación En discrepancia con una justificación no vacía. El sistema MUST quitar la marca sin cambiar el consolidado ni las evaluaciones y registrar `DiscrepanciaResuelta` con forma `DecisionJustificada` y la justificación; recálculos posteriores MUST conservarla. (RN-03, HU-22 FA-1, CA-22.2)

#### Scenario: CA-22.2 y FA-1 Decisión justificada
- **GIVEN** una postulación En discrepancia con consolidado 72,50
- **WHEN** el Coordinador confirma con la justificación "Los comentarios explican la diferencia de criterio"
- **THEN** la marca se quita, el consolidado sigue siendo 72,50 y las evaluaciones no cambian
- **AND** la bitácora contiene `DiscrepanciaResuelta`, la forma `DecisionJustificada` y esa justificación

#### Scenario: CA-22.3 y FA-2 Sin justificación
- **GIVEN** una postulación En discrepancia
- **WHEN** el Coordinador intenta confirmar sin justificación o con solo espacios
- **THEN** el sistema no resuelve, mantiene la marca y no registra `DiscrepanciaResuelta`

### Requirement: Una sola vía de resolución activa por postulación
Mientras una adicional esté Asignada o En borrador y no vencida, el sistema MUST NOT aceptar otra solicitud ni una decisión justificada para la misma postulación. Si vence o queda Anulada, el Coordinador MUST poder elegir nuevamente cualquiera de las dos vías. Solo el envío de esa adicional asignada MUST resolver por esta forma. La exclusión entre vías MUST validarse de forma atómica por ciclo. (RD-93)

#### Scenario: Solicitud o confirmación con una adicional vigente
- **GIVEN** una postulación con una adicional Asignada cuya fecha límite no venció
- **WHEN** el Coordinador pide otra adicional o intenta confirmar el puntaje
- **THEN** el sistema rechaza la operación y conserva la adicional y la marca actuales

#### Scenario: Conflicto declarado por el evaluador adicional
- **GIVEN** una adicional Asignada
- **WHEN** su evaluador declara conflicto antes de enviarla
- **THEN** la adicional queda Anulada, la marca sigue y no se registra `DiscrepanciaResuelta`
- **AND** el Coordinador puede pedir otra adicional o confirmar con justificación

#### Scenario: Dos solicitudes simultáneas con evaluadores distintos
- **GIVEN** dos solicitudes de evaluación adicional para la misma postulación En discrepancia, cada una con un evaluador elegible distinto
- **WHEN** se procesan al mismo tiempo
- **THEN** solo una crea la adicional y la otra informa que el caso fue modificado

### Requirement: Evaluaciones Enviadas intocables al resolver
El sistema MUST NOT permitir modificar, excluir del consolidado ni descartar evaluaciones Enviadas para resolver una discrepancia, por ningún actor ni vía. Toda resolución MUST conservar sus notas, comentarios, puntaje e historial. (RN-03, HU-22 requisito OpenSpec, FA-5, CA-22.4)

#### Scenario: CA-22.4 y FA-5 Intento de modificación
- **GIVEN** una evaluación Enviada de una postulación En discrepancia
- **WHEN** el Coordinador intenta cambiar sus notas, comentarios o puntaje
- **THEN** el sistema lo rechaza y la evaluación conserva íntegramente su contenido

#### Scenario: Intento de exclusión o descarte
- **GIVEN** evaluaciones Enviadas de 85,00 y 60,00
- **WHEN** el Coordinador intenta excluir una para eliminar la discrepancia o alterar el consolidado
- **THEN** el sistema lo rechaza y ambas siguen contando en el consolidado y en la discrepancia

### Requirement: Expediente del evaluador adicional sin antecedentes de puntuación
Al abrir una adicional, el miembro MUST recibir el expediente y la rúbrica sin puntuaciones, comentarios ni puntajes de evaluaciones anteriores. Esta ceguera MUST aplicarse en el servidor y mantenerse después de su propio envío. (RN-02, RN-08, HU-22 paso 4, CA-22.5)

#### Scenario: CA-22.5 Evaluador adicional ciego
- **GIVEN** una adicional Asignada y dos evaluaciones anteriores Enviadas con puntuaciones y comentarios
- **WHEN** el miembro declara sin conflicto y abre el expediente
- **THEN** ve el expediente, la rúbrica y únicamente sus propias notas
- **AND** no recibe puntuaciones, comentarios ni puntajes anteriores

### Requirement: Vencimiento de la evaluación adicional
Si una adicional no está Enviada al vencer su fecha límite, un proceso programado MUST avisar una sola vez al Coordinador. La marca MUST conservarse y el ranking MUST NOT poder emitirse; el sistema MUST NOT reabrir la revisión ni cambiar el estado de la evaluación a uno distinto de los oficiales. (HU-22 FA-4, RF-26, RD-94)

#### Scenario: FA-4 La adicional no llega a tiempo
- **GIVEN** una adicional Asignada o En borrador cuya fecha límite venció
- **WHEN** se ejecuta el proceso programado
- **THEN** el Coordinador recibe un único aviso con la postulación y la fecha vencida
- **AND** la marca sigue, el ranking permanece Preliminar y no puede emitirse
- **AND** el Coordinador puede pedir otra adicional o confirmar con justificación

#### Scenario: El aviso de vencimiento no se repite
- **GIVEN** una adicional cuyo vencimiento ya fue notificado
- **WHEN** el proceso vuelve a ejecutarse
- **THEN** no publica otro aviso para esa evaluación

#### Scenario: Adicional enviada a tiempo
- **GIVEN** una adicional Enviada antes de su fecha límite
- **WHEN** el proceso se ejecuta después de esa fecha
- **THEN** no se publica aviso de vencimiento

### Requirement: Precondiciones y acceso a la resolución
Solo el Coordinador responsable con JWT, rol y 2FA MUST consultar y resolver. Ambas vías exigen postulación En discrepancia, ranking Preliminar y ausencia de conflicto del Coordinador con el postulante. El servidor MUST rechazar cualquier otro caso sin efectos; un ciclo de otro programa MUST tratarse como inexistente. (RN-02, RF-37, HU-22 precondiciones)

#### Scenario: Ranking no Preliminar o postulación sin marca
- **GIVEN** un ranking Emitido o una postulación que no está En discrepancia
- **WHEN** el Coordinador intenta pedir una adicional o confirmar el puntaje
- **THEN** el sistema rechaza la operación sin crear evaluaciones ni registros

#### Scenario: Coordinador con conflicto
- **GIVEN** un Coordinador responsable que declaró conflicto con el postulante
- **WHEN** intenta pedir una adicional o confirmar el puntaje
- **THEN** se le niega la decisión y la discrepancia permanece sin cambios

#### Scenario: Acceso fuera de alcance o sin segundo factor
- **GIVEN** un Coordinador de otro programa, un usuario sin rol de Coordinador o sin 2FA
- **WHEN** intenta consultar o resolver la discrepancia
- **THEN** recibe acceso denegado o recurso no encontrado, según el alcance, sin revelar datos ni producir cambios

### Requirement: Atomicidad de bitácora, ranking y avisos
`EvaluacionAdicionalSolicitada` y `DiscrepanciaResuelta` MUST guardarse en bitácora con actor, fecha y datos de la resolución, en la misma transacción que su cambio. Los avisos MUST salir por outbox sin revertir el negocio si falla su entrega. Un rechazo MUST NOT dejar registros, y el resumen final MUST NOT alertar discrepancias ya resueltas. (RN-03, RF-35, RD-95)

#### Scenario: Falla de bitácora al resolver
- **GIVEN** una resolución válida por cualquiera de las dos formas
- **WHEN** no puede confirmarse la bitácora
- **THEN** tampoco se confirman la resolución, la evaluación adicional ni el recálculo del ranking

#### Scenario: Operación rechazada sin rastro
- **GIVEN** una confirmación sin justificación o una solicitud con miembro no elegible
- **WHEN** termina la operación
- **THEN** no se registra `EvaluacionAdicionalSolicitada` ni `DiscrepanciaResuelta` y no se publica aviso

#### Scenario: Falla temporal de entrega del aviso
- **GIVEN** una solicitud de adicional confirmada con su bitácora y outbox
- **WHEN** falla temporalmente la entrega al servicio de notificaciones
- **THEN** la evaluación Asignada y la bitácora permanecen guardadas y el mensaje se conserva para reintento

#### Scenario: RD-95 Resumen final sin alerta de una discrepancia resuelta
- **GIVEN** una adicional cuyo puntaje mantiene la diferencia por encima del umbral
- **WHEN** el envío recalcula y resuelve la discrepancia en la misma operación
- **THEN** el evento de ranking recalculado no incluye esa postulación como discrepancia pendiente de alertar

### Requirement: Consulta del caso límite y sus opciones
El Coordinador responsable o la Jefatura activa del comité MUST poder consultar el detalle de un caso límite del ranking Preliminar. En `Empate` MUST mostrar las postulaciones empatadas, su puntaje, evaluaciones con comentarios, monto y los `N` cupos en disputa; en `PresupuestoInsuficiente` MUST mostrar la que no cabe, presupuesto restante y las siguientes cuyo monto sí cabe. Si el decisor tiene conflicto con algún involucrado MUST negar el acceso. (HU-23 paso 2, FA-1, FA-4, RD-100)

#### Scenario: Consulta de empate en la línea de corte
- **GIVEN** un ranking Preliminar con un caso límite `Empate` entre 3 postulaciones de 78,50 y 1 cupo en disputa
- **WHEN** el Coordinador responsable o la Jefatura sin conflictos abre el caso límite
- **THEN** ve las 3 postulaciones empatadas con su puntaje consolidado, evaluaciones Enviadas con comentarios, monto estimado y `N = 1` cupo en disputa

#### Scenario: FA-1 Consulta de presupuesto insuficiente
- **GIVEN** un ranking Preliminar con `PresupuestoInsuficiente` (presupuesto restante 800,00, siguiente postulación de 1.000,00 y otra posterior de 700,00)
- **WHEN** el decisor consulta el caso límite
- **THEN** ve la postulación de 1.000,00 que no cabe, el presupuesto restante de 800,00 y la candidata posterior de 700,00 que sí cabe

#### Scenario: FA-4 Consulta negada por conflicto de interés del decisor
- **GIVEN** un caso límite en que el decisor tiene conflicto declarado con al menos uno de los postulantes involucrados
- **WHEN** intenta consultar o resolver ese caso límite
- **THEN** el servidor le niega el acceso para que decida el otro rol (Coordinador o Jefatura)

### Requirement: Resolver empate en la línea de corte
En `Empate` con `M` postulaciones y `N` cupos en disputa, el decisor MUST seleccionar exactamente `N` involucradas con justificación no vacía por cada una y dentro del presupuesto restante. Las seleccionadas MUST pasar a `DentroDelCorte`, las demás encabezar `ListaDeEspera` en el orden indicado y actualizarse `LineaDeCorte`. Sin justificación MUST responder `"Es obligatorio justificar la decisión final"`. (RF-10, CA-23.1 a CA-23.3, FA-2, FA-3, FA-5, RD-96, RD-98)

#### Scenario: CA-23.1 Empate resuelto
- **GIVEN** 3 postulantes empatados con 78,50, montos dentro del presupuesto restante y 1 cupo en disputa
- **WHEN** el Coordinador selecciona 1 postulación con justificación e indica el orden de las otras dos para lista de espera
- **THEN** la seleccionada queda en `DentroDelCorte`, las otras dos encabezan `ListaDeEspera` en ese orden y el caso queda resuelto

#### Scenario: CA-23.2 y FA-2 Cantidad distinta de N
- **GIVEN** un empate con 1 cupo en disputa
- **WHEN** el decisor intenta seleccionar 0 o 2 postulaciones
- **THEN** el sistema rechaza la operación sin guardar ni resolver el caso

#### Scenario: CA-23.3 y FA-3 Justificación vacía
- **GIVEN** un empate con 1 cupo en disputa
- **WHEN** el decisor selecciona 1 postulación sin justificación o con solo espacios
- **THEN** el sistema la rechaza con el mensaje `"Es obligatorio justificar la decisión final"` y no guarda cambios

#### Scenario: FA-5 Selección excede el presupuesto restante
- **GIVEN** un empate con 2 cupos en disputa, presupuesto restante de 1.500,00 y postulantes empatados de 1.000,00 y 900,00
- **WHEN** el decisor intenta confirmar una selección cuya suma supera 1.500,00
- **THEN** el sistema rechaza la selección indicando el presupuesto restante de 1.500,00

### Requirement: Resolver caso límite por presupuesto insuficiente
En `PresupuestoInsuficiente`, el decisor MUST poder dejar el cupo sin asignar con justificación obligatoria, o seleccionar una o más postulaciones posteriores de `ListaDeEspera` que quepan en el cupo y presupuesto restantes con justificación por cada una. La postulación que no cupo MUST quedar primera en `ListaDeEspera` y las seleccionadas pasar a `DentroDelCorte`. (RF-10, FA-1, CA-23.4, FA-3, FA-5, RD-97, RD-98)

#### Scenario: CA-23.4 Seleccionar postulación posterior que cabe
- **GIVEN** 1 cupo restante, presupuesto restante de 800,00, siguiente postulación de 1.000,00 y una posterior en lista de espera de 700,00
- **WHEN** la Jefatura elige la de 700,00 con justificación
- **THEN** la de 700,00 queda en `DentroDelCorte`, la de 1.000,00 queda primera en `ListaDeEspera` y se actualiza `LineaDeCorte`

#### Scenario: FA-1 Dejar el cupo sin asignar con justificación
- **GIVEN** un caso de `PresupuestoInsuficiente`
- **WHEN** el decisor elige dejar el cupo sin asignar con una justificación no vacía
- **THEN** el caso queda resuelto sin agregar seleccionados y la postulación que no cupo queda primera en `ListaDeEspera`

#### Scenario: FA-5 Selección posterior excede el presupuesto restante
- **GIVEN** un presupuesto restante de 800,00 y una postulación posterior de 900,00
- **WHEN** el decisor intenta seleccionarla para resolver el caso
- **THEN** el sistema la rechaza indicando el presupuesto restante disponible

### Requirement: Autorización de Coordinador o Jefatura y conflicto de interés
Solo el Coordinador responsable del programa o el miembro activo designado como Jefatura del comité del programa, con JWT y verificación en dos pasos (`amr: otp`), MUST poder resolver casos límite. Un miembro del comité sin jefatura MUST recibir acceso denegado; si el decisor tiene conflicto con algún postulante involucrado o seleccionado MUST rechazarse. (RN-02, RF-37, CA-23.5, FA-4, RD-99, RD-100)

#### Scenario: CA-23.5 Jefatura del comité habilitada
- **GIVEN** un miembro activo designado como Jefatura del comité del programa autenticado con `amr: otp` y sin conflictos
- **WHEN** resuelve un caso límite del ciclo
- **THEN** la decisión se acepta y queda registrada con el rol `JefaturaDelComite`

#### Scenario: CA-23.5 Miembro del comité sin jefatura denegado
- **GIVEN** un miembro del comité que no es la Jefatura designada
- **WHEN** intenta consultar o resolver un caso límite
- **THEN** el servidor le niega el acceso (403) y el caso permanece sin cambios

#### Scenario: FA-4 Conflicto con uno de los involucrados
- **GIVEN** el Coordinador responsable (con conflicto en Área 7) o la Jefatura (con conflicto declarado en el ciclo) respecto a un postulante del caso
- **WHEN** intenta resolver el caso límite
- **THEN** el servidor rechaza la decisión (403) permitiendo que decida el otro rol sin conflicto

### Requirement: Inmutabilidad, concurrencia y bitácora de CasoLimiteResuelto
Solo un caso límite pendiente de un ranking `Preliminar` MUST poder resolverse. Dos resoluciones simultáneas MUST serializarse por ciclo con `FOR UPDATE` (RD-101). Toda resolución exitosa MUST quedar en la bitácora inmutable como `CasoLimiteResuelto` con tipo, decisor, rol, involucradas, seleccionadas y justificaciones en la misma transacción, sin emitir notificaciones; un rechazo MUST NOT dejar registro. (RN-03, RF-35, CA-23.6)

#### Scenario: CA-23.6 Bitácora completa sin notificaciones
- **GIVEN** una resolución válida de un caso límite
- **WHEN** se confirma la operación
- **THEN** la bitácora registra `CasoLimiteResuelto` con tipo, decisor, rol, involucradas, seleccionadas y justificaciones en la misma transacción
- **AND** no se envía ninguna notificación a postulantes ni comité

#### Scenario: Ranking Emitido o caso ya resuelto
- **GIVEN** un caso límite ya resuelto o perteneciente a un ranking `Emitido`
- **WHEN** el decisor intenta resolverlo nuevamente
- **THEN** el sistema lo rechaza sin modificar posiciones ni bitácora

#### Scenario: Resolución simultánea serializada
- **GIVEN** el Coordinador y la Jefatura resolviendo simultáneamente el mismo caso límite
- **WHEN** ambas solicitudes se ejecutan en paralelo
- **THEN** solo una resuelve el caso y la otra es rechazada por caso ya resuelto o concurrencia

#### Scenario: Rechazo sin rastro en bitácora
- **GIVEN** una solicitud rechazada por justificación vacía o conflicto de interés
- **WHEN** termina la operación
- **THEN** no se registra `CasoLimiteResuelto` en la bitácora

### Requirement: Cerrar la lista de espera al llegar la fecha de vigencia
Cuando llega la fecha de vigencia (`hoy >= Vigencia.Hasta`), el proceso programado MUST cerrar la lista de espera y marcar cada postulación pendiente (`EnEspera` o `Propuesta`) como `Rechazada` en la lista. Si la lista está vacía, MUST cerrarla sin cambios ni rechazos; si aún está vigente, MUST NOT cerrarla. (RF-10, RF-26, CA-25.1, FA-1, RD-105, RD-108)

#### Scenario: CA-25.1 Cierre con postulaciones pendientes al llegar la fecha de vigencia
- **GIVEN** una lista de espera abierta con 4 postulaciones pendientes y vigencia hasta `2027-01-15`
- **WHEN** el proceso programado se ejecuta al llegar la fecha `2027-01-15`
- **THEN** la lista queda cerrada (`EstaCerrada = true`) con la fecha y hora de cierre
- **AND** las 4 postulaciones quedan marcadas como `Rechazada` en la lista con el motivo `"No otorgada por falta de cupo o presupuesto"`

#### Scenario: FA-1 Lista vacía se cierra sin emitir rechazos
- **GIVEN** una lista de espera abierta sin entradas pendientes cuyo plazo de vigencia ya llegó
- **WHEN** el proceso programado ejecuta el cierre
- **THEN** la lista queda cerrada y `ListaDeEsperaCerrada` registra `CantidadDeRechazadas = 0` sin emitir eventos `PostulacionRechazada`

#### Scenario: Lista aún vigente no se cierra
- **GIVEN** una lista de espera abierta cuya fecha de vigencia es posterior a la fecha actual (`hoy < Vigencia.Hasta`)
- **WHEN** el proceso programado evalúa las listas pendientes de cierre
- **THEN** la lista permanece abierta (`EstaCerrada = false`), sus entradas no cambian y no se registran eventos de cierre

### Requirement: Preservar postulaciones ya otorgadas y bloquear llamados posteriores
Al cerrar una lista vencida, el sistema MUST conservar intactas las entradas en estado `Llamada` (cuya oferta ya fue emitida u otorgada) y pasar a `Rechazada` solo las pendientes. Una vez cerrada la lista, el sistema MUST NOT proponer nuevas postulaciones ante liberaciones de cupo y MUST mostrarla como `Cerrada` en la consulta. (CA-25.3, CA-25.4, FA-2, RD-108, RD-112)

#### Scenario: CA-25.3 y FA-2 Entradas Llamadas permanecen intactas al cerrar
- **GIVEN** una lista vencida con una entrada en estado `Llamada` (oferta emitida/otorgada) y dos entradas en `EnEspera` o `Propuesta`
- **WHEN** el proceso programado cierra la lista de espera
- **THEN** la entrada `Llamada` conserva su estado y fecha de llamada sin emitir `PostulacionRechazada`
- **AND** únicamente las dos entradas pendientes pasan a `Rechazada`

#### Scenario: CA-25.4 Sin llamados posteriores tras el cierre
- **GIVEN** una lista de espera cerrada
- **WHEN** se recibe posteriormente una liberación de cupo y presupuesto para ese ciclo
- **THEN** el sistema no propone a nadie de la lista y responde `ListaVencidaOCerrada`

#### Scenario: RD-112 Consulta del Coordinador muestra lista cerrada y rechazadas
- **GIVEN** una lista de espera cerrada con entradas `Llamada` y `Rechazada`
- **WHEN** el Coordinador responsable autenticado con `amr: otp` consulta `GET /lista-de-espera`
- **THEN** recibe `Estado = "Cerrada"`, `Entradas` vacío, las `Llamadas` y las `Rechazadas` separadas para trazabilidad

### Requirement: Notificación, bitácora y convergencia a estados finales
El cierre MUST registrar `ListaDeEsperaCerrada` (para aviso resumen al Coordinador) y `PostulacionRechazada` por cada rechazada con el motivo `"No otorgada por falta de cupo o presupuesto"` y actor `Sistema` en bitácora y outbox, sin modificar directamente el agregado de Postulaciones y conservando compatibilidad con HU-20. (CA-25.2, CA-25.5, RN-03, RN-26, RF-29, RF-35, RD-109)

#### Scenario: CA-25.2 y CA-25.5 Bitácora, outbox y no repetición de pendientes
- **GIVEN** una lista vencida con 2 postulaciones pendientes al llegar su fecha de vigencia
- **WHEN** el cierre se confirma en base de datos
- **THEN** en la misma transacción se guardan en bitácora y outbox un `ListaDeEsperaCerrada` (`CantidadDeRechazadas = 2`) y dos `PostulacionRechazada` con motivo `"No otorgada por falta de cupo o presupuesto"` y actor `Sistema`
- **AND** ninguna entrada de esa lista permanece en `EnEspera` ni `Propuesta`

#### Scenario: Compatibilidad retroactiva de PostulacionRechazada con HU-20
- **GIVEN** un evento `PostulacionRechazada` serializado por emisión de ranking bajo puntaje mínimo (HU-20) sin campo `Motivo` explícito
- **WHEN** se deserializa o se emite desde `Ranking.Emitir`
- **THEN** conserva su `PuntajeMinimo` aplicado y recibe un `Motivo` no vacío de puntaje insuficiente sin afectar el flujo de HU-20

### Requirement: Idempotencia, reanudación tras interrupción y concurrencia del cierre
El proceso programado Hangfire MUST cerrar cada ciclo vencido en una transacción independiente tomando `FOR UPDATE` sobre el ciclo y operando como actor `Sistema`. La re-ejecución sobre una lista cerrada o la reanudación tras una interrupción MUST ser idempotentes sin repetir rechazos ni notificaciones ya confirmadas. (FA-3, RF-26, RD-110, RD-111)

#### Scenario: FA-3 Idempotencia y reanudación tras interrupción parcial
- **GIVEN** dos ciclos con lista de espera vencida donde el primer ciclo se cerró y el segundo quedó pendiente tras una interrupción (o con un fallo transitorio del despachador de outbox)
- **WHEN** se reanuda el proceso programado de cierre
- **THEN** el primer ciclo ya cerrado no vuelve a generar `ListaDeEsperaCerrada` ni `PostulacionRechazada`
- **AND** únicamente el ciclo pendiente se cierra y emite sus eventos en bitácora y outbox

#### Scenario: Concurrencia entre cierre automático y retiro por oferta emitida
- **GIVEN** una lista de espera vencida cuya entrada `Propuesta` recibe `OfertaEmitida` al mismo tiempo que corre el proceso programado de cierre
- **WHEN** ambos comandos se ejecutan en paralelo sobre el mismo ciclo
- **THEN** ambos se serializan con `FOR UPDATE` sobre el ciclo sin estados contradictorios: si el retiro gana, la entrada queda `Llamada` y el cierre no la rechaza; si el cierre gana, la entrada pasa a `Rechazada`

### Requirement: Endpoint de salud del microservicio
El microservicio `Ascenso.Evaluacion` MUST exponer `GET /salud` sin requerir autenticación ni revelar secretos ni cadenas de conexión, respondiendo `200 OK` con el identificador del servicio para verificaciones de Docker Compose y del API Gateway.

#### Scenario: Consulta de salud sin token responde 200 OK
- **GIVEN** una solicitud anónima a `GET /salud`
- **WHEN** el microservicio está levantado
- **THEN** responde HTTP `200 OK` indicando estado saludable y nombre del servicio `Ascenso.Evaluacion`
- **AND** no exige token JWT ni expone datos sensibles

### Requirement: Publicación de eventos de integración a múltiples destinos
Al despachar un mensaje del outbox, el publicador HTTP MUST enviar el sobre común del Área 2 por `POST` a cada URL configurada en `EVENTOS_DESTINOS`. Si falta `EVENTOS_DESTINOS`, MUST aceptar `EVALUACION_EVENTOS_DESTINO_URL` como respaldo, y si ningún destino está configurado MUST registrar en el log sin fallar. Si un destino falla, MUST fallar el despacho para reintento en outbox.

#### Scenario: Publicación exitosa a múltiples destinos en EVENTOS_DESTINOS
- **GIVEN** `EVENTOS_DESTINOS` configurado con dos URLs válidas separadas por coma
- **WHEN** el despachador de outbox publica un evento pendiente
- **THEN** envía exactamente un `POST` con el sobre común (`eventoId`, `tipo`, `origen`, `ocurridoEn`, `correlacion`, `contenido`) a cada destino
- **AND** marca el mensaje del outbox como procesado

#### Scenario: Fallo de un destino mantiene el outbox pendiente
- **GIVEN** `EVENTOS_DESTINOS` con dos destinos donde el segundo responde HTTP `500`
- **WHEN** el despachador de outbox intenta publicar el evento
- **THEN** la publicación falla sin marcar `ProcesadoEn`
- **AND** el mensaje permanece pendiente para reintento posterior

#### Scenario: Respaldo con EVALUACION_EVENTOS_DESTINO_URL y modo log
- **GIVEN** `EVENTOS_DESTINOS` vacío y `EVALUACION_EVENTOS_DESTINO_URL` configurada (o ambas vacías)
- **WHEN** arranca el servicio y despacha un evento
- **THEN** usa `EVALUACION_EVENTOS_DESTINO_URL` si existe, o usa el publicador en log cuando ambas están vacías

### Requirement: Receptor estándar de eventos internos entre microservicios
El servicio MUST exponer `POST /internos/eventos` protegido por `PoliticaIntegracionDeEventos` para recibir sobres del Área 2. MUST despachar `OfertaRechazada`, `OfertaExpirada` y `BecaRevocada` hacia `ProponerSiguienteAlLiberarseCupo`, y `OfertaEmitida` hacia `RetirarDeListaDeEsperaAlEmitirOferta` de forma idempotente por `eventoId`, y responder `200 OK` sin error ante duplicados, tipos no manejados o cierres de oferta (`OfertaRechazada` y `OfertaExpirada`) con `montoLiberado` igual a `0` dejando registro en log.

#### Scenario: Autorización estricta del receptor interno
- **GIVEN** una solicitud a `POST /internos/eventos`
- **WHEN** llega sin token JWT, o con un rol distinto de `Integracion`, o como `Coordinador` sin `amr: otp`
- **THEN** responde `401 Unauthorized` si no está autenticado o `403 Forbidden` si no cumple la política `IntegracionDeEventos`

#### Scenario: Enrutamiento de evento de liberación de cupo con sobre común
- **GIVEN** un sobre válido con `tipo` igual a `OfertaExpirada` (o `OfertaRechazada` o `BecaRevocada`) y `contenido` con `cicloId` no vacío y `montoLiberado` positivo
- **WHEN** un cliente con rol `Integracion` envía `POST /internos/eventos`
- **THEN** ejecuta `ProponerSiguienteAlLiberarseCupo` y responde `200 OK`
- **AND** si el mismo `eventoId` vuelve a enviarse, responde `200 OK` de forma idempotente sin repetir la propuesta

#### Scenario: Cierre de oferta sin nueva liberación se ignora con registro informativo
- **GIVEN** una lista de espera vigente y un sobre válido con `tipo` `OfertaRechazada` u `OfertaExpirada`, `cicloId` no vacío y `montoLiberado` igual a `0`
- **WHEN** un cliente autorizado envía `POST /internos/eventos`
- **THEN** responde `200 OK` con `procesado: false` e `ignorado: true`, registra un evento informativo en el log y no avanza la lista de espera

#### Scenario: Identificador vacío o monto negativo en el sobre se rechaza con 400
- **GIVEN** un sobre de `OfertaRechazada` u `OfertaExpirada` con `cicloId` igual a `Guid.Empty` (incluso con `montoLiberado` igual a `0`) o `montoLiberado` negativo, o un sobre de `OfertaEmitida` con `postulacionId` o `cicloId` igual a `Guid.Empty`
- **WHEN** llega a `POST /internos/eventos`
- **THEN** responde `400 Bad Request` sin mutar estado

#### Scenario: Enrutamiento de OfertaEmitida con sobre común
- **GIVEN** un sobre válido con `tipo` igual a `OfertaEmitida` y `contenido` con `cicloId` y `postulacionId` no vacíos
- **WHEN** un cliente autorizado envía `POST /internos/eventos`
- **THEN** ejecuta `RetirarDeListaDeEsperaAlEmitirOferta` y responde `200 OK` retirando la postulación de las pendientes

#### Scenario: Tipo de evento no manejado se ignora con 200 OK
- **GIVEN** un sobre válido con `eventoId` y `tipo` igual a `ProgramaDeBecaAprobado`
- **WHEN** llega a `POST /internos/eventos`
- **THEN** responde `200 OK` indicando que el evento fue ignorado sin error ni mutación de estado
- **AND** si falta `eventoId` o `tipo`, o el `contenido` de un evento manejado es inválido, responde `400 Bad Request`

### Requirement: Avance de lista de espera por liberación efectiva de una oferta

Evaluación MUST procesar `OfertaRechazada` u `OfertaExpirada` con un importe positivo conforme a HU-24 y su idempotencia por `eventoId`. Un importe de cero en esos eventos MUST reconocerse sin avanzar la lista de espera. (RF-10, HU-24 CA-24.3 y CA-24.4, RD-106)

#### Scenario: La oferta se cierra sin liberar cupo

- **GIVEN** una lista de espera vigente
- **WHEN** Evaluación recibe un rechazo o una expiración con `montoLiberado` de cero
- **THEN** confirma la recepción sin proponer otro candidato

### Requirement: Consumo idempotente de UsuarioDesactivado en Evaluación
`Ascenso.Evaluacion` MUST aceptar `UsuarioDesactivado` en `POST /internos/eventos` con JWT de rol `Integracion`, `ServicioInterno` o `Coordinador` con 2FA. Al procesarlo MUST desactivar al usuario en todos sus comités activos (liberando la jefatura si corresponde), anular sus evaluaciones `Asignada` o `EnBorrador` emitiendo `EvaluacionAnulada` y preservar las `Enviada`. (CA-75.5)

#### Scenario: CA-75.5 Desactivación en múltiples comités con evaluaciones pendientes y enviadas
- **GIVEN** un evaluador activo en dos comités (jefatura en uno) con una evaluación `EnBorrador` y otra `Enviada`
- **WHEN** llega `UsuarioDesactivado` con JWT válido y `eventoId` nuevo
- **THEN** queda inactivo en ambos comités y la jefatura queda libre
- **AND** la evaluación `EnBorrador` queda `Anulada` por `MiembroDesactivado` con `EvaluacionAnulada` emitido y la `Enviada` no cambia

#### Scenario: Idempotencia y validación de sobre
- **GIVEN** un evento `UsuarioDesactivado` ya procesado o con `usuarioId` faltante o `Guid.Empty`
- **WHEN** se envía a `POST /internos/eventos`
- **THEN** el duplicado devuelve `200 OK` sin repetir efectos y el inválido devuelve `400 Bad Request`
- **AND** sin JWT la ruta responde `401 Unauthorized`

### Requirement: Documentos de soporte de auditoría en Evaluación
`Ascenso.Evaluacion` MUST exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con rol `Integracion` (y `azp` configurado si existe) para servir `ActaDelComite` (ranking `Emitido` por `cicloId`) y `CasoLimiteDelComite` (caso límite resuelto por `casoLimiteId`) como `application/pdf` sin datos socioeconómicos ni `identificacion` (RD-25).

#### Scenario: Descarga de acta de ranking emitido y caso límite resuelto
- **GIVEN** un ranking `Emitido` y un caso límite resuelto
- **WHEN** Reportería solicita `GET /internos/auditoria/documentos/{documentoId}` con JWT válido
- **THEN** responde `200 OK` con `Content-Type: application/pdf`, `Content-Disposition: attachment` y contenido PDF válido sin datos sensibles

#### Scenario: Errores de acceso, validación y disponibilidad
- **GIVEN** un ranking `Preliminar`, un caso límite pendiente, un id inexistente, `Guid.Empty` o un cliente no autorizado
- **WHEN** se invoca `GET /internos/auditoria/documentos/{documentoId}`
- **THEN** responde `401`/`403` sin autorización válida, `400` para `Guid.Empty` y `404` cuando no existe el documento definitivo

### Requirement: Aceptación del emisor público de Keycloak en despliegue contenedorizado

Cuando se configure el emisor público de Keycloak, Evaluación MUST aceptar tokens cuyo `iss` sea ese
emisor además del emisor interno del realm, manteniendo la validación de firma, audiencia y
vencimiento, y MUST rechazar cualquier otro emisor. (RF-37)

#### Scenario: Token del navegador con emisor público

- **GIVEN** Evaluación en Compose con `EVALUACION_KEYCLOAK_ISSUER=http://localhost:8080/realms/ascenso`
- **WHEN** el portal envía un token del Coordinador emitido por ese emisor público
- **THEN** Evaluación valida el token y responde según el rol y los claims del usuario

#### Scenario: Token de servicio con emisor interno

- **GIVEN** el mismo Evaluación con el emisor público configurado
- **WHEN** Programas envía un token `client_credentials` emitido con el emisor interno del realm
- **THEN** Evaluación acepta el token autenticado para el evento o la consulta de integración

#### Scenario: Token de otro emisor

- **WHEN** llega un token firmado por un emisor distinto al público y al interno configurados
- **THEN** Evaluación responde `401` y no procesa la operación

#### Scenario: Sin emisor público configurado

- **GIVEN** Evaluación sin `EVALUACION_KEYCLOAK_ISSUER`
- **WHEN** se valida un token
- **THEN** solo se acepta el emisor interno del realm, como antes del cambio

### Requirement: Autenticación de servicio hacia Programas para condiciones de otorgamiento
En `HU-20` (`RF-09`, `RF-37`), al consultar `POST /programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento`, Evaluación MUST adjuntar un JWT `Bearer` (`client_credentials` con rol `Integracion`) cuando existan `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET`, o fallar de forma controlada como `CondicionesNoDisponibles`.

#### Scenario: Consulta autenticada de condiciones en modo HTTP real
- **GIVEN** `AREA3_PROGRAMAS_URL` y las credenciales `EVALUACION_PROGRAMAS_CLIENT_ID` y `EVALUACION_PROGRAMAS_CLIENT_SECRET` configuradas
- **WHEN** Evaluación solicita condiciones de otorgamiento para consolidar un ciclo
- **THEN** obtiene un token `client_credentials` en Keycloak sin seguir redirecciones y envía `Authorization: Bearer` al endpoint de Programas

#### Scenario: Credenciales rechazadas o ausentes al solicitar el token
- **GIVEN** `CondicionesDelPrograma:UsarSimulado` en `false` y credenciales inválidas o rechazadas por Keycloak o por Programas (`401`/`403`)
- **WHEN** Evaluación intenta consultar las condiciones del ciclo
- **THEN** devuelve `CondicionesNoDisponibles` sin exponer secretos en logs ni respuestas y sin mutar el ranking

#### Scenario: Modo simulado en Development permanece operativo
- **GIVEN** el entorno `Development` con `CondicionesDelPrograma:UsarSimulado` en `true`
- **WHEN** se consolida un ciclo
- **THEN** el adaptador simulado responde sin requerir Keycloak ni credenciales de Programas

### Requirement: Publicación autenticada de eventos hacia Programas
En `HU-17`, `HU-20` y `HU-24` (`RF-08`, `RF-09`, `RF-10`, `RF-37`), cuando `EVALUACION_PROGRAMAS_EVENTOS_URL` está definida, Evaluación MUST despachar `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto` y `ConflictoDeInteresDeclarado` con JWT `client_credentials`, evitando duplicarlos sin token desde `EVENTOS_DESTINOS` y conservando `eventoId` ante reintentos.

#### Scenario: Entrega autenticada y sin duplicación de destinos hacia Programas
- **GIVEN** `EVALUACION_PROGRAMAS_EVENTOS_URL` configurada con la misma URL incluida también en `EVENTOS_DESTINOS`
- **WHEN** el despachador de outbox procesa `RankingEmitido`, `PostulanteDeListaDeEsperaPropuesto` o `ConflictoDeInteresDeclarado`
- **THEN** envía el sobre exactamente una vez a esa URL con `Authorization: Bearer` y omite su duplicación anónima en `EVENTOS_DESTINOS`

#### Scenario: Fallo de entrega autenticada conserva pendiente el outbox
- **GIVEN** un evento `RankingEmitido` listo para despachar hacia `EVALUACION_PROGRAMAS_EVENTOS_URL`
- **WHEN** Keycloak no entrega token o Programas responde error HTTP (`401`/`5xx`)
- **THEN** el outbox deja `ProcesadoEn` en `null`, incrementa `Intentos` y reintenta el mismo `eventoId` en la siguiente corrida

### Requirement: Propagación de conflictos del comité hacia Postulaciones
En `HU-17` (`RF-08`, `RF-39`), cuando la integración HTTP con Área 1 (`AREA1_CICLOS_URL`) está activa, Evaluación MUST propagar cada `ConflictoDeInteresDeclarado` del comité hacia `POST integracion/eventos/conflictos-de-interes` con sobre común y JWT `ServicioInterno`.

#### Scenario: Envío autenticado de conflicto declarado a Postulaciones
- **GIVEN** un `ConflictoDeInteresDeclarado` registrado en `evaluacion.outbox` y `AREA1_CICLOS_URL` configurada
- **WHEN** el despachador de outbox ejecuta los manejadores locales
- **THEN** envía el sobre `{ eventoId, tipo: "ConflictoDeInteresDeclarado", ocurridoEn, contenido }` autenticado con `AutenticacionDePostulaciones` a `integracion/eventos/conflictos-de-interes`

### Requirement: Metadatos de otorgamiento en RankingEmitido y PostulanteDeListaDeEsperaPropuesto
En `HU-20` y `HU-24` (`RF-09`, `RF-10`), Evaluación MUST preservar `periodoAcademicoId` del ciclo y `identificacion`, `universidadId` y `carreraId` de cada postulación de forma aditiva, proyectando en `RankingEmitido` para Programas `seleccionadas` como objetos completos e incluyéndolos en `PostulanteDeListaDeEsperaPropuesto`, sin romper mensajes históricos.

#### Scenario: Proyección de RankingEmitido compatible con Programas y consumidores existentes
- **GIVEN** un ciclo con `periodoAcademicoId` y postulaciones con `identificacion`, `universidadId` y `carreraId`
- **WHEN** se emite el ranking definitivo (`EmitirRanking`)
- **THEN** `evaluacion.outbox` conserva el contrato retrocompatible de `RankingEmitido` (`seleccionadas` como UUIDs y `detalleSeleccionadas` con los objetos completos)
- **AND** al despachar hacia Programas, el sobre proyecta `seleccionadas` con `{ postulacionId, postulanteId, nombreDelPostulante, identificacion, universidadId, carreraId, periodoAcademicoId, tieneDiscrepancia }`

#### Scenario: PostulanteDeListaDeEsperaPropuesto incluye metadatos de otorgamiento
- **GIVEN** una `ListaDeEspera` conformada con `identificacion`, `universidadId`, `carreraId` y `periodoAcademicoId`
- **WHEN** se propone la siguiente entrada al liberarse cupo en `HU-24`
- **THEN** `PostulanteDeListaDeEsperaPropuesto` incluye esos campos en camelCase para que Área 3 cree la fila en su bandeja de otorgamiento

#### Scenario: Respuesta de Área 1 sin identificadores académicos o mensajes históricos
- **GIVEN** un `GET /ciclos/{id}/postulaciones?estado=EnEvaluacion` sin `universidadId`/`carreraId` o un mensaje histórico en `evaluacion.outbox` sin esos campos
- **WHEN** se consolida, se emite el ranking o se deserializa el evento histórico
- **THEN** la operación no falla por ausencia de los campos opcionales y aplica respaldo determinístico (`identificacion` desde `nombreDelPostulante` y `Guid.Empty` solo al proyectar UUIDs faltantes hacia Programas)

### Requirement: Identificador de lote en EvaluadorAsignado
En `HU-16` (`RF-07`, `RF-29`), cada ejecución válida de asignación de evaluadores MUST asignar un único `LoteId` (`Guid`) compartido por todos los eventos `EvaluadorAsignado` generados en esa operación atómica, conservando retrocompatibilidad con eventos históricos sin `LoteId`.

#### Scenario: Asignación múltiple comparte el mismo loteId
- **GIVEN** un lote válido con dos postulaciones y dos evaluadores asignados en una sola llamada a `AsignarEvaluadores`
- **WHEN** se confirma la transacción
- **THEN** todos los eventos `EvaluadorAsignado` persistidos en `evaluacion.outbox` y `evaluacion.bitacora` comparten el mismo valor `loteId` no vacío

#### Scenario: Deserialización retrocompatible de EvaluadorAsignado histórico
- **GIVEN** un JSON histórico de `EvaluadorAsignado` en bitácora u outbox sin la propiedad `loteId`
- **WHEN** `SerializadorDeEventos` lo deserializa
- **THEN** reconstruye el evento correctamente con `LoteId` igual a `null`

### Requirement: Configuración de red interna en Docker Compose y plantilla de entorno
El servicio `evaluacion` en `docker-compose.yml` MUST fijar `KEYCLOAK_AUDIENCIA` en `evaluacion-api` y proveer valores por defecto internos para `AREA3_PROGRAMAS_URL` y `AREA7_CONFLICTOS_URL` sin bloquear modos simulados en `Development`, y `.env.example` MUST documentar sin secretos las variables `EVALUACION_PROGRAMAS_*`.

#### Scenario: Validación de Compose sin colisión de audiencia ni secretos
- **GIVEN** un archivo `.env` local con valores de plantilla
- **WHEN** se ejecuta `docker compose config`
- **THEN** el servicio `evaluacion` resuelve `KEYCLOAK_AUDIENCIA: evaluacion-api`, `AREA3_PROGRAMAS_URL` apuntando a `http://programas:8080/api` por defecto y `AREA7_CONFLICTOS_URL` apuntando a `http://administracion:8080/api` por defecto, sin secretos en el repositorio
