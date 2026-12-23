## MODIFIED Requirements

### Requirement: Acceso a los documentos

Un documento MUST poder descargarse solo por el dueño de la postulación, el Coordinador responsable del programa y, para postulaciones En evaluación, el comité evaluador por el expediente. La descarga MUST hacerse con un enlace firmado de corta duración, nunca con la ruta pública del archivo (RD-123, HU-06 CA-06.6).

Las rutas de listado y enlace MUST aplicar políticas explícitas según el rol y las credenciales de la identidad autenticada.

#### Scenario: CA-06.6 Acceso ajeno

- **GIVEN** un documento de una postulación
- **WHEN** otro postulante con correo verificado intenta listar los documentos o solicitar el enlace
- **THEN** la API devuelve `404` para no revelar la existencia del expediente

#### Scenario: RD-123 Enlace firmado

- **GIVEN** el dueño de la postulación con correo verificado
- **WHEN** solicita descargar un documento
- **THEN** recibe un enlace firmado que vence en 5 minutos

#### Scenario: Lectura por el titular o el Coordinador responsable

- **GIVEN** el titular con correo verificado o el Coordinador responsable con segundo factor y sin conflicto de interés
- **WHEN** solicita el listado o el enlace de un documento de su alcance
- **THEN** la API permite acceder al listado o al enlace solicitado

#### Scenario: Solicitud de documentos sin autenticación

- **GIVEN** una solicitud sin JWT válido
- **WHEN** solicita el listado o un enlace de descarga
- **THEN** la API devuelve `401`

#### Scenario: Credenciales insuficientes para leer documentos

- **GIVEN** una identidad autenticada sin los permisos exigidos para la ruta de listado o de enlace
- **WHEN** solicita leer documentos
- **THEN** la API devuelve `403` antes de consultar el expediente

#### Scenario: Acceso documental de Evaluación

- **GIVEN** el cliente configurado de Evaluación con rol `ServicioInterno`
- **WHEN** solicita el enlace para un documento de una postulación En evaluación
- **THEN** recibe el enlace firmado
- **AND** para una postulación en otro estado recibe `404`
- **AND** la ruta de listado devuelve `403` para ese cliente
