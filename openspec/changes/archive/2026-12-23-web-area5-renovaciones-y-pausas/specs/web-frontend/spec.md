## ADDED Requirements

### Requirement: Consulta y solicitud de renovación de beca del becario (HU-56)

La pantalla `/seguimiento/mi-beca/renovaciones` MUST mostrar al `Becario` la elegibilidad, ventana de renovación, periodos restantes, monto estimado e historial de solicitudes. Solo MUST habilitar `Solicitar renovación` cuando `puedeSolicitar` sea verdadero y manejar `409` por solicitud duplicada.

#### Scenario: Solicitud válida dentro de ventana

- **WHEN** el `Becario` tiene `puedeSolicitar: true` y pulsa `Solicitar renovación`
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/renovaciones`, actualiza el historial y deshabilita un segundo envío

#### Scenario: No elegible o duplicada

- **WHEN** `puedeSolicitar` es falso o el backend responde `409`
- **THEN** se muestra `motivoNoElegibilidad` o el aviso de solicitud ya existente sin ocultar el historial

### Requirement: Evaluación de solicitudes de renovación y autorización tardía (HU-57, HU-58 FA-1)

La pantalla `/seguimiento/renovaciones` MUST permitir al `Coordinador` con 2FA evaluar casos con dictamen, promedio frente al mínimo y presupuesto disponible, manejando aprobación (`200`, `202` en curso, `409` presupuesto insuficiente), rechazo con motivo obligatorio y autorización de solicitud tardía.

#### Scenario: Aprobación con respuesta síncrona, en curso o sin presupuesto

- **WHEN** el `Coordinador` aprueba una renovación y el backend responde `200`, `202 ReservaEnCurso` o `409 PresupuestoInsuficiente`
- **THEN** la UI actualiza la bandeja en `200`, informa la reserva en curso en `202` o muestra monto solicitado frente al disponible en `409`

#### Scenario: Rechazo con motivo y solicitud tardía

- **WHEN** el `Coordinador` rechaza con motivo obligatorio o autoriza una solicitud tardía con plazo y justificación
- **THEN** se invoca `POST .../rechazar` o `POST /api/seguimiento/becas/{becaId}/solicitud-tardia` y se exige la presencia de motivo/justificación antes de enviar

### Requirement: Solicitud y retiro de pausa temporal del becario (HU-59)

La pantalla `/seguimiento/mi-beca/pausas` MUST mostrar al `Becario` el límite máximo de días, permitir solicitar una pausa con motivo, fechas y justificante único PDF/JPEG/PNG de hasta 10 MiB (`multipart/form-data`), y retirar solicitudes `Pendiente` (`DELETE`).

#### Scenario: Solicitud válida y retiro de pausa pendiente

- **WHEN** el `Becario` adjunta un justificante válido y envía la solicitud, o retira una pausa `Pendiente`
- **THEN** se invoca `POST /api/seguimiento/mi-beca/pausas` (`201`) o `DELETE /api/seguimiento/mi-beca/pausas/{solicitudId}` (`204`) actualizando el listado

#### Scenario: Justificante inválido o excedido

- **WHEN** falta el justificante, tiene formato distinto a PDF/JPEG/PNG o supera 10 MiB
- **THEN** la UI impide el envío en cliente (y traduce HTTP `413` si ocurre) mostrando el error claro

### Requirement: Bandeja y evaluación de solicitudes de pausa por el Coordinador (HU-60)

La pantalla `/seguimiento/pausas` MUST permitir al `Coordinador` con 2FA revisar pausas pendientes con indicador de desembolsos programados (`hayProgramados`), descargar el justificante con cabecera `Authorization`, aprobar o rechazar con motivo obligatorio.

#### Scenario: Descarga segura de justificante y decisión

- **WHEN** el `Coordinador` con 2FA descarga el justificante, aprueba o rechaza con motivo
- **THEN** la descarga usa `fetch` autenticado a `Blob` sin exponer el token en la URL, y la decisión invoca `/aprobar` o `/rechazar` actualizando la bandeja (denegando `403` sin rol/2FA)
