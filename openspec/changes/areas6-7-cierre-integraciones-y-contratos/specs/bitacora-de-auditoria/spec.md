# Spec Delta

## ADDED Requirements

### Requirement: Bitácora de todos los servicios en la consolidación
Cada microservicio que toma decisiones sobre postulantes, becarios, programas o fondos MUST publicar cada registro de su bitácora local, y la bitácora consolidada MUST incluirlo una sola vez.

#### Scenario: Pago registrado por Desembolsos
- **GIVEN** Desembolsos confirma un pago y lo registra en su bitácora local
- **WHEN** el registro llega a la bitácora consolidada
- **THEN** aparece una sola vez con su actor, fecha, acción y entidad

#### Scenario: Programa aprobado por Programas
- **GIVEN** la Dirección aprueba la configuración de un programa
- **WHEN** se consulta la bitácora consolidada por ese programa
- **THEN** el registro de la aprobación aparece en orden cronológico
