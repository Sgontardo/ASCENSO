## ADDED Requirements

### Requirement: Reserva atómica de presupuesto y cupo
Antes de emitir una oferta o aprobar una renovación, el sistema MUST verificar sobre los datos transaccionales del programa Vigente que el monto no supera el presupuesto disponible y, si es una oferta, que queda cupo, y MUST reservarlos en la misma operación atómica. Una oferta MUST ocupar un cupo; una renovación MUST NOT ocuparlo. (HU-33 pasos 1–6, RN-04, RN-05)

#### Scenario: CA-33.1 Reserva válida
- **GIVEN** un programa con disponible de 5.000 y cupo disponible 1
- **WHEN** se reserva una oferta de 1.200
- **THEN** el disponible pasa a 3.800 y el cupo disponible a 0
- **AND** se registra PresupuestoReservado

#### Scenario: Renovación sin cupo
- **GIVEN** un programa sin cupo disponible y con presupuesto suficiente
- **WHEN** se reserva una renovación de 1.000
- **THEN** la reserva se acepta y el cupo disponible sigue en 0

#### Scenario: Programa no Vigente
- **GIVEN** un programa En configuración
- **WHEN** se pide una reserva
- **THEN** el sistema la rechaza con Programa.NoVigente y no registra ninguna reserva

#### Scenario: Reintento de la misma operación
- **GIVEN** una reserva ya aceptada con un identificador de operación
- **WHEN** llega otra vez la misma operación
- **THEN** se devuelve la misma reserva sin descontar otra vez ni registrar otro evento

### Requirement: Rechazo por presupuesto insuficiente o sin cupo
Si el monto supera el disponible o la oferta no tiene cupo, el sistema MUST NOT reservar, MUST registrar ReservaDePresupuestoRechazada con el monto pedido y el disponible, y MUST devolver el rechazo con ambos valores. (HU-33 FA-1, FA-2)

#### Scenario: CA-33.2 Monto excesivo
- **GIVEN** un disponible de 1.000
- **WHEN** se pide reservar 1.200
- **THEN** se rechaza y se informa "disponible: 1.000"
- **AND** se registra ReservaDePresupuestoRechazada

#### Scenario: CA-33.3 Sin cupo
- **GIVEN** cupo disponible 0 y presupuesto suficiente
- **WHEN** se pide reservar una oferta
- **THEN** se rechaza con el motivo "sin cupo disponible"

### Requirement: Reservas simultáneas
Si dos solicitudes compiten por el último saldo del mismo programa, el sistema MUST aceptar solo una: la segunda MUST esperar al bloqueo, recalcular el disponible y, si ya no alcanza, rechazarse. (HU-33 FA-3, RNF de concurrencia)

#### Scenario: CA-33.4 Concurrencia
- **GIVEN** un disponible de 1.500
- **WHEN** se emiten al mismo tiempo dos ofertas de 1.000
- **THEN** solo una se reserva y la otra se rechaza

### Requirement: Liberación de una reserva
Cuando una oferta se rechaza o expira, una renovación se rechaza o una beca se revoca, el sistema MUST restar el monto no desembolsado del comprometido, MUST liberar el cupo si la reserva lo ocupaba y MUST registrar PresupuestoLiberado. Liberar una reserva ya liberada MUST NOT repetir el efecto. (HU-33 FA-4, CA-36.4)

#### Scenario: CA-33.5 Liberación
- **GIVEN** una oferta de 1.200 con su reserva
- **WHEN** la oferta expira y se libera la reserva
- **THEN** el comprometido baja 1.200 y el cupo disponible sube 1
- **AND** se registra PresupuestoLiberado

#### Scenario: Liberar dos veces
- **GIVEN** una reserva ya liberada
- **WHEN** se pide liberarla otra vez
- **THEN** el comprometido y el cupo no cambian y no se registra otro evento

#### Scenario: Liberar un origen sin reserva
- **GIVEN** una oferta que no tiene reserva en el programa
- **WHEN** se pide liberar su reserva
- **THEN** el sistema responde Reserva.NoEncontrada

### Requirement: Disponible nunca negativo
El presupuesto disponible de un programa MUST ser igual al total menos el comprometido menos el desembolsado y MUST NOT ser menor que cero tras cualquier secuencia de reservas y liberaciones. (HU-33 postcondiciones, CA-33.6, INV-PRG-04)

#### Scenario: CA-33.6 Nunca negativo
- **GIVEN** cualquier secuencia de reservas y liberaciones
- **WHEN** se consulta el programa
- **THEN** el disponible no es menor que cero

#### Scenario: Consultar las reservas del programa
- **GIVEN** un programa con reservas Vigentes y Liberadas
- **WHEN** la Dirección, el Administrador financiero o el Coordinador responsable consulta sus reservas
- **THEN** ve el comprometido, el disponible, el cupo disponible y cada reserva con su estado
- **AND** un Coordinador de otro programa recibe acceso denegado
