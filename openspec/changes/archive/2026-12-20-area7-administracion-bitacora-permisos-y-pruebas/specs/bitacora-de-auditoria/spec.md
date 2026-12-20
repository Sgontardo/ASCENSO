# Spec Delta

## ADDED Requirements

### Requirement: Publicación de RegistroDeBitacora desde Administración
Por cada evento de dominio confirmado en `Ascenso.Administracion`, su unidad de trabajo MUST encolar en el outbox, en la misma transacción, un mensaje de tipo `RegistroDeBitacora` con el `eventoId` de origen, acción, agregado, actor, rol, instante y datos saneados (sin contraseñas, códigos OTP ni identificación), para su consolidación idempotente en `Ascenso.Reporteria`. (RF-35, HU-70, RN-03, RD-25)

#### Scenario: Decisión de Administración genera evento de dominio y RegistroDeBitacora en el outbox
- **GIVEN** una decisión confirmada en `Ascenso.Administracion` (como `PeriodoAcademicoCreado` o `UsuarioInternoCreado`)
- **WHEN** se confirma la unidad de trabajo
- **THEN** en `outbox` existen tanto el mensaje del evento de dominio como exactamente un mensaje `RegistroDeBitacora` con el mismo `eventoId` y los datos de la fila local

#### Scenario: Emisión de OTP no expone código en claro en RegistroDeBitacora
- **GIVEN** la emisión o validación de un código OTP en `Ascenso.Administracion`
- **WHEN** se guarda `RegistroDeBitacora` en el outbox
- **THEN** el contenido no incluye el código de 6 dígitos ni datos prohibidos por RD-25
