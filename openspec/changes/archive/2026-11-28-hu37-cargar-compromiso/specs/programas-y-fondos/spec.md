## ADDED Requirements

### Requirement: Carga del compromiso firmado
El sistema MUST permitir al becario dueño cargar el compromiso firmado mientras esté Pendiente o Rechazado y su beca Otorgada, MUST validar formato y tamaño (PDF, JPG o PNG, hasta 10 MB), MUST guardarlo en Firebase asociado a la beca como una versión nueva sin borrar las anteriores, MUST cambiar el compromiso a En revisión y MUST registrar CompromisoCargado. (HU-37 pasos 3–5, RF-17, RD-01)

#### Scenario: CA-37.1 Carga válida
- **GIVEN** un compromiso Pendiente
- **WHEN** el becario carga un PDF firmado
- **THEN** queda En revisión, el archivo está en Firebase y se registra CompromisoCargado para notificar al Coordinador

#### Scenario: CA-37.2 Recarga tras rechazo
- **GIVEN** un compromiso Rechazado
- **WHEN** el becario carga una versión nueva
- **THEN** queda En revisión y la versión rechazada se conserva

#### Scenario: FA-1 Archivo inválido
- **GIVEN** un archivo que no es PDF, JPG ni PNG o que supera 10 MB
- **WHEN** el becario lo carga
- **THEN** no se guarda y se indican los formatos y el tamaño permitidos

#### Scenario: FA-4 Compromiso ya en revisión
- **GIVEN** un compromiso En revisión
- **WHEN** el becario intenta otra carga
- **THEN** se rechaza hasta que el Coordinador resuelva

#### Scenario: CA-37.5 Programa sin compromiso
- **GIVEN** una beca de un programa que no exige compromiso
- **WHEN** se busca la acción de carga
- **THEN** no existe compromiso para esa beca

#### Scenario: Descargar el compromiso
- **GIVEN** un compromiso Pendiente
- **WHEN** el becario lo descarga
- **THEN** recibe un PDF con las obligaciones del programa, sus datos y los de su beca

### Requirement: Desembolsos bloqueados sin compromiso aprobado
Mientras el compromiso de una beca no esté Aprobado, el sistema MUST informar que la beca no habilita desembolsos; una beca de un programa sin compromiso MUST habilitarlos. (RN-17, CA-37.3)

#### Scenario: CA-37.3 Bloqueo de desembolsos
- **GIVEN** un compromiso En revisión
- **WHEN** el Área 4 consulta si la beca habilita desembolsos
- **THEN** la respuesta es que no

#### Scenario: Programa sin compromiso habilita desembolsos
- **GIVEN** una beca sin compromiso
- **WHEN** se consulta
- **THEN** la respuesta es que sí

### Requirement: Alerta de compromiso no entregado a tiempo
Cuando un compromiso Pendiente o Rechazado supera su fecha límite de entrega, el sistema MUST registrar CompromisoNoEntregadoATiempo una sola vez para alertar al Coordinador; la beca MUST seguir Otorgada y el becario MUST poder cargarlo todavía. (HU-37 FA-3, CA-37.4)

#### Scenario: CA-37.4 Vencimiento
- **GIVEN** un compromiso Pendiente con fecha límite vencida
- **WHEN** corre el proceso diario
- **THEN** se registra CompromisoNoEntregadoATiempo y el compromiso sigue admitiendo la carga

#### Scenario: Alerta una sola vez
- **GIVEN** un compromiso ya alertado
- **WHEN** el proceso corre otra vez
- **THEN** no se registra otra alerta
