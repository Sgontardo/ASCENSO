## ADDED Requirements

### Requirement: Consulta HTTP real de uso de periodo con política fail-closed
`Ascenso.Administracion` SHALL replace `ConsultaDeUsoDePeriodoNoDisponible` with an HTTP adapter querying Areas 1, 3, and 5 at `GET /internos/periodos/{codigo}/en-uso` using `administracion-calendario` M2M tokens. Outside `Development`, `UsoDePeriodo:UsarSimulado` MUST remain prohibited. Deletion SHALL proceed only when all three areas confirm `enUso: false`.

#### Scenario: Ninguna área reporta uso del periodo
- **WHEN** `DELETE /api/calendario/periodos/{codigo}` se ejecuta sobre un periodo `Futuro` y las Áreas 1, 3 y 5 responden `200` con `{ "enUso": false }` enviando JWT M2M válido
- **THEN** Administración permite eliminar el periodo y registra la operación en bitácora

#### Scenario: Al menos un área reporta el periodo en uso
- **WHEN** cualquiera de las Áreas 1, 3 o 5 responde `200` con `{ "enUso": true }`
- **THEN** Administración rechaza la eliminación con `422` y código `Calendario.PeriodoEnUso`

#### Scenario: Falla o respuesta inválida de un área aplica política fail-closed
- **WHEN** alguna de las tres áreas responde `401`, `403`, `404`, `5xx`, timeout, JSON inválido, o faltan URLs/credenciales fuera de `Development`
- **THEN** Administración no elimina el periodo y responde `503` con código `Integracion.UsoDePeriodoNoVerificable`
