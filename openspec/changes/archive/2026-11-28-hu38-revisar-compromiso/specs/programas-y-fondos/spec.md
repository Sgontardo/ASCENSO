## ADDED Requirements

### Requirement: Aprobación del compromiso
El sistema MUST permitir al Coordinador responsable del programa, con verificación en dos pasos y sin conflicto declarado con el becario, aprobar un compromiso En revisión de una beca Otorgada; al aprobarlo MUST cambiarlo a Aprobado, MUST habilitar los desembolsos de la beca y MUST registrar CompromisoAprobado para que la beca pase de Otorgada a Activa. (HU-38 pasos 3–6, RF-17, RN-17, RN-02)

#### Scenario: CA-38.1 Aprobación activa la beca
- **GIVEN** un compromiso En revisión de una beca Otorgada
- **WHEN** el Coordinador lo aprueba
- **THEN** el compromiso queda Aprobado y se registra CompromisoAprobado para activar la beca

#### Scenario: CA-38.2 Habilita desembolsos
- **GIVEN** una beca con el compromiso aprobado
- **WHEN** el Área 4 consulta si habilita desembolsos
- **THEN** la respuesta es que sí

#### Scenario: CA-38.5 Sin atajos
- **GIVEN** un compromiso Pendiente (no cargado)
- **WHEN** el Coordinador intenta aprobarlo
- **THEN** no se permite

#### Scenario: FA-3 Beca ya no Otorgada
- **GIVEN** una beca revocada mientras el compromiso estaba en revisión
- **WHEN** el Coordinador aprueba
- **THEN** no se aprueba y se informa que la beca ya no está Otorgada

#### Scenario: Conflicto declarado
- **GIVEN** un Coordinador que declaró conflicto con el becario
- **WHEN** intenta aprobar su compromiso
- **THEN** el servidor lo rechaza y el compromiso no aparece en su bandeja

### Requirement: Rechazo del compromiso con motivo
Al rechazar un compromiso En revisión, el sistema MUST exigir un motivo, MUST cambiarlo a Rechazado manteniendo la beca Otorgada y los desembolsos bloqueados, y MUST registrar CompromisoRechazado con el motivo y la fecha límite para volver a cargarlo. (HU-38 FA-1, FA-2)

#### Scenario: CA-38.3 Rechazo con motivo
- **GIVEN** un compromiso En revisión
- **WHEN** el Coordinador lo rechaza con el motivo "falta la firma"
- **THEN** queda Rechazado, los desembolsos siguen bloqueados y el becario recibe el motivo

#### Scenario: CA-38.4 Motivo obligatorio
- **GIVEN** un rechazo sin motivo
- **WHEN** se confirma
- **THEN** no se registra

### Requirement: Bandeja de compromisos por revisar
El sistema MUST mostrar al Coordinador los compromisos En revisión de sus programas con el becario, el programa, el archivo y la fecha de carga, sin los becarios con los que declaró conflicto. (HU-38 pasos 1–2)

#### Scenario: Bandeja del Coordinador
- **GIVEN** compromisos En revisión de su programa y de otro programa
- **WHEN** el Coordinador abre la bandeja
- **THEN** solo ve los de su programa
