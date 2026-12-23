## MODIFIED Requirements

### Requirement: Acceso a los documentos

Un documento MUST poder descargarse solo por el dueño de la postulación, el Coordinador responsable del programa y, para postulaciones En evaluación, el comité evaluador por el expediente. La descarga MUST hacerse con un enlace firmado de corta duración, nunca con la ruta pública del archivo (RD-123, HU-06 CA-06.6).

Las rutas de listado y enlace MUST aplicar políticas explícitas y verificar el alcance sobre el expediente antes de devolver documentos.

#### Scenario: CA-06.6 Acceso ajeno

- **GIVEN** un documento de una postulación
- **WHEN** otro postulante con correo verificado intenta obtener el listado o el enlace de descarga
- **THEN** la API devuelve `404`

#### Scenario: RD-123 Enlace firmado

- **GIVEN** el titular con correo verificado o un Coordinador responsable con segundo factor y sin conflicto de interés
- **WHEN** solicita descargar un documento de su alcance
- **THEN** recibe un enlace firmado que vence en 5 minutos

#### Scenario: Credenciales insuficientes para leer documentos

- **GIVEN** una solicitud de listado o de enlace
- **WHEN** no hay un JWT válido
- **THEN** la API devuelve `401`
- **AND** con un JWT válido que no satisface la política de la ruta devuelve `403`

#### Scenario: Cliente interno de Evaluación

- **GIVEN** el cliente interno configurado de Evaluación con rol `ServicioInterno`
- **WHEN** solicita un enlace para un expediente En evaluación
- **THEN** la API devuelve el enlace firmado
- **AND** devuelve `404` para otro estado o si quien solicita el enlace es otro cliente con rol `ServicioInterno`
- **AND** devuelve `403` al cliente interno de Evaluación si solicita el listado

#### Scenario: Coordinador con conflicto de interés

- **GIVEN** un Coordinador responsable del programa con segundo factor y un conflicto de interés con el postulante
- **WHEN** solicita el listado o un enlace de descarga
- **THEN** la API devuelve `403`
