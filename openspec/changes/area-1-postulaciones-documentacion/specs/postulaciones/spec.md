## Purpose

Gobernar el ciclo de vida de la postulación desde su inicio hasta que sale del Área 1: no doble beneficio, envío dentro de la ventana, paso a verificación al cierre, consulta del estado y retiro voluntario.

## ADDED Requirements

### Requirement: HU-02 Verificar el no doble beneficio al iniciar una postulación
El sistema MUST impedir iniciar una postulación cuando el postulante tiene una beca vigente en el mismo periodo académico y el programa destino no permite acumulación, y MUST impedirla siempre que resultaría en dos becas de cobertura completa vigentes.

#### Scenario: CA-02.1 Sin becas vigentes
- **GIVEN** un postulante sin becas vigentes
- **WHEN** elige postular a un ciclo Abierto
- **THEN** puede crear la postulación

#### Scenario: CA-02.2 Mismo periodo sin acumulación
- **GIVEN** un postulante con una beca Activa en el periodo 2026-1
- **WHEN** elige postular a un ciclo del periodo 2026-1 de un programa que no permite acumulación
- **THEN** se bloquea y se informa el motivo

#### Scenario: CA-02.3 Acumulación permitida
- **GIVEN** un postulante con una beca parcial Activa en 2026-1
- **WHEN** postula en 2026-1 a un programa de cobertura parcial que permite acumulación
- **THEN** puede continuar y la postulación queda marcada con acumulación

#### Scenario: CA-02.4 Dos coberturas completas
- **GIVEN** un postulante con una beca de cobertura completa Activa
- **WHEN** postula a un programa de cobertura completa que permite acumulación
- **THEN** se bloquea

#### Scenario: CA-02.5 Becas no vigentes no cuentan
- **GIVEN** un postulante cuya única beca está Concluida o Revocada
- **WHEN** postula
- **THEN** puede continuar

#### Scenario: CA-02.6 Suspendida sí cuenta
- **GIVEN** un postulante con una beca Suspendida en 2026-1
- **WHEN** postula en 2026-1 a un programa sin acumulación
- **THEN** se bloquea

### Requirement: HU-05 Crear y enviar una postulación dentro de la ventana
El sistema MUST aceptar el envío de una postulación solo mientras su ciclo está Abierto y solo si tiene cargados todos los documentos obligatorios de la convocatoria; al aceptarla MUST dejarla en estado Recibida.

#### Scenario: CA-05.1 Envío válido
- **GIVEN** un ciclo Abierto con 3 documentos obligatorios y una postulación en preparación con los 3 cargados
- **WHEN** el postulante la envía
- **THEN** queda Recibida con fecha y hora de recepción

#### Scenario: CA-05.2 Falta un obligatorio
- **GIVEN** una postulación en preparación con 2 de 3 obligatorios
- **WHEN** el postulante la envía
- **THEN** no pasa a Recibida y se le indica el documento faltante

#### Scenario: CA-05.3 Opcionales no bloquean
- **GIVEN** una postulación con todos los obligatorios y ningún opcional
- **WHEN** se envía
- **THEN** queda Recibida

#### Scenario: CA-05.4 Fuera de ventana
- **GIVEN** un ciclo que pasó a Cerrado, o un ciclo Programado
- **WHEN** el postulante intenta enviar en el Cerrado o crear la postulación en el Programado
- **THEN** se rechaza el envío en el ciclo Cerrado
- **AND** no se puede crear la postulación en el ciclo Programado

#### Scenario: CA-05.5 Una por ciclo
- **GIVEN** un postulante con una postulación Recibida en un ciclo
- **WHEN** intenta crear otra en el mismo ciclo
- **THEN** no se crea y se le lleva a su postulación existente

#### Scenario: CA-05.6 Hora del servidor
- **GIVEN** un envío cuya hora local del dispositivo está dentro de la ventana pero la hora del servidor ya pasó el cierre
- **WHEN** se envía
- **THEN** se rechaza

#### Scenario: CA-05.7 Notificación
- **GIVEN** una postulación en preparación completa
- **WHEN** pasa a Recibida
- **THEN** el postulante recibe un correo con el número de postulación y el próximo paso

### Requirement: HU-07 Pasar las postulaciones a En verificación al cerrar el ciclo
El sistema MUST cambiar a En verificación cada postulación Recibida de un ciclo en el momento en que ese ciclo pasa a Cerrado, y MUST dejar sin efecto las postulaciones en preparación no enviadas.

#### Scenario: CA-07.1 Transición al cierre
- **GIVEN** un ciclo con 50 postulaciones Recibidas y cierre 2026-11-24 23:59
- **WHEN** llega esa hora
- **THEN** el ciclo queda Cerrado y las 50 quedan En verificación

#### Scenario: CA-07.2 Retiradas intactas
- **GIVEN** una postulación Retirada en ese ciclo
- **WHEN** el ciclo cierra
- **THEN** sigue Retirada

#### Scenario: CA-07.3 No enviadas
- **GIVEN** una postulación en preparación sin enviar
- **WHEN** el ciclo cierra
- **THEN** no pasa a ningún estado del PRD y ya no puede enviarse

#### Scenario: CA-07.4 Sin duplicados
- **GIVEN** un ciclo que ya cerró
- **WHEN** el proceso se ejecuta dos veces para el mismo cierre
- **THEN** cada postulación tiene un solo evento PostulacionEnVerificacion y una sola notificación

#### Scenario: CA-07.5 Notificación
- **GIVEN** una postulación Recibida
- **WHEN** pasa a En verificación
- **THEN** el postulante recibe un correo con la fecha límite de subsanación

### Requirement: HU-12 Consultar el estado de mi postulación
El sistema MUST mostrar al Postulante, para cada una de sus postulaciones, el estado actual con el nombre del PRD, la fecha de cada cambio de estado, el estado de cada documento y los motivos de rechazo o de No elegible, y MUST NOT mostrarle puntuaciones ni comentarios de evaluadores.

#### Scenario: CA-12.1 Estado y fechas
- **GIVEN** una postulación que pasó a Recibida el 2026-11-15 y a En verificación el 2026-11-24
- **WHEN** el postulante la consulta
- **THEN** ve En verificación como estado actual y ambas fechas

#### Scenario: CA-12.2 Nombres del PRD
- **GIVEN** cualquier postulación
- **WHEN** el postulante la consulta
- **THEN** su estado se muestra con uno de los nombres: Recibida, En verificación, En evaluación, No elegible, Otorgada, Rechazada o Retirada

#### Scenario: CA-12.3 Documento rechazado
- **GIVEN** un documento Rechazado
- **WHEN** el postulante consulta
- **THEN** ve el motivo, la fecha límite de subsanación y la acción Reemplazar documento

#### Scenario: CA-12.4 Evaluaciones ocultas
- **GIVEN** una postulación En evaluación con puntuaciones registradas
- **WHEN** el postulante la consulta
- **THEN** no ve puntuaciones, comentarios ni nombres de evaluadores

#### Scenario: CA-12.5 Solo lo propio
- **GIVEN** un postulante autenticado
- **WHEN** solicita una postulación que no es suya
- **THEN** se le niega el acceso

### Requirement: HU-13 Retirar voluntariamente una postulación
El sistema MUST permitir al Postulante retirar su postulación solo cuando está Recibida o En verificación, MUST dejarla en estado Retirada de forma irreversible y MUST conservar el retiro en el historial para la reportería.

#### Scenario: CA-13.1 Retiro permitido
- **GIVEN** una postulación En verificación
- **WHEN** el postulante confirma el retiro
- **THEN** queda Retirada y la bitácora registra fecha, hora y motivo

#### Scenario: CA-13.2 Retiro bloqueado
- **GIVEN** una postulación En evaluación
- **WHEN** el postulante intenta retirarla
- **THEN** no se permite

#### Scenario: CA-13.3 Irreversible
- **GIVEN** una postulación Retirada
- **WHEN** cualquier usuario intenta devolverla a otro estado
- **THEN** no se permite

#### Scenario: CA-13.4 Concurrencia
- **GIVEN** una postulación que pasa a En evaluación mientras el postulante confirma el retiro
- **WHEN** se procesa el retiro
- **THEN** el retiro se rechaza y la postulación queda En evaluación

#### Scenario: CA-13.5 Historial
- **GIVEN** una postulación Retirada
- **WHEN** la Fundación consulta el historial del postulante o los reportes del ciclo
- **THEN** aparece como retirada
