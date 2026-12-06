## ADDED Requirements

### Requirement: Evaluación de todas las condiciones de permanencia
Con cada reporte académico completo, el sistema MUST evaluar todas las condiciones de permanencia configuradas en el programa según su tipo, MUST registrar el resultado Cumple o No cumple con la lista de condiciones incumplidas (valor esperado y obtenido) y MUST cambiar el reporte a Evaluado. El resultado MUST ser Cumple si y solo si todas las condiciones se cumplen. (RF-25, INV-SEG-05)

#### Scenario: CA-54.1 Cumple
- **GIVEN** las condiciones promedio ≥ 15 y reprobadas ≤ 1
- **WHEN** se evalúa un reporte con 16,5 y 0 reprobadas
- **THEN** el resultado es Cumple y el reporte queda Evaluado
- **AND** se registra PermanenciaCumplida y el Becario es informado

#### Scenario: CA-54.2 Todas las condiciones
- **GIVEN** un programa que exige promedio ≥ 15 y 40 horas de servicio
- **WHEN** se evalúa un reporte con 16 y 20 horas
- **THEN** el resultado es No cumple por horas de servicio, aunque el promedio cumpla

#### Scenario: Condiciones de archivo y de texto
- **GIVEN** una condición de informe de voluntariado de tipo archivo
- **WHEN** el reporte no trae el archivo
- **THEN** esa condición se registra incumplida

### Requirement: Consecuencia más severa
Si el resultado es No cumple, el sistema MUST registrar PermanenciaIncumplida y MUST tomar la consecuencia más severa configurada entre las condiciones incumplidas, con el orden revocación > suspensión > llamado de atención. (INV-SEG-06, RD-19)

#### Scenario: CA-54.3 Consecuencia más severa
- **GIVEN** dos condiciones incumplidas con consecuencias "llamado de atención" y "suspensión"
- **WHEN** se evalúa
- **THEN** se propone la suspensión

### Requirement: Llamado de atención automático
Si la consecuencia es llamado de atención, el sistema MUST aplicarlo automáticamente, MUST registrar LlamadoDeAtencionRegistrado sin cambiar el estado de la beca y MUST notificar al Becario la condición incumplida y qué debe lograr el próximo periodo. (FA-2)

#### Scenario: CA-54.4 Llamado automático
- **GIVEN** una sola condición incumplida con consecuencia "llamado de atención"
- **WHEN** se evalúa
- **THEN** el llamado queda registrado y el Becario es notificado
- **AND** la beca no cambia de estado

### Requirement: Suspensión y revocación solo como propuesta
Si la consecuencia es suspensión o revocación, el sistema MUST registrar una propuesta pendiente, MUST notificar al Coordinador para decidir e informar al Becario la condición incumplida y que su caso está en revisión, y MUST NOT cambiar el estado de la beca. (FA-3, RD-19)

#### Scenario: CA-54.5 Sin cambio automático grave
- **GIVEN** una propuesta de revocación
- **WHEN** el Coordinador aún no decide
- **THEN** la beca sigue en su estado

#### Scenario: Aviso al Coordinador y al Becario
- **GIVEN** una evaluación con propuesta de suspensión
- **WHEN** se registra la propuesta
- **THEN** el Coordinador recibe la notificación para decidir y el Becario recibe la condición incumplida y que su caso está en revisión

### Requirement: Reporte vigente y discrepancia
La evaluación MUST usar el reporte vigente del periodo (el de la universidad si existe). Si el caso está marcado "Discrepancia de reporte", MUST evaluar con el de la universidad y MUST advertir al Coordinador. (FA-4, RD-17)

#### Scenario: Evaluación con discrepancia
- **GIVEN** un reporte del becario con promedio 17 y uno de la universidad con 13 y un mínimo de 15
- **WHEN** se evalúa
- **THEN** se usa el promedio 13 y el resultado es No cumple
- **AND** el Coordinador recibe la advertencia de discrepancia

### Requirement: Reevaluación al corregir el reporte
Si el reporte se reemplaza antes de aplicarse la consecuencia, el sistema MUST repetir la evaluación y MUST conservar la anterior en el historial. (FA-5, INV-SEG-07)

#### Scenario: Reporte corregido
- **GIVEN** una evaluación No cumple con propuesta pendiente
- **WHEN** llega un reporte certificado de la universidad (HU-52) o el Coordinador corrige el reporte antes de que se decida
- **THEN** se repite la evaluación, la anterior se conserva y la propuesta anterior se cierra como no aplicable

### Requirement: Claridad para el becario
El Becario MUST poder consultar, para un No cumple, cada condición incumplida con el valor esperado, el obtenido y el siguiente paso. El acceso MUST limitarse a su propia beca. (CA-54.6, RD-23)

#### Scenario: CA-54.6 Claridad para el becario
- **GIVEN** una evaluación No cumple
- **WHEN** el Becario consulta
- **THEN** ve cada condición incumplida con el valor esperado, el obtenido y el siguiente paso

#### Scenario: Evaluación de otra beca
- **GIVEN** un Becario autenticado
- **WHEN** consulta la evaluación de la beca de otro becario
- **THEN** el sistema le niega el acceso

### Requirement: Bitácora de la evaluación
Cada resultado MUST quedar en la bitácora con la beca, el periodo, las condiciones incumplidas, la fecha y la hora mediante PermanenciaCumplida, PermanenciaIncumplida o LlamadoDeAtencionRegistrado, guardado junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. Una falla al notificar MUST NOT revertir la evaluación. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una evaluación No cumple
- **WHEN** se guarda
- **THEN** la bitácora contiene PermanenciaIncumplida con la beca, el periodo, las condiciones, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** una evaluación registrada
- **WHEN** falla el envío de la notificación
- **THEN** la evaluación queda guardada y la notificación se reintenta
