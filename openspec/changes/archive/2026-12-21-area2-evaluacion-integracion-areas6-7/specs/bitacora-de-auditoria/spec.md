## ADDED Requirements

### Requirement: Emisión de RegistroDeBitacora desde Evaluación hacia Reportería
Al despachar eventos de integración hacia un destino de Reportería (host con `reporteria` o `EVALUACION_BITACORA_DESTINO_URL`), `Ascenso.Evaluacion` MUST emitir además un sobre común `RegistroDeBitacora` con `eventoId` determinista derivado del mensaje de outbox y sin duplicar filas en `evaluacion.outbox`. Los campos sensibles RD-25 MUST eliminarse antes del envío.

#### Scenario: Consolidación hacia Reportería sin duplicar outbox
- **GIVEN** un evento confirmado en `evaluacion.bitacora` y `evaluacion.outbox` con destino `http://reporteria:8080/internos/eventos`
- **WHEN** el publicador HTTP despacha el mensaje
- **THEN** envía el evento de dominio y un `RegistroDeBitacora` con `eventoId` determinista, sin `identificacion`, contraseñas, tokens, OTP ni datos socioeconómicos
- **AND** `evaluacion.outbox` conserva una sola fila y otros destinos no reciben el sobre de bitácora

#### Scenario: Enrutamiento en Docker Compose
- **GIVEN** la configuración de `docker-compose.yml`
- **WHEN** se valida el archivo de Compose
- **THEN** `evaluacion` define `AREA7_AUTORIZACION_URL` y `EVENTOS_DESTINOS` con `comunicaciones` y `reporteria`
- **AND** `administracion` incluye `http://evaluacion:8080/internos/eventos` en `EVENTOS_DESTINOS`
