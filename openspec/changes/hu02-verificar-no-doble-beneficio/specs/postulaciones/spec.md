## ADDED Requirements

### Requirement: Consulta de becas vigentes al iniciar una postulación

Cuando el postulante elige Postular en un ciclo Abierto, el sistema MUST consultar sus becas por identificación en todos los programas antes de crear la postulación. Una beca MUST contar como vigente solo si está Otorgada, Activa, Suspendida o Renovada (RF-01, HU-02 pasos 2 y 3, RD-05).

#### Scenario: CA-02.1 Sin becas vigentes

- **GIVEN** un postulante sin becas vigentes
- **WHEN** elige postular a un ciclo Abierto
- **THEN** puede crear la postulación

#### Scenario: CA-02.5 Becas no vigentes no cuentan

- **GIVEN** un postulante cuya única beca está Concluida o Revocada
- **WHEN** elige postular a un ciclo Abierto de un programa sin acumulación
- **THEN** puede continuar

#### Scenario: CA-02.6 Suspendida sí cuenta

- **GIVEN** un postulante con una beca Suspendida en el periodo 2026-1
- **WHEN** elige postular a un ciclo del periodo 2026-1 de un programa sin acumulación
- **THEN** se bloquea el inicio de la postulación

### Requirement: Regla A, mismo periodo sin acumulación

El sistema MUST bloquear el inicio de la postulación cuando el postulante tiene una beca vigente en el mismo periodo académico del ciclo destino y el programa destino no permite acumulación. MUST mostrar "Ya tienes una beca vigente en el periodo {periodo} en el programa {programa}; este programa no permite acumulación" con la beca que causa el bloqueo (RF-01, HU-02 FA-1, RD-108).

#### Scenario: CA-02.2 Mismo periodo sin acumulación

- **GIVEN** un postulante con una beca Activa en el periodo 2026-1 del programa "Talento UCAB"
- **WHEN** elige postular a un ciclo del periodo 2026-1 de un programa que no permite acumulación
- **THEN** no se crea la postulación
- **AND** se muestra el mensaje con el periodo 2026-1 y el programa "Talento UCAB"

#### Scenario: Regla A con beca de otro periodo

- **GIVEN** un postulante con una beca parcial Activa en el periodo 2025-2
- **WHEN** elige postular a un ciclo del periodo 2026-1 de un programa parcial sin acumulación
- **THEN** puede continuar

### Requirement: Regla A con acumulación permitida

Si el postulante tiene una beca vigente en el mismo periodo y el programa destino permite acumulación, el sistema MUST permitir continuar siempre que no se viole la Regla B, y la postulación MUST quedar marcada con acumulación e indicar la beca vigente con la que se acumula. La marca MUST conservarse al enviar (RF-01, HU-02 FA-2, HU-05 nota).

#### Scenario: CA-02.3 Acumulación permitida

- **GIVEN** un postulante con una beca parcial Activa en 2026-1
- **WHEN** postula en 2026-1 a un programa de cobertura parcial que permite acumulación
- **THEN** puede continuar
- **AND** la postulación queda marcada con acumulación e indica la beca con la que se acumula

### Requirement: Regla B, nunca dos coberturas completas

El sistema MUST bloquear el inicio de la postulación cuando el postulante tiene una beca vigente de cobertura completa y el programa destino es de cobertura completa, aunque el programa permita acumulación y sin importar el periodo académico de la beca (RN-01, HU-02 FA-3, RD-106). Si se violan ambas reglas, el sistema MUST informar la Regla B (RD-108).

#### Scenario: CA-02.4 Dos coberturas completas

- **GIVEN** un postulante con una beca de cobertura completa Activa
- **WHEN** postula a un programa de cobertura completa que permite acumulación
- **THEN** no se crea la postulación
- **AND** se informa que no se pueden tener dos becas de cobertura completa vigentes

#### Scenario: RD-106 Cobertura completa en otro periodo

- **GIVEN** un postulante con una beca de cobertura completa Renovada en el periodo 2025-2
- **WHEN** postula a un ciclo del periodo 2026-1 de un programa de cobertura completa
- **THEN** no se crea la postulación por la Regla B

#### Scenario: RD-106 Cobertura completa anterior sin vigencia concurrente

- **GIVEN** que la única beca del postulante es de cobertura completa, corresponde a un periodo anterior y está Concluida o Revocada
- **WHEN** el postulante inicia una postulación a otro programa de cobertura completa en un ciclo Abierto
- **THEN** se crea un borrador sin marca de acumulación

#### Scenario: RD-106 Completa vigente y destino parcial con acumulación

- **GIVEN** un postulante con una beca de cobertura completa Activa en 2026-1
- **WHEN** postula en 2026-1 a un programa de cobertura parcial que permite acumulación
- **THEN** puede continuar con la marca de acumulación

### Requirement: Bitácora del bloqueo

Todo bloqueo MUST registrar `PostulacionBloqueadaPorDobleBeneficio` con postulante, programa destino, ciclo, beca vigente que causó el bloqueo y regla aplicada (A o B), aunque no se cree la postulación. El mensaje se muestra en pantalla y MUST NOT enviarse notificación (RN-03, HU-02 bitácora).

#### Scenario: FA-1 Bloqueo registrado

- **GIVEN** un bloqueo por la Regla A
- **WHEN** termina la verificación
- **THEN** la bitácora tiene `PostulacionBloqueadaPorDobleBeneficio` con la beca causante y la regla "A"
- **AND** no existe ninguna postulación del postulante en ese ciclo

### Requirement: Falla cerrada ante servicios no disponibles

Si no se puede consultar el historial de becas o la configuración del programa destino, el sistema MUST NOT permitir continuar y MUST informar que la verificación no está disponible y que puede reintentar. El sistema MUST NOT registrar un bloqueo en ese caso (RD-107).

#### Scenario: RD-107 Servicio de becas caído

- **GIVEN** que el servicio de becas no responde
- **WHEN** el postulante elige Postular
- **THEN** no se crea la postulación
- **AND** se informa que la verificación no está disponible y puede reintentar
