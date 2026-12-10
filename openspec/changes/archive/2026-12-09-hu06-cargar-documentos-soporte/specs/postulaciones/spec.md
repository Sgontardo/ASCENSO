## ADDED Requirements

### Requirement: Lista de documentos requeridos y avance

El sistema MUST mostrar al postulante cada tipo de documento requerido por el ciclo con su carácter obligatorio u opcional, su estado (Sin cargar, Cargado, Aprobado o Rechazado) y el avance "N de M obligatorios cargados" (RF-03, HU-06 paso 2).

#### Scenario: CA-06.4 Avance

- **GIVEN** una postulación con 4 documentos obligatorios y uno ya cargado
- **WHEN** el postulante carga el segundo
- **THEN** el avance muestra "2 de 4 obligatorios cargados"

### Requirement: Validación del archivo

El sistema MUST aceptar solo archivos de un tipo de documento requerido por el ciclo, en formato PDF, JPG o PNG y dentro del tamaño máximo configurado (5 MB por defecto). El formato MUST verificarse por la firma de los bytes del archivo, no solo por la extensión (RD-120). Si no cumple, el sistema MUST NOT almacenarlo y MUST indicar los formatos y tamaño permitidos (RD-01, HU-06 FA-1).

#### Scenario: CA-06.2 Formato no permitido

- **GIVEN** un archivo .docx
- **WHEN** el postulante lo carga
- **THEN** se rechaza y se indican los formatos PDF, JPG y PNG

#### Scenario: CA-06.3 Tamaño excedido

- **GIVEN** un límite de 5 MB
- **WHEN** se carga un archivo de 8 MB
- **THEN** se rechaza e indica el tamaño máximo

#### Scenario: RD-120 Extensión engañosa

- **GIVEN** un ejecutable renombrado como "notas.pdf"
- **WHEN** el postulante lo carga
- **THEN** se rechaza por formato no permitido

#### Scenario: Tipo no requerido

- **GIVEN** un ciclo que no pide "carta de recomendación"
- **WHEN** se intenta cargar un documento de ese tipo
- **THEN** se rechaza

### Requirement: Almacenamiento en el servicio de archivos de la Fundación

Un archivo válido MUST almacenarse en Firebase asociado a la postulación, al tipo y a la versión, y solo después el documento MUST quedar Cargado con esa versión vigente y registrarse `DocumentoCargado`. Si el almacenamiento o el registro fallan, el documento MUST quedar como estaba y el postulante MUST poder reintentar (RN-13, RD-122, HU-06 pasos 5 a 7, FA-2).

#### Scenario: CA-06.1 Carga válida

- **GIVEN** un PDF de 2 MB y un límite de 5 MB
- **WHEN** el postulante lo carga como "constancia de ingresos"
- **THEN** queda Cargado, almacenado en el servicio de archivos de la Fundación y asociado a ese tipo
- **AND** se registra `DocumentoCargado` con postulación, tipo, versión 1, fecha y hora

#### Scenario: FA-2 Falla al almacenar

- **GIVEN** que el servicio de archivos no responde
- **WHEN** el postulante carga un archivo válido
- **THEN** se informa que el archivo no se guardó
- **AND** el documento no cambia de estado y no se registra `DocumentoCargado`

### Requirement: Reemplazo con historial de versiones

Reemplazar un documento MUST crear una versión nueva vigente en estado Cargado y conservar la anterior en el historial, sin borrarla del servicio de archivos. Cada documento MUST tener exactamente una versión vigente (RD-121) y se MUST registrar `DocumentoReemplazado` con las versiones anterior y nueva (HU-06 FA-3, D-06).

#### Scenario: CA-06.5 Versión anterior conservada

- **GIVEN** un documento ya cargado en versión 1
- **WHEN** el postulante lo reemplaza
- **THEN** la versión 2 queda vigente
- **AND** la versión 1 sigue consultable en el historial

### Requirement: Momentos en que se puede cargar

El sistema MUST permitir cargar o reemplazar documentos solo dentro de la ventana del ciclo según la hora del servidor. En preparación se admiten cargas y reemplazos; en Recibida, solo reemplazos de documentos ya cargados. Con el ciclo Cerrado, MUST NOT permitir cargar ni reemplazar por esta vía; la subsanación es HU-09 (HU-05 FA-7, HU-06 FA-4).

#### Scenario: FA-7 Reemplazo después de enviar con el ciclo Abierto

- **GIVEN** una postulación Recibida y el ciclo Abierto
- **WHEN** el postulante reemplaza un documento cargado
- **THEN** la versión nueva queda vigente y la anterior se conserva

#### Scenario: FA-4 Ciclo cerrado

- **GIVEN** una postulación Recibida y el ciclo Cerrado
- **WHEN** el postulante intenta cargar o reemplazar un documento
- **THEN** no se permite

### Requirement: Acceso a los documentos

Un documento MUST poder descargarse solo por el dueño de la postulación, el Coordinador responsable del programa y, para postulaciones En evaluación, el comité evaluador por el expediente. La descarga MUST hacerse con un enlace firmado de corta duración, nunca con la ruta pública del archivo (RD-123, HU-06 CA-06.6).

#### Scenario: CA-06.6 Acceso ajeno

- **GIVEN** un documento de una postulación
- **WHEN** otro postulante intenta acceder a él
- **THEN** se le niega el acceso

#### Scenario: RD-123 Enlace firmado

- **GIVEN** el dueño de la postulación
- **WHEN** solicita descargar un documento
- **THEN** recibe un enlace firmado que vence en 5 minutos
