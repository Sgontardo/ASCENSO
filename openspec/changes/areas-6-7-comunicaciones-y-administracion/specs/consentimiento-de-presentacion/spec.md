# Spec Delta: consentimiento-de-presentacion

## Purpose

Permitir que cada becario decida, de forma explícita y revocable, si acepta ser presentado individualmente al donante que financia su beca y con qué datos, protegiendo siempre su información sensible (RF-33; HU-67).

## ADDED Requirements

### Requirement: Sin consentimiento por defecto
El sistema MUST considerar que todo becario no consiente ser presentado de forma individual mientras no otorgue su consentimiento de manera explícita. (RN-22, HU-67 FA-2, CA-67.1)

#### Scenario: Becario que nunca decidió
- **GIVEN** un becario que nunca entró a la sección de privacidad
- **WHEN** se genera un reporte de impacto para su donante
- **THEN** el becario solo aparece en los datos agregados y no en la sección individual

### Requirement: Otorgar el consentimiento
El sistema MUST permitir solo al propio becario, con una beca vigente, otorgar el consentimiento para esa beca indicando los datos autorizados entre nombre, universidad, carrera, promedio y un testimonio opcional, y MUST registrarlo con fecha, hora, beca y datos autorizados. (HU-67, CA-67.2)

#### Scenario: Becario acepta
- **GIVEN** una becaria con beca Activa en el programa A
- **WHEN** acepta ser presentada con nombre, carrera y testimonio
- **THEN** queda un consentimiento Otorgado para esa beca con fecha, hora y esos tres datos autorizados
- **AND** la becaria recibe una confirmación

#### Scenario: Otra persona intenta otorgarlo
- **GIVEN** la beca de un becario
- **WHEN** un Coordinador intenta otorgar el consentimiento en su nombre
- **THEN** el sistema le niega el acceso

### Requirement: Datos que nunca se comparten
El sistema MUST NOT permitir autorizar ni incluir en la presentación individual el ingreso familiar, la composición familiar ni la identificación del becario. (RN-22, CA-67.4)

#### Scenario: Consentimiento otorgado
- **GIVEN** un becario con consentimiento Otorgado
- **WHEN** aparece en la sección individual de un reporte de impacto
- **THEN** su perfil no incluye ingreso familiar, composición familiar ni identificación

### Requirement: Retirar el consentimiento
El sistema MUST permitir al becario retirar su consentimiento en cualquier momento, registrar el retiro con fecha y hora y aplicarlo a todo reporte generado después; los reportes ya enviados MUST NOT modificarse. (HU-67 FA-1, CA-67.3)

#### Scenario: Retiro antes de un reporte
- **GIVEN** un consentimiento retirado el 2027-03-01
- **WHEN** se genera un reporte de impacto el 2027-03-05
- **THEN** el becario no aparece de forma individual

#### Scenario: Reporte enviado antes del retiro
- **GIVEN** un reporte de impacto enviado el 2027-02-15 que incluía al becario
- **WHEN** el becario retira su consentimiento el 2027-03-01
- **THEN** el reporte enviado el 2027-02-15 se conserva sin cambios

### Requirement: Consentimiento de una beca que terminó
Cuando la beca queda Concluida o Revocada, el consentimiento MUST dejar de aplicarse a reportes de periodos posteriores. (HU-67 FA-3)

#### Scenario: Beca concluida
- **GIVEN** un becario con consentimiento Otorgado cuya beca quedó Concluida en 2026-2
- **WHEN** se genera el reporte de impacto del periodo 2027-1
- **THEN** el becario no aparece de forma individual

### Requirement: Historial del consentimiento
El sistema MUST conservar el historial completo de otorgamientos y retiros de cada consentimiento y registrarlos en la bitácora. (HU-67, RN-03)

#### Scenario: Otorgar, retirar y volver a otorgar
- **GIVEN** un becario que otorgó, retiró y volvió a otorgar su consentimiento
- **WHEN** la Dirección consulta la bitácora de esa beca
- **THEN** ve los tres cambios en orden, con fecha y hora
