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
