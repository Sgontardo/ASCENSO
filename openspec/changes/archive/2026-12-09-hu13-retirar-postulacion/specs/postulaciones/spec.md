## ADDED Requirements

### Requirement: Retiro desde Recibida o En verificación

El postulante MUST poder retirar su postulación solo si está Recibida o En verificación. Al confirmar, con motivo opcional de hasta 500 caracteres, la postulación MUST quedar Retirada y se MUST registrar `PostulacionRetirada` con postulante, estado previo, motivo, fecha y hora. Si no confirma, nada cambia (RF-05, HU-13 pasos 2 a 6, FA-2).

#### Scenario: CA-13.1 Retiro permitido

- **GIVEN** una postulación En verificación
- **WHEN** el postulante confirma el retiro con el motivo "Cambié de universidad"
- **THEN** queda Retirada
- **AND** la bitácora registra fecha, hora, estado previo En verificación y el motivo

#### Scenario: FA-2 Cancelar

- **GIVEN** una postulación Recibida
- **WHEN** el postulante no confirma el retiro
- **THEN** la postulación sigue Recibida

### Requirement: Sin retiro después de iniciada la evaluación

El sistema MUST NOT ofrecer ni aceptar el retiro de una postulación En evaluación o en un estado posterior, y MUST informar que la evaluación comenzó. Una postulación en preparación MUST NOT retirarse; se abandona y queda sin efecto al cierre del ciclo (RD-137) (HU-13 FA-1).

#### Scenario: CA-13.2 Retiro bloqueado

- **GIVEN** una postulación En evaluación
- **WHEN** el postulante intenta retirarla
- **THEN** no se permite e informa que la evaluación comenzó

#### Scenario: RD-137 En preparación

- **GIVEN** una postulación en preparación
- **WHEN** el postulante intenta retirarla
- **THEN** no se ofrece el retiro

### Requirement: Retiro concurrente con otros cambios

El sistema MUST verificar el estado de nuevo al confirmar, serializando el retiro con los procesos de cierre y completitud. La confirmación MUST indicar el estado que vio el postulante. Si ese estado cambió, el sistema MUST rechazar la confirmación e informar el estado actual. Si el cierre la dejó En verificación, se permite una nueva confirmación desde ese estado (RN-26, HU-13 FA-3).

#### Scenario: CA-13.4 Concurrencia

- **GIVEN** una postulación que pasa a En evaluación mientras el postulante confirma el retiro
- **WHEN** se procesa el retiro
- **THEN** se rechaza
- **AND** la postulación queda En evaluación

#### Scenario: El cierre gana la concurrencia

- **GIVEN** una postulación que cambia de Recibida a En verificación durante la confirmación
- **WHEN** llega la confirmación asociada a Recibida
- **THEN** se rechaza e informa En verificación, desde donde el dueño puede confirmar de nuevo

### Requirement: Retiro irreversible

Una postulación Retirada MUST NOT cambiar a ningún otro estado, por ningún usuario ni proceso (RN-26, HU-13 CA-13.3).

#### Scenario: CA-13.3 Irreversible

- **GIVEN** una postulación Retirada
- **WHEN** cualquier usuario o proceso intenta devolverla a otro estado
- **THEN** no se permite

### Requirement: Historial y nueva postulación

La postulación Retirada MUST seguir visible en el historial del postulante y en los reportes del ciclo, y MUST NOT contar para RD-02: con el ciclo Abierto, el postulante MUST poder crear una nueva postulación en él (RD-136, HU-13 FA-4).

#### Scenario: CA-13.5 Historial

- **GIVEN** una postulación Retirada
- **WHEN** la Fundación consulta el historial del postulante o los reportes del ciclo
- **THEN** aparece como retirada

#### Scenario: FA-4 Nueva postulación al mismo ciclo

- **GIVEN** una postulación Retirada en un ciclo que sigue Abierto
- **WHEN** el postulante elige Postular en ese ciclo
- **THEN** se crea una nueva postulación en preparación

### Requirement: Notificaciones y acceso

El sistema MUST notificar el retiro al postulante y, si estaba En verificación, al Coordinador del programa. Un retiro sobre una postulación ajena MUST rechazarse como no encontrada (HU-13 paso 7, FA-5).

#### Scenario: Aviso al Coordinador

- **GIVEN** una postulación En verificación
- **WHEN** el postulante la retira
- **THEN** el evento indica que debe avisarse al Coordinador

#### Scenario: FA-5 Acceso por API

- **GIVEN** un postulante autenticado
- **WHEN** llama al servicio para retirar una postulación ajena
- **THEN** se rechaza
