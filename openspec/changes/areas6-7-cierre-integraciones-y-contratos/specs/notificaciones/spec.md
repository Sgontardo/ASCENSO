# Spec Delta

## ADDED Requirements

### Requirement: Contactos reales de los destinatarios
Comunicaciones MUST obtener el correo y el teléfono de cada destinatario desde el servicio dueño de la persona (Administración para el personal; Áreas 1 y 3 para postulantes, becarios y coordinadores) y MUST NOT usar el directorio simulado fuera del entorno de desarrollo.

#### Scenario: Usuario interno con contacto en Administración
- **GIVEN** un Coordinador dado de alta en Administración con su correo
- **WHEN** llega un evento que lo notifica
- **THEN** la notificación se envía al correo que entrega Administración

#### Scenario: Servicio de contactos no disponible
- **GIVEN** Administración no responde
- **WHEN** llega un evento que debe notificar a un usuario interno
- **THEN** el evento queda en la bandeja y se reintenta más tarde sin perderse

### Requirement: Aviso al comité agrupado por lote
Cuando `EvaluadorAsignado` traiga el identificador del lote, Comunicaciones MUST agrupar el aviso al evaluador por ese lote; sin identificador, MUST mantener la agrupación por cercanía en el tiempo.

#### Scenario: Asignaciones con el mismo lote
- **GIVEN** 8 asignaciones a la misma evaluadora con el mismo lote
- **WHEN** llegan con más de un minuto de diferencia entre algunas
- **THEN** la evaluadora recibe un solo aviso con la cantidad 8
