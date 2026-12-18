## ADDED Requirements

### Requirement: Obtención del reporte desde la universidad
Para cada universidad con convenio de intercambio de datos vigente, el sistema MUST obtener por su API el reporte académico de los becarios con beca que cubrió el periodo, una vez abierto el seguimiento, y MUST registrarlo con origen Universidad. MUST obtener un solo reporte por beca y periodo aunque el proceso se repita. (RF-24, CA-52.1)

#### Scenario: CA-52.1 Certificación
- **GIVEN** una universidad con intercambio de datos y un becario con beca en 2026-2
- **WHEN** termina 2026-2 y se ejecuta la consulta
- **THEN** existe un reporte de ese periodo con origen Universidad
- **AND** se registra ReporteAcademicoCertificadoPorUniversidad

#### Scenario: Proceso repetido
- **GIVEN** un becario cuyo reporte de la universidad ya fue registrado
- **WHEN** el proceso se ejecuta otra vez
- **THEN** no se registra otro reporte

#### Scenario: Universidad sin intercambio de datos
- **GIVEN** una universidad sin intercambio de datos activado
- **WHEN** se ejecuta el proceso
- **THEN** no se consulta y el becario entrega su reporte por la vía de HU-51

### Requirement: Normalización a una escala común
El sistema MUST traducir cada respuesta al formato común de la Fundación sin importar el de la universidad, conservando la proporción del promedio sobre la escala común de 0 a 20. MUST validar rangos y campos obligatorios antes de registrar. (CA-52.2, RD-01)

#### Scenario: CA-52.2 Normalización
- **GIVEN** dos universidades que responden promedio 8,4 en escala 0–10 y 16,8 en escala 0–20
- **WHEN** se registran los reportes
- **THEN** ambos quedan con promedio 16,8 en la escala común

#### Scenario: FA-3 Datos inválidos
- **GIVEN** una respuesta con un valor fuera de rango o incompleta
- **WHEN** el sistema la valida
- **THEN** no registra el reporte, guarda la respuesta para revisión y alerta al Coordinador
- **AND** continúa con el siguiente becario

### Requirement: Prevalencia del reporte de la universidad
Si existen un reporte del becario y uno de la universidad, el vigente MUST ser el de la universidad y el del becario MUST conservarse. Si difieren, el caso MUST marcarse "Discrepancia de reporte" y MUST alertarse al Coordinador. (RD-17, INV-SEG-03)

#### Scenario: CA-52.3 Prevalece la universidad
- **GIVEN** un reporte del becario con promedio 17
- **WHEN** la universidad certifica promedio 15
- **THEN** el reporte vigente es el de 15 y el del becario se conserva
- **AND** el caso queda marcado para el Coordinador y se registra DiscrepanciaDeReporteDetectada

#### Scenario: Reportes que coinciden
- **GIVEN** un reporte del becario idéntico en sus valores al de la universidad
- **WHEN** la universidad lo certifica
- **THEN** el de la universidad es el vigente y el caso no se marca

### Requirement: Fallas de la API de la universidad
Si la API no está disponible, el sistema MUST reintentar en segundo plano 3 veces espaciadas (configurable), MUST NOT bloquear al resto de becarios y, si sigue fallando, MUST alertar al Coordinador y a la Dirección. El becario MUST conservar la vía de HU-51. (CA-52.4, FA-1)

#### Scenario: CA-52.4 API caída
- **GIVEN** una API que falla en los 3 intentos
- **WHEN** termina el último intento
- **THEN** el Coordinador y la Dirección reciben la alerta y se registra ConsultaAUniversidadFallida
- **AND** el becario puede entregar su reporte por HU-51

#### Scenario: La falla de una universidad no detiene a las demás
- **GIVEN** dos universidades y una API caída
- **WHEN** se ejecuta el proceso
- **THEN** los becarios de la otra universidad se procesan normalmente

### Requirement: Becario no reconocido y retiro informado
Si la universidad no reconoce al becario, el sistema MUST marcarlo "sin certificación de la universidad" y alertar al Coordinador. Si informa que el becario se retiró, MUST registrarlo y alertar al Coordinador como posible causa de revocación, sin cambiar el estado de la beca. (FA-2, FA-5, CA-52.6, INV-SEG-10)

#### Scenario: Becario no encontrado
- **GIVEN** una universidad que no reconoce la identificación de un becario
- **WHEN** responde la consulta
- **THEN** el becario queda marcado sin certificación y el Coordinador recibe la alerta
- **AND** el proceso continúa con el siguiente

#### Scenario: CA-52.6 Retiro informado
- **GIVEN** una respuesta con estado de matrícula "retirado"
- **WHEN** el sistema la registra
- **THEN** el Coordinador recibe la alerta de posible revocación
- **AND** la beca conserva su estado

### Requirement: Notificación al becario y evaluación
Al registrarse el reporte certificado, el sistema MUST notificar al Becario que su universidad lo certificó y qué condiciones propias del programa debe completar. Cuando el reporte quede completo MUST dejarlo disponible para la evaluación de permanencia. (HU-52 pasos 7 y 8)

#### Scenario: Reporte completo
- **GIVEN** un programa cuyas condiciones informa íntegramente la universidad
- **WHEN** se registra el reporte certificado
- **THEN** el Becario es notificado y el reporte queda disponible para evaluar

#### Scenario: Faltan condiciones propias del programa
- **GIVEN** un programa que exige horas de servicio que la universidad no informa
- **WHEN** se registra el reporte certificado
- **THEN** el Becario es notificado de que debe completar las horas de servicio
- **AND** la evaluación espera a que las complete

### Requirement: Credenciales fuera del código
Las credenciales y la dirección de la API de cada universidad MUST leerse de la configuración del entorno y MUST NOT aparecer en el repositorio, en la bitácora ni en los registros técnicos. (CA-52.5)

#### Scenario: CA-52.5 Sin credenciales en el código
- **GIVEN** la configuración de una universidad
- **WHEN** se revisa el repositorio y los registros
- **THEN** sus credenciales se leen de variables de entorno y no aparecen

### Requirement: Bitácora de la certificación
Cada reporte certificado, discrepancia y consulta fallida MUST quedar en la bitácora con el origen, la beca, el periodo, la fecha y la hora, guardada junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. La falla de una notificación MUST NOT revertir el registro. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** un reporte certificado por la universidad
- **WHEN** se guarda
- **THEN** la bitácora contiene ReporteAcademicoCertificadoPorUniversidad con la universidad como origen, la beca, el periodo, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** un reporte certificado registrado
- **WHEN** falla el envío de la notificación
- **THEN** el reporte queda guardado y la notificación se reintenta
