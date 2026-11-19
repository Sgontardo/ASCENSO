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
Al desactivar a un miembro, el sistema MUST cambiar a Anuladas sus evaluaciones Asignadas o En borrador del programa del comité, MUST conservar sin cambios sus evaluaciones Enviadas y MUST alertar al Coordinador que esas postulaciones necesitan reasignación (HU-16). (HU-14 FA-3, CA-14.4, RD-39)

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
Cuando se registra la primera asignación de evaluadores del ciclo, el sistema MUST cambiar la rúbrica de Vigente a Congelada y MUST registrar RubricaCongelada una sola vez. El sistema MUST NOT registrar la primera asignación si la rúbrica no está Vigente. (RD-06, HU-15 paso 8, RD-41)

#### Scenario: CA-15.4 Congelamiento
- **GIVEN** una rúbrica Vigente
- **WHEN** se registra la primera asignación de evaluadores del ciclo
- **THEN** la rúbrica queda Congelada
- **AND** se registra RubricaCongelada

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
