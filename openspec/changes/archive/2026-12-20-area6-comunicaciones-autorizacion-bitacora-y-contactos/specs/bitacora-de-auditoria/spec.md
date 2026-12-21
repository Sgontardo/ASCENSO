## ADDED Requirements

### Requirement: Publicación de RegistroDeBitacora desde Comunicaciones
Por cada evento de dominio confirmado en `Ascenso.Comunicaciones`, `UnidadDeTrabajo` MUST encolar en la misma transacción un `MensajeDeOutbox` de tipo `RegistroDeBitacora` con el `eventoId` de origen, evento, agregado, actor, rol, instante y datos saneados. `DespachadorDeOutbox` MUST publicarlo externamente sin deserializarlo como evento de dominio local. (RF-35, HU-70, RN-03, RD-25)

#### Scenario: Decisión de Comunicaciones encola evento de dominio y RegistroDeBitacora
- **GIVEN** una decisión confirmada en `Ascenso.Comunicaciones` (como abrir una consulta o cambiar la política de comunicación)
- **WHEN** se confirma la unidad de trabajo
- **THEN** en `outbox` existen tanto el mensaje del evento de dominio como exactamente un mensaje `RegistroDeBitacora` con el mismo `eventoId` y los datos de la fila local

#### Scenario: DespachadorDeOutbox publica RegistroDeBitacora sin fallar deserialización local
- **GIVEN** un mensaje pendiente en `outbox` con `Tipo = "RegistroDeBitacora"`
- **WHEN** `DespachadorDeOutbox` lo procesa
- **THEN** lo envía a `IPublicadorDeIntegracion` sin intentar deserializarlo como evento de dominio y lo marca como procesado
