## ADDED Requirements

### Requirement: Valor predeterminado del despacho recurrente de Programas

Programas SHALL habilitar Hangfire si falta `Hangfire__Habilitado` o el valor está vacío o solo tiene espacios. Si el valor es `false`, SHALL omitir el registro de los trabajos recurrentes.

#### Scenario: Configuración vacía del entorno local

- **WHEN** Programas arranca con `Hangfire__Habilitado` vacío
- **THEN** registra el despacho recurrente del outbox sin error de conversión

#### Scenario: Desactivación explícita de Hangfire

- **WHEN** Programas arranca con `Hangfire__Habilitado=false`
- **THEN** no registra el despacho recurrente
