## ADDED Requirements

### Requirement: Nombre del becario en BecarioHabilitado
Al emitir `BecarioHabilitado`, `Ascenso.Programas` MUST incluir el campo opcional `nombre` con el nombre del postulante cuando esté disponible en su bandeja de seleccionadas, sin incluir `identificacion`, correo ni datos socioeconómicos (RD-25).

#### Scenario: Becario habilitado con nombre disponible
- **GIVEN** una oferta aceptada cuya postulación seleccionada tiene `NombreDelPostulante`
- **WHEN** se habilita al becario y se traduce `BecarioHabilitado`
- **THEN** el contenido incluye `nombre` y omite `identificacion`, correo y datos sensibles

### Requirement: Consulta interna de responsables del programa
`Ascenso.Programas` MUST exponer `GET /internos/programas/{programaId}/responsables` protegido con rol `Integracion`, conservando `/responsable` singular. Debe resolver `nombre` y `correo` del coordinador contra Administración y responder `503` si Administración no está disponible.

#### Scenario: Responsables resueltos o fallo de Administración
- **GIVEN** un programa existente con coordinador responsable
- **WHEN** Comunicaciones invoca `/internos/programas/{programaId}/responsables` con JWT `Integracion`
- **THEN** responde `200` con `{ programaId, coordinadores: [{ usuarioId, nombre, correo }] }`, o `503` si Administración falla

### Requirement: Consulta interna de uso de periodo en Programas
`Ascenso.Programas` MUST exponer `GET /internos/periodos/{codigo}/en-uso` protegido con rol `Integracion` o `ServicioInterno`. Debe validar el formato `AAAA-N`, resolver el periodo en Calendario y reportar `enUso: true` si existen programas, aportes, reservas, ofertas, costos o historial ligados. (CA-78.6)

#### Scenario: Periodo en uso, libre o inválido
- **GIVEN** un periodo con formato `AAAA-N`
- **WHEN** Administración consulta `GET /internos/periodos/{codigo}/en-uso` con JWT válido
- **THEN** responde `200` con `enUso` correcto, `400` para formato inválido y `503` si Calendario no responde

### Requirement: Documentos de soporte de auditoría en Programas
`Ascenso.Programas` MUST exponer `GET /internos/auditoria/documentos/{documentoId}` protegido con rol `Integracion` (y `azp` configurado si existe) para servir `CartaDeOtorgamiento` (por `becaId`) y `ConvenioConUniversidad` (por `convenioId`) como `application/pdf`.

#### Scenario: Descarga de carta o convenio
- **GIVEN** una oferta aceptada con `becaId` o un convenio existente con archivo en almacén
- **WHEN** Reportería solicita el documento con JWT válido
- **THEN** responde `200` con `application/pdf` y `Content-Disposition: attachment`, `400` para `Guid.Empty` y `404` si no existe

### Requirement: Emisión idempotente de aperturas académicas
`Ascenso.Programas` MUST emitir `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` desde programas `Vigente` configurados usando `eventoId` determinista en su outbox y entrega autenticada hacia Gestión de Becas, sin emitir aperturas parciales si Calendario falla.

#### Scenario: Apertura sin duplicados ante reejecución
- **GIVEN** un programa `Vigente` con plazos y ventana configurados y un periodo actual en Calendario
- **WHEN** se ejecuta el proceso de apertura dos veces
- **THEN** el outbox registra una sola vez cada evento con el mismo `eventoId` determinista y `desde < hasta`

### Requirement: Presupuesto por periodo y convenio universitario para Área 4
`Ascenso.Programas` MUST aceptar rol `Integracion` en `GET /api/programas/presupuesto`, `GET /api/programas/{id}/presupuesto?periodo={AAAA-N}` y `GET /api/programas/universidades/{id}`. El presupuesto con `periodo` MUST devolver `cifras` y `aportesPorDonante` en la raíz filtrados al periodo y moneda `USD`.

#### Scenario: Consulta M2M de presupuesto por periodo y convenio
- **GIVEN** un programa con aportes y reservas en un periodo y una universidad aliada
- **WHEN** Desembolsos consulta con JWT `Integracion`
- **THEN** el presupuesto devuelve `cifras` y `aportesPorDonante` del periodo y la universidad devuelve `disponible` y `datosBancarios` enmascarados

### Requirement: Configuración académica por programa y universidad para Área 5
`Ascenso.Programas` MUST exponer `GET /internos/programas/{programaId}/universidades/{universidadId}/configuracion-academica` protegido con rol `Integracion`, devolviendo escala, condiciones, coordinador, vigencia de convenio, intercambio de datos, renovación y duración máxima de pausa.

#### Scenario: Consulta de configuración académica válida o no elegible
- **GIVEN** un programa configurado y una universidad aliada elegible
- **WHEN** Gestión de Becas invoca el endpoint con JWT `Integracion`
- **THEN** responde `200` con los campos del contrato y `404` si falta el programa, la configuración o la elegibilidad
