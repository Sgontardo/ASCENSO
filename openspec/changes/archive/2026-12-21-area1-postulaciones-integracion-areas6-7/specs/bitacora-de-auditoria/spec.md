## ADDED Requirements

### Requirement: Publicación de RegistroDeBitacora y multidestino de eventos desde Postulaciones

The system MUST deliver outbox integration events from `Ascenso.Postulaciones` to all destinations configured in `EVENTOS_DESTINOS` (with `POSTULACIONES_EVENTOS_DESTINO_URL` fallback) and emit a deterministic `RegistroDeBitacora` envelope to Reportería without duplicating rows in `postulaciones.outbox` or leaking socioeconomic data.

#### Scenario: PublicadorDeIntegracionHttp entrega a múltiples destinos y publica RegistroDeBitacora hacia Reportería
- **WHEN** `EVENTOS_DESTINOS` contiene varios receptores incluido Reportería y se despacha un evento del outbox
- **THEN** el evento de dominio se entrega a cada destino y hacia Reportería se envía además un sobre `RegistroDeBitacora` con `eventoId` determinista derivado de `mensaje.EventoId`

#### Scenario: El RegistroDeBitacora emitido desde Postulaciones omite datos socioeconómicos y mantiene outbox idempotente
- **WHEN** se envía `RegistroDeBitacora` para un evento de perfil o postulación
- **THEN** no se crea una segunda fila en `postulaciones.outbox` y el campo `datos` omite `ingresoFamiliar`, `integrantes`, `composicionFamiliar`, contraseñas, tokens y códigos OTP
