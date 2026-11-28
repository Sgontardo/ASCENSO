## ADDED Requirements

### Requirement: Emisión de la oferta de beca
El sistema MUST emitir una oferta solo para una postulación seleccionada en un ranking emitido o propuesta desde la lista de espera, sin marca de discrepancia y sin otra oferta vigente, por el Coordinador responsable del programa Vigente con verificación en dos pasos. Al emitirla MUST revalidar el no doble beneficio, calcular el monto del primer periodo con la cobertura y el costo de matrícula vigente, reservar presupuesto y cupo, generar la carta de otorgamiento en PDF, guardarla en Firebase, crear la oferta Emitida con lo prometido copiado y su fecha límite, y registrar OfertaEmitida. (HU-34 pasos 1–8, RF-15)

#### Scenario: CA-34.1 Emisión válida
- **GIVEN** una postulación seleccionada de un programa de cobertura parcial al 50 % y un costo de referencia de 1.200
- **WHEN** el Coordinador emite la oferta
- **THEN** la oferta queda Emitida con monto 600 por periodo
- **AND** el comprometido del programa sube 600
- **AND** se registra OfertaEmitida para que la postulación quede Otorgada

#### Scenario: CA-34.2 Carta completa
- **GIVEN** una oferta emitida
- **WHEN** se revisa su carta
- **THEN** el PDF contiene nombre, programa, monto, duración, condiciones de permanencia y fecha límite, y está guardado en Firebase

#### Scenario: CA-34.3 Sin saltar etapas
- **GIVEN** una postulación En verificación (no seleccionada)
- **WHEN** se intenta emitir una oferta
- **THEN** se rechaza con Oferta.PostulacionNoSeleccionada

#### Scenario: CA-34.4 Fuera del corte
- **GIVEN** una postulación en la lista de espera que no fue propuesta
- **WHEN** se intenta emitir
- **THEN** se rechaza

#### Scenario: Oferta repetida
- **GIVEN** una postulación que ya tiene una oferta Emitida
- **WHEN** se intenta emitir otra
- **THEN** se rechaza con Oferta.YaExisteParaLaPostulacion

#### Scenario: Fecha límite
- **GIVEN** un programa con 10 días para responder
- **WHEN** se emite una oferta
- **THEN** la fecha límite es el final del décimo día siguiente, hora de Caracas

### Requirement: Ofertas que no se emiten
El sistema MUST NOT emitir la oferta cuando el no doble beneficio la impide, cuando la reserva de presupuesto o cupo se rechaza, o cuando falta el costo de matrícula del periodo; en cada caso MUST informar el motivo, MUST dejar la postulación En evaluación (o rechazada por doble beneficio) y MUST registrar la constancia correspondiente. (HU-34 FA-1, FA-2, FA-3)

#### Scenario: CA-34.5 Doble beneficio
- **GIVEN** un postulante que obtuvo una beca de cobertura completa después de postular
- **WHEN** se emite una oferta de cobertura completa
- **THEN** no se emite y se registra PostulacionRechazadaPorDobleBeneficio

#### Scenario: Regla A sin acumulación
- **GIVEN** un postulante con una beca vigente en el mismo periodo y un programa que no permite acumulación
- **WHEN** se emite la oferta
- **THEN** no se emite por no doble beneficio

#### Scenario: CA-34.6 Presupuesto agotado
- **GIVEN** un disponible menor que el monto
- **WHEN** se emite
- **THEN** no se emite, se informa el disponible y la postulación sigue En evaluación

#### Scenario: FA-3 Falta el costo de matrícula
- **GIVEN** una carrera sin costo de matrícula para el periodo
- **WHEN** se emite una oferta de cobertura total
- **THEN** no se emite y se registra CostoDeMatriculaFaltante

### Requirement: Emisión todo o nada y en lote
Si la carta no se genera o no se guarda, el sistema MUST deshacer la emisión completa: sin oferta, sin reserva y sin cambio de estado. En una emisión múltiple, cada postulación MUST procesarse por separado y el sistema MUST informar cuántas se emitieron y cuáles no, con su motivo. (HU-34 FA-4, FA-6)

#### Scenario: CA-34.7 Todo o nada
- **GIVEN** una falla al guardar la carta
- **WHEN** se emite la oferta
- **THEN** no existe oferta, la postulación sigue en la bandeja y no hay reserva

#### Scenario: FA-6 Emisión múltiple
- **GIVEN** tres postulaciones, una de ellas sin presupuesto suficiente
- **WHEN** el Coordinador las emite juntas
- **THEN** se emiten dos y el resultado indica la tercera con su motivo
