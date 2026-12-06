## ADDED Requirements

### Requirement: Alerta al vencer la fecha límite del reporte
Al vencer la fecha límite del reporte de un periodo, el sistema MUST identificar cada beca Activa, Renovada o Suspendida que cubrió el periodo y no tiene reporte (ni del becario ni de la universidad), MUST registrar ReporteAcademicoNoEntregado, MUST notificar al Becario que su reporte está vencido y qué debe hacer, y MUST enviar al Coordinador responsable un resumen con los becarios sin reporte, los días de atraso y el enlace a cada beca. (RF-24, RN-14, CA-53.1)

#### Scenario: CA-53.1 Alerta
- **GIVEN** una beca Activa que cubrió 2026-2 sin reporte
- **WHEN** vence la fecha límite
- **THEN** el Becario y el Coordinador reciben la alerta
- **AND** se registra ReporteAcademicoNoEntregado

#### Scenario: CA-53.2 Con reporte no alerta
- **GIVEN** una beca con reporte de la universidad
- **WHEN** vence la fecha límite
- **THEN** no hay alerta

#### Scenario: Beca de un periodo que no cubrió
- **GIVEN** una beca Concluida antes del periodo
- **WHEN** vence la fecha límite del periodo
- **THEN** no hay alerta

### Requirement: Repetición del aviso y propuesta de consecuencia
Mientras no llegue el reporte, el sistema MUST repetir el aviso al Becario y al Coordinador cada 7 días (configurable) y, en el tercer aviso, MUST proponer al Coordinador aplicar la consecuencia del programa por incumplimiento, sin cambiar la beca. (FA-1, RD-19)

#### Scenario: CA-53.3 Repetición
- **GIVEN** una beca sin reporte 14 días después del vencimiento
- **WHEN** se ejecuta el proceso
- **THEN** se enviaron 3 avisos y el Coordinador recibió la propuesta de consecuencia

#### Scenario: La propuesta no cambia la beca
- **GIVEN** una propuesta de consecuencia por reporte no entregado
- **WHEN** el Coordinador aún no decide
- **THEN** la beca conserva su estado

### Requirement: Becas en pausa
El sistema MUST NOT alertar el reporte de una beca Suspendida por pausa solicitada que no cursó el periodo. (FA-2, RN-21)

#### Scenario: CA-53.4 Pausa
- **GIVEN** una beca en pausa durante todo el periodo
- **WHEN** vence la fecha límite
- **THEN** no se alerta

### Requirement: Fin de las alertas cuando llega el reporte
Cuando se reciba el reporte, aun tarde y de cualquier origen, el sistema MUST detener las alertas de esa beca y ese periodo. (FA-3)

#### Scenario: Reporte tardío detiene las alertas
- **GIVEN** una beca con dos avisos enviados
- **WHEN** el Becario entrega su reporte con marca de tardía
- **THEN** no se envían más avisos de ese periodo

### Requirement: Proceso interrumpido sin duplicados
Si el proceso se interrumpe, al reanudarse MUST NOT repetir los avisos ya enviados el mismo día para una beca y periodo. (FA-4)

#### Scenario: Reanudación
- **GIVEN** un proceso interrumpido tras avisar a una parte de las becas
- **WHEN** se reanuda el mismo día
- **THEN** solo avisa a las becas pendientes

### Requirement: Bitácora de la alerta
Cada ReporteAcademicoNoEntregado MUST quedar en la bitácora con la beca, el periodo, el número de aviso, la fecha y la hora, guardado junto con el cambio. Los registros MUST NOT poder editarse ni eliminarse. Una falla al notificar MUST NOT revertir el registro. (RN-03)

#### Scenario: Registro en bitácora
- **GIVEN** una beca sin reporte vencido
- **WHEN** se envía el aviso
- **THEN** la bitácora contiene ReporteAcademicoNoEntregado con la beca, el periodo, el número de aviso, la fecha y la hora

#### Scenario: Falla de la notificación
- **GIVEN** un aviso registrado
- **WHEN** falla el envío
- **THEN** el registro permanece y el envío se reintenta
