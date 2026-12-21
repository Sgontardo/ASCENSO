## ADDED Requirements

### Requirement: Consumo idempotente de UsuarioDesactivado en Evaluación
`Ascenso.Evaluacion` MUST aceptar `UsuarioDesactivado` en `POST /internos/eventos` con JWT de rol `Integracion`, `ServicioInterno` o `Coordinador` con 2FA. Al procesarlo MUST desactivar al usuario en todos sus comités activos (liberando la jefatura si corresponde), anular sus evaluaciones `Asignada` o `EnBorrador` emitiendo `EvaluacionAnulada` y preservar las `Enviada`. (CA-75.5)

#### Scenario: CA-75.5 Desactivación en múltiples comités con evaluaciones pendientes y enviadas
- **GIVEN** un evaluador activo en dos comités (jefatura en uno) con una evaluación `EnBorrador` y otra `Enviada`
- **WHEN** llega `UsuarioDesactivado` con JWT válido y `eventoId` nuevo
- **THEN** queda inactivo en ambos comités y la jefatura queda libre
- **AND** la evaluación `EnBorrador` queda `Anulada` por `MiembroDesactivado` con `EvaluacionAnulada` emitido y la `Enviada` no cambia

#### Scenario: Idempotencia y validación de sobre
- **GIVEN** un evento `UsuarioDesactivado` ya procesado o con `usuarioId` faltante o `Guid.Empty`
- **WHEN** se envía a `POST /internos/eventos`
- **THEN** el duplicado devuelve `200 OK` sin repetir efectos y el inválido devuelve `400 Bad Request`
- **AND** sin JWT la ruta responde `401 Unauthorized`

### Requirement: Documentos de soporte de auditoría en Evaluación
`Ascenso.Evaluacion` MUST exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con rol `Integracion` (y `azp` configurado si existe) para servir `ActaDelComite` (ranking `Emitido` por `cicloId`) y `CasoLimiteDelComite` (caso límite resuelto por `casoLimiteId`) como `application/pdf` sin datos socioeconómicos ni `identificacion` (RD-25).

#### Scenario: Descarga de acta de ranking emitido y caso límite resuelto
- **GIVEN** un ranking `Emitido` y un caso límite resuelto
- **WHEN** Reportería solicita `GET /internos/auditoria/documentos/{documentoId}` con JWT válido
- **THEN** responde `200 OK` con `Content-Type: application/pdf`, `Content-Disposition: attachment` y contenido PDF válido sin datos sensibles

#### Scenario: Errores de acceso, validación y disponibilidad
- **GIVEN** un ranking `Preliminar`, un caso límite pendiente, un id inexistente, `Guid.Empty` o un cliente no autorizado
- **WHEN** se invoca `GET /internos/auditoria/documentos/{documentoId}`
- **THEN** responde `401`/`403` sin autorización válida, `400` para `Guid.Empty` y `404` cuando no existe el documento definitivo
