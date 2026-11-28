## ADDED Requirements

### Requirement: Aceptación de la oferta de beca
El sistema MUST aceptar la respuesta a una oferta Emitida solo del postulante dueño y antes de su fecha límite según la hora del servidor, y MUST revalidar la regla B de no doble beneficio. Al aceptar MUST cambiar la oferta a Aceptada, MUST registrar OfertaAceptada con el identificador de la beca para que el Área 5 la cree en Otorgada (y la active si el programa no exige compromiso), MUST habilitar al Becario y, si el programa exige compromiso, MUST crear el compromiso Pendiente con su fecha límite de entrega. La postulación MUST seguir Otorgada. (HU-35 pasos 3–8, FA-1, RF-16, RD-11)

#### Scenario: CA-35.1 Aceptar sin compromiso
- **GIVEN** una oferta Emitida de un programa que no exige compromiso
- **WHEN** el postulante acepta antes de la fecha límite
- **THEN** la oferta queda Aceptada
- **AND** se registra OfertaAceptada sin compromiso para que el Área 5 cree la beca y la active

#### Scenario: CA-35.2 Aceptar con compromiso
- **GIVEN** un programa que exige compromiso
- **WHEN** el postulante acepta
- **THEN** el compromiso queda Pendiente con su fecha límite de entrega y no habilita desembolsos

#### Scenario: Becario único
- **GIVEN** un postulante que ya es becario por otra oferta
- **WHEN** acepta una segunda oferta
- **THEN** se reutiliza el mismo becario

#### Scenario: CA-35.4 Fuera de plazo
- **GIVEN** una fecha límite 2026-12-10 23:59
- **WHEN** el postulante acepta el 2026-12-11 00:05
- **THEN** se rechaza la respuesta con Oferta.Vencida

#### Scenario: CA-35.6 Doble beneficio
- **GIVEN** un postulante con una beca de cobertura completa vigente
- **WHEN** acepta otra oferta de cobertura completa
- **THEN** no se acepta, la oferta sigue Emitida y se informa el motivo

#### Scenario: Oferta de otro postulante
- **GIVEN** una oferta de otro postulante
- **WHEN** un postulante intenta responderla
- **THEN** se rechaza con Oferta.NoEsDelPostulante

### Requirement: Rechazo de la oferta de beca
Al rechazar una oferta Emitida dentro de su plazo, el sistema MUST cambiarla a Rechazada con el motivo opcional del postulante, MUST liberar su reserva de presupuesto y cupo y MUST registrar OfertaRechazada. No MUST crearse beca y la postulación MUST seguir Otorgada. (HU-35 FA-2, CA-35.3, CA-35.5)

#### Scenario: CA-35.3 Rechazar
- **GIVEN** una oferta de 600
- **WHEN** el postulante la rechaza
- **THEN** la oferta queda Rechazada, el comprometido baja 600 y el cupo sube 1
- **AND** se registra OfertaRechazada para proponer al siguiente de la lista de espera

#### Scenario: CA-35.5 Postulación intacta
- **GIVEN** una oferta rechazada
- **WHEN** se revisan los eventos publicados
- **THEN** no hay ningún cambio de estado de la postulación

### Requirement: Respuestas sin efecto
Una segunda respuesta a una oferta ya Aceptada o Rechazada MUST NOT tener efecto y el sistema MUST informar su estado; dos respuestas simultáneas MUST aplicarse solo una vez. (HU-35 FA-5)

#### Scenario: FA-5 Respuesta repetida
- **GIVEN** una oferta ya Aceptada
- **WHEN** el postulante la rechaza
- **THEN** no cambia y se informa que ya está Aceptada
