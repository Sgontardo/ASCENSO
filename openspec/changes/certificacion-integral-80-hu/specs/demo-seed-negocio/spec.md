## ADDED Requirements

### Requirement: Certificación integral trazable con escenarios independientes

La semilla de certificación MUST separar los escenarios mutables por identificadores reservados para cada lote y MUST preservar los estados alcanzados. La guía MUST vincular HU‑01 a HU‑80 con sus RF, precondiciones, casos positivos, negativos, excepcionales y rutas de integración.

#### Scenario: Repetición después de ejecutar una transición

- **WHEN** se ejecuta un segundo lote o se repite el primero después de efectuar una transición en un escenario
- **THEN** el segundo lote tiene sus propios identificadores y la transición del primero se conserva

#### Scenario: Verificación de solo lectura

- **WHEN** se verifica un lote previamente sembrado
- **THEN** la herramienta comprueba la existencia, titularidad y referencias coordinadas sin restablecer datos
- **AND** diferencia las entradas precargadas de las operaciones que deben demostrarse ejecutando la aplicación

#### Scenario: Certificación de un contrato entre servicios

- **WHEN** se realiza una operación real de un flujo de integración
- **THEN** el procedimiento de certificación comprueba el resultado en el origen y el efecto en el consumidor
- **AND** registra la evidencia correlacionada y comprueba que la repetición de la entrega no duplica sus efectos
