## ADDED Requirements

### Requirement: Descarga HTTP real de documentos de soporte con política fail-soft
`Ascenso.Reporteria` SHALL replace `RecuperadorDeDocumentosNoDisponible` with an HTTP adapter routing each `TiposDeDocumento` entry to Areas 2, 3, or 4 (`GET /internos/auditoria/documentos/{documentoId}`) using `reporteria-auditoria` M2M tokens. Outside `Development`, `DocumentosDeAuditoria:UsarSimulado` MUST remain prohibited. Failures MUST preserve fail-soft ZIP generation via `faltantes.csv`.

#### Scenario: Descarga exitosa enrutada por tipo de documento con JWT M2M
- **WHEN** se arma un paquete de auditoría con comprobantes (Área 4), cartas o convenios (Área 3) y actas o casos límite (Área 2)
- **THEN** Reportería consulta el servicio dueño correspondiente con `Authorization: Bearer`, sanea el nombre de `Content-Disposition` e incluye cada archivo en el ZIP

#### Scenario: Error HTTP o documento faltante no aborta el paquete ZIP
- **WHEN** un servicio dueño responde `404`, `401`, `403`, `5xx`, timeout o falta la URL configurada para ese tipo de documento
- **THEN** Reportería anota el documento en `faltantes.csv` con un motivo distinguible y completa la exportación en estado `Generada` si existen movimientos
