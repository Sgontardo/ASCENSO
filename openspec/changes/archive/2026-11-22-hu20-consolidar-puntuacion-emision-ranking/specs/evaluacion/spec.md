## ADDED Requirements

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
El Coordinador responsable MUST poder consultar el ranking del ciclo con su estado, posiciones, discrepancias, monto estimado, ubicación, casos límite, alertas, cupo y presupuesto restantes y si puede emitirse. Mientras esté Preliminar, volver a consolidar MUST recalcularlo conservando resoluciones previas aplicables; si ya está Emitido, MUST rechazarse. (HU-20 paso 7, FA-6, CA-20.7, RD-85)

#### Scenario: FA-6 Recalcular ranking Preliminar
- **GIVEN** un ranking Preliminar existente para el ciclo
- **WHEN** el Coordinador ejecuta nuevamente la consolidación
- **THEN** el ranking Preliminar se recalcula con las condiciones y evaluaciones vigentes y se registra RankingConsolidado

#### Scenario: CA-20.7 Ranking Emitido no se recalcula
- **GIVEN** un ranking Emitido para el ciclo
- **WHEN** el Coordinador intenta recalcular la consolidación
- **THEN** el sistema lo rechaza informando que el ranking ya fue emitido y no puede modificarse

### Requirement: Emitir el ranking definitivo
El Coordinador MUST poder emitir el ranking Preliminar indicando una fecha futura de vigencia de la lista de espera. El sistema MUST bloquear si hay discrepancias o empates en el corte sin resolver (no por `PresupuestoInsuficiente`), dejarlo Emitido e inmutable, y registrar `RankingEmitido` y `PostulacionRechazada` por cada `BajoPuntajeMinimo`. (RF-09, RF-29, CA-20.5 a CA-20.7, FA-2, FA-3, RD-08, RD-84, RD-85)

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
- **AND** se registra PostulacionRechazada para la postulación de 55,00 y esta no figura en la lista de espera

#### Scenario: PresupuestoInsuficiente sin resolver no bloquea la emisión
- **GIVEN** un ranking Preliminar sin discrepancias ni empates, con un caso límite informativo de PresupuestoInsuficiente
- **WHEN** el Coordinador emite el ranking con una fecha de vigencia futura
- **THEN** el ranking queda Emitido respetando la línea de corte propuesta

### Requirement: Concurrencia, bitácora y acceso del ranking
Solo el Coordinador responsable del programa con verificación en dos pasos (`amr: otp`) MUST poder consolidar, consultar y emitir el ranking; ciclos de otro programa MUST responder 404. Consolidación y emisión MUST consultar servicios externos fuera del bloqueo y serializarse con `FOR UPDATE` sobre el ciclo. Toda operación exitosa MUST registrarse en la bitácora inmutable; los rechazos MUST NOT dejar registro. (RF-35, RF-37, RN-03, RD-46, RD-86)

#### Scenario: Coordinador de otro programa o sin 2FA
- **GIVEN** un Coordinador que no tiene a cargo el programa o un Coordinador sin verificación en dos pasos
- **WHEN** intenta consolidar, consultar o emitir el ranking
- **THEN** el servidor niega el acceso (403) y no modifica el ranking

#### Scenario: Miembro del comité no accede al ranking del Coordinador
- **GIVEN** un Miembro del comité evaluador autenticado
- **WHEN** intenta consolidar o emitir el ranking
- **THEN** el servidor niega el acceso (403)

#### Scenario: Bitácora atómica de emisión y rechazo limpio
- **GIVEN** un ranking Preliminar con una discrepancia sin resolver
- **WHEN** el Coordinador intenta emitirlo
- **THEN** no se registra ningún evento en la bitácora
