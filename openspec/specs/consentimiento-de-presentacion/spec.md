# consentimiento-de-presentacion Specification

## Purpose

Registrar la decisión del becario sobre qué datos suyos se pueden mostrar a los donantes de su programa, con su historial (Área 6, HU-67).

## Requirements

### Requirement: Sin consentimiento por defecto
El sistema MUST considerar que todo becario no consiente ser presentado de forma individual mientras no otorgue su consentimiento de manera explícita. (RN-22, HU-67 FA-2, CA-67.1)

#### Scenario: CA-67.1 Becario que nunca decidió
- **GIVEN** un becario que nunca entró a la sección de privacidad
- **WHEN** se genera un reporte de impacto para su donante
- **THEN** el becario solo aparece en los datos agregados y no en la sección individual

### Requirement: Información previa al consentimiento
Antes de otorgar el consentimiento, el sistema MUST mostrar al becario qué donantes financian su programa, qué datos se compartirían si acepta y que nunca se comparten ingreso familiar, composición familiar ni identificación. (HU-67 pasos 1 y 2)

#### Scenario: Sección de privacidad
- **GIVEN** un becario con beca Activa en un programa financiado por el donante Fundación Delta
- **WHEN** abre Mi beca › Privacidad
- **THEN** ve a Fundación Delta como donante de su programa
- **AND** ve los datos que se compartirían y los que nunca se comparten

### Requirement: Otorgar el consentimiento
El sistema MUST permitir solo al propio becario, con una beca vigente, otorgar el consentimiento para esa beca indicando los datos autorizados entre nombre, universidad, carrera, promedio y un testimonio opcional. MUST registrarlo con fecha, hora, beca y datos autorizados, registrar ConsentimientoOtorgado y enviar una confirmación al becario. (HU-67 pasos 3 y 4, CA-67.2)

#### Scenario: CA-67.2 Becario acepta
- **GIVEN** una becaria con beca Activa en el programa A
- **WHEN** acepta ser presentada con nombre, carrera y testimonio
- **THEN** queda un consentimiento Otorgado para esa beca con fecha, hora y esos tres datos autorizados
- **AND** se registra ConsentimientoOtorgado
- **AND** la becaria recibe una confirmación

#### Scenario: Otra persona intenta otorgarlo
- **GIVEN** la beca de un becario
- **WHEN** un Coordinador intenta otorgar el consentimiento en su nombre
- **THEN** el sistema le niega el acceso

#### Scenario: Beca no vigente
- **GIVEN** un becario cuya única beca está Revocada
- **WHEN** intenta otorgar el consentimiento
- **THEN** el sistema lo rechaza e informa que no tiene una beca vigente

### Requirement: Datos que nunca se comparten
El sistema MUST NOT permitir autorizar ni incluir en la presentación individual el ingreso familiar, la composición familiar ni la identificación del becario. (RN-22, CA-67.4)

#### Scenario: CA-67.4 Consentimiento otorgado
- **GIVEN** un becario con consentimiento Otorgado
- **WHEN** aparece en la sección individual de un reporte de impacto
- **THEN** su perfil no incluye ingreso familiar, composición familiar ni identificación

#### Scenario: Intento de autorizar un dato prohibido
- **GIVEN** un becario otorgando su consentimiento
- **WHEN** la solicitud incluye la identificación entre los datos autorizados
- **THEN** el sistema rechaza el consentimiento

### Requirement: Retirar el consentimiento
El sistema MUST permitir al becario retirar su consentimiento en cualquier momento, registrar el retiro con fecha y hora como ConsentimientoRetirado y aplicarlo a todo reporte generado después. Los reportes ya enviados MUST NOT modificarse. (HU-67 FA-1, CA-67.3)

#### Scenario: CA-67.3 Retiro antes de un reporte
- **GIVEN** un consentimiento retirado el 2027-03-01
- **WHEN** se genera un reporte de impacto el 2027-03-05
- **THEN** el becario no aparece de forma individual

#### Scenario: Reporte enviado antes del retiro
- **GIVEN** un reporte de impacto enviado el 2027-02-15 que incluía al becario
- **WHEN** el becario retira su consentimiento el 2027-03-01
- **THEN** el reporte enviado el 2027-02-15 se conserva sin cambios
- **AND** se registra ConsentimientoRetirado

### Requirement: Consentimiento de una beca que terminó
Cuando la beca queda Concluida o Revocada, el consentimiento MUST dejar de aplicarse a reportes de periodos posteriores. (HU-67 FA-3)

#### Scenario: FA-3 Beca concluida
- **GIVEN** un becario con consentimiento Otorgado cuya beca quedó Concluida en 2026-2
- **WHEN** se genera el reporte de impacto del periodo 2027-1
- **THEN** el becario no aparece de forma individual

#### Scenario: Periodo anterior al fin de la beca
- **GIVEN** un becario con consentimiento Otorgado cuya beca quedó Revocada en 2027-1
- **WHEN** se genera el reporte de impacto del periodo 2026-2
- **THEN** el becario aparece en la sección individual con los datos que autorizó

### Requirement: Historial del consentimiento
El sistema MUST conservar el historial completo de otorgamientos y retiros de cada consentimiento y registrarlos en la bitácora. (HU-67 postcondiciones, RN-03)

#### Scenario: Otorgar, retirar y volver a otorgar
- **GIVEN** un becario que otorgó, retiró y volvió a otorgar su consentimiento
- **WHEN** la Dirección consulta la bitácora de esa beca
- **THEN** ve los tres cambios en orden, con fecha y hora
