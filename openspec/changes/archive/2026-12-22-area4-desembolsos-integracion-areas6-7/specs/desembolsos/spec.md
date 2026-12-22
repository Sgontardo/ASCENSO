## ADDED Requirements

### Requirement: Comprobante de desembolso para auditoría externa
`Ascenso.Desembolsos` MUST exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con rol `Integracion` (y `azp` igual a `DESEMBOLSOS_AUDITORIA_CLIENT_ID` si está configurada) para servir en PDF el `ComprobanteDeDesembolso` de pagos confirmados, con cuenta destino únicamente enmascarada y sin datos sensibles (RD-25, CA-72.4).

#### Scenario: Descarga de comprobante confirmado y pago devuelto
- **GIVEN** un desembolso con pago confirmado (en estado `Pagado` o posteriormente `Devuelto`)
- **WHEN** Reportería solicita `GET /internos/auditoria/documentos/{documentoId}` con JWT `Integracion` válido
- **THEN** responde `200 OK` con `application/pdf`, `Content-Disposition: attachment` y solo los últimos 4 dígitos enmascarados sin `NumeroCifrado` ni `TitularIdentificacion`

#### Scenario: Validación, autorización y desembolsos sin confirmar
- **GIVEN** `Guid.Empty`, un desembolso inexistente o sin pago confirmado (`Programado`, `Detenido`, `Fallido`) o una solicitud sin autorización válida
- **WHEN** se invoca `GET /internos/auditoria/documentos/{documentoId}`
- **THEN** responde `401`/`403` sin token o rol/`azp` válido, `400` para `Guid.Empty` y `404` cuando no existe comprobante confirmado

### Requirement: Entrega contable a Programas y soporte M2M en bus de eventos
En `docker-compose.yml`, `desembolsos` MUST configurar `DESEMBOLSOS_PROGRAMAS_EVENTOS_URL` por defecto hacia `http://programas:8080/internos/eventos`. Además, `PublicadorDeIntegracionHttp` MUST adjuntar JWT M2M cuando `DESEMBOLSOS_EVENTOS_CLIENT_ID` y `DESEMBOLSOS_EVENTOS_CLIENT_SECRET` estén configurados.

#### Scenario: Bus de eventos con y sin credenciales M2M
- **GIVEN** un evento en `desembolsos.outbox` despachado por `PublicadorDeIntegracionHttp`
- **WHEN** existen `DESEMBOLSOS_EVENTOS_CLIENT_ID` y `DESEMBOLSOS_EVENTOS_CLIENT_SECRET`
- **THEN** envía `Authorization: Bearer` obtenido por `client_credentials`
- **AND** si están vacíos continúa enviando sin cabecera para compatibilidad de transición
