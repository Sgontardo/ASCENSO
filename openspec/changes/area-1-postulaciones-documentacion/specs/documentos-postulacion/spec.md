## Purpose

Gestionar los documentos de soporte de una postulación: su carga por el postulante, su verificación por el Coordinador y su reemplazo durante la subsanación, conservando todas las versiones.

## ADDED Requirements

### Requirement: HU-06 Cargar los documentos de soporte
El sistema MUST aceptar solo documentos de los tipos requeridos por la convocatoria, en formato PDF, JPG o PNG y dentro del tamaño máximo configurado, y MUST almacenarlos en el servicio de archivos existente de la Fundación.

#### Scenario: CA-06.1 Carga válida
- **GIVEN** un PDF de 2 MB y un límite de 5 MB
- **WHEN** el postulante lo carga como "constancia de ingresos"
- **THEN** queda Cargado, almacenado en el servicio de archivos de la Fundación y asociado a ese tipo

#### Scenario: CA-06.2 Formato no permitido
- **GIVEN** un archivo .docx
- **WHEN** el postulante lo carga
- **THEN** se rechaza y se indican los formatos PDF, JPG y PNG

#### Scenario: CA-06.3 Tamaño excedido
- **GIVEN** un límite de 5 MB
- **WHEN** se carga un archivo de 8 MB
- **THEN** se rechaza

#### Scenario: CA-06.4 Avance
- **GIVEN** 4 documentos obligatorios
- **WHEN** el postulante carga el segundo
- **THEN** el avance muestra "2 de 4 obligatorios cargados"

#### Scenario: CA-06.5 Versión anterior conservada
- **GIVEN** un documento ya cargado
- **WHEN** el postulante lo reemplaza
- **THEN** la versión nueva queda vigente y la anterior sigue consultable en el historial

#### Scenario: CA-06.6 Acceso
- **GIVEN** un documento de una postulación
- **WHEN** otro postulante intenta acceder a él
- **THEN** se le niega el acceso

### Requirement: HU-08 Verificar los documentos de una postulación
El sistema MUST permitir al Coordinador responsable aprobar o rechazar documentos de postulaciones En verificación hasta la fecha límite de subsanación, y MUST exigir un motivo para todo rechazo.

#### Scenario: CA-08.1 Aprobar
- **GIVEN** un documento Cargado de una postulación En verificación
- **WHEN** el Coordinador lo aprueba
- **THEN** queda Aprobado y el evento registra quién y cuándo

#### Scenario: CA-08.2 Rechazar con motivo
- **GIVEN** un documento Cargado
- **WHEN** el Coordinador lo rechaza con el motivo "Constancia sin sello de la universidad"
- **THEN** queda Rechazado y el postulante recibe un correo con ese motivo y la fecha límite de subsanación

#### Scenario: CA-08.3 Motivo obligatorio
- **GIVEN** un rechazo con el motivo vacío o solo con espacios
- **WHEN** se confirma
- **THEN** no se registra

#### Scenario: CA-08.4 Fuera de plazo
- **GIVEN** un ciclo cuya fecha límite de subsanación ya pasó
- **WHEN** el Coordinador intenta aprobar o rechazar
- **THEN** se rechaza la acción

#### Scenario: CA-08.5 Solo En verificación
- **GIVEN** una postulación Recibida o En evaluación
- **WHEN** el Coordinador intenta verificar sus documentos
- **THEN** no se permite

#### Scenario: CA-08.6 Comité sin acceso
- **GIVEN** un Miembro del comité evaluador
- **WHEN** intenta abrir la bandeja de verificación
- **THEN** se le niega el acceso

### Requirement: HU-09 Reemplazar un documento rechazado
El sistema MUST permitir reemplazar un documento Rechazado solo mientras la postulación está En verificación y no vence la fecha límite de subsanación, y MUST conservar la versión rechazada con su motivo.

#### Scenario: CA-09.1 Ver el motivo
- **GIVEN** un documento Rechazado con el motivo "Ilegible"
- **WHEN** el postulante abre su postulación
- **THEN** ve el documento, el motivo y la fecha límite de subsanación

#### Scenario: CA-09.2 Reemplazo en plazo
- **GIVEN** la fecha límite 2026-11-30 23:59
- **WHEN** el postulante reemplaza el documento el 2026-11-28
- **THEN** queda Cargado con la versión nueva y el Coordinador es notificado

#### Scenario: CA-09.3 Reemplazo fuera de plazo
- **GIVEN** la fecha límite 2026-11-30 23:59
- **WHEN** el postulante intenta reemplazar el 2026-12-01
- **THEN** no se permite

#### Scenario: CA-09.4 Historial
- **GIVEN** un documento reemplazado
- **WHEN** el Coordinador lo consulta
- **THEN** ve la versión rechazada con su motivo y la versión nueva

#### Scenario: CA-09.5 Solo rechazados
- **GIVEN** un documento Aprobado con el ciclo Cerrado
- **WHEN** el postulante intenta reemplazarlo
- **THEN** no se permite
