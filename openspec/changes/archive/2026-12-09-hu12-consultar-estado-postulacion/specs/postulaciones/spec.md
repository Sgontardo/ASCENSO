## ADDED Requirements

### Requirement: Lista de mis postulaciones

El sistema MUST listar al postulante autenticado solo sus postulaciones, con número, programa, ciclo, periodo académico, estado actual y fecha del último cambio. Una en preparación MUST mostrarse como "No enviada" con la fecha de cierre del ciclo y la acción Continuar solo mientras el ciclo admita envíos; una postulación sin efecto MUST verse como "No enviada" sin acción; sin postulaciones, MUST informarlo y enlazar a las convocatorias abiertas (HU-12 paso 2, FA-1, FA-3).

#### Scenario: FA-1 Sin postulaciones

- **GIVEN** un postulante sin postulaciones
- **WHEN** entra a Mis postulaciones
- **THEN** se le informa que no tiene postulaciones y se enlaza a las convocatorias abiertas

#### Scenario: FA-3 Postulación en preparación

- **GIVEN** una postulación en preparación en un ciclo que cierra el 2026-11-24 23:59
- **WHEN** el postulante consulta sus postulaciones
- **THEN** aparece como "No enviada" con esa fecha de cierre y la acción Continuar

#### Scenario: Borrador después del cierre

- **GIVEN** una postulación en preparación con el ciclo vencido o una postulación que quedó sin efecto
- **WHEN** su dueño consulta Mis postulaciones
- **THEN** la ve como «No enviada» sin la acción Continuar

### Requirement: Estado con los nombres del PRD y su historial

El detalle MUST mostrar el estado actual con uno de los nombres Recibida, En verificación, En evaluación, No elegible, Otorgada, Rechazada o Retirada, y la secuencia de etapas con la fecha y hora en que alcanzó cada una, a partir del historial de cambios de estado (RN-26, HU-12 paso 4).

#### Scenario: CA-12.1 Estado y fechas

- **GIVEN** una postulación que pasó a Recibida el 2026-11-15 y a En verificación el 2026-11-24
- **WHEN** el postulante la consulta
- **THEN** ve En verificación como estado actual y ambas fechas

#### Scenario: CA-12.2 Nombres del PRD

- **GIVEN** cualquier postulación enviada
- **WHEN** el postulante la consulta
- **THEN** su estado se muestra con uno de los siete nombres del PRD

### Requirement: Documentos y próxima acción

El detalle MUST mostrar cada documento con su estado (Cargado, Aprobado o Rechazado) y, para los rechazados, el motivo, la fecha límite vigente y la acción Reemplazar documento solo en En verificación y dentro del plazo vigente. Una reapertura MUST mostrar la opción de primera carga para los obligatorios que falten. MUST mostrar la próxima acción esperada con su fecha límite, si existe (RD-135, HU-12 pasos 5 y 6).

#### Scenario: CA-12.3 Documento rechazado

- **GIVEN** un documento "constancia de ingresos" Rechazado con subsanación hasta el 30/11
- **WHEN** el postulante consulta
- **THEN** ve el motivo, la fecha límite y la acción Reemplazar documento
- **AND** la próxima acción dice "Reemplaza la constancia de ingresos antes del 30/11"

#### Scenario: RD-135 Sin acción pendiente

- **GIVEN** una postulación En evaluación
- **WHEN** el postulante la consulta
- **THEN** no se muestra ninguna acción pendiente

### Requirement: Resultado No elegible y Otorgada

Si la postulación está No elegible, el sistema MUST mostrar el motivo y la lista de documentos faltantes o rechazados. Si está Otorgada, MUST enlazar a la oferta de beca para responderla (RF-04, HU-12 FA-2 y FA-4).

#### Scenario: FA-2 No elegible

- **GIVEN** una postulación No elegible por documentación incompleta
- **WHEN** el postulante la consulta
- **THEN** ve el motivo y la lista de documentos

#### Scenario: FA-4 Otorgada

- **GIVEN** una postulación Otorgada
- **WHEN** el postulante la consulta
- **THEN** ve el enlace a la oferta de beca

### Requirement: Resultados finales desde otras áreas

El sistema MUST cambiar una postulación En evaluación a Rechazada al recibir `PostulacionRechazada` del Área 2 o `PostulacionRechazadaPorDobleBeneficio` del Área 3, y a Otorgada al recibir `OfertaEmitida` del Área 3, conservando el identificador de oferta, una sola vez por evento, registrando el cambio en la bitácora y en el historial. Un evento para una postulación que no está En evaluación MUST ignorarse y registrarse para soporte (RN-26).

#### Scenario: Evento de rechazo

- **GIVEN** una postulación En evaluación
- **WHEN** llega `PostulacionRechazada` del Área 2
- **THEN** queda Rechazada con la fecha del evento en su historial

#### Scenario: Evento repetido

- **GIVEN** un `OfertaEmitida` ya procesado
- **WHEN** llega de nuevo el mismo evento
- **THEN** no se registra un segundo cambio

#### Scenario: Oferta emitida por Programas

- **GIVEN** una postulación En evaluación
- **WHEN** llega OfertaEmitida con su identificador de oferta
- **THEN** queda Otorgada con enlace a esa oferta

### Requirement: Confidencialidad y acceso propio

El sistema MUST NOT mostrar al postulante puntuaciones, comentarios ni nombres de evaluadores. Una postulación de otra persona MUST responder como no encontrada, por la interfaz o por llamada directa al servicio (RF-08, HU-12 FA-5).

#### Scenario: CA-12.4 Evaluaciones ocultas

- **GIVEN** una postulación En evaluación con puntuaciones registradas en el Área 2
- **WHEN** el postulante la consulta
- **THEN** no ve puntuaciones, comentarios ni nombres de evaluadores

#### Scenario: CA-12.5 Solo lo propio

- **GIVEN** un postulante autenticado
- **WHEN** solicita una postulación que no es suya
- **THEN** se le niega el acceso
