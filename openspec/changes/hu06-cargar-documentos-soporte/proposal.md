# Proposal: HU-06 Cargar los documentos de soporte

## Why

La postulación solo se puede enviar con los documentos obligatorios de la convocatoria (HU-05), y la Fundación los revisa después (HU-08). RF-03 pide adjuntar esos documentos; RN-13 exige guardarlos en el servicio de archivos existente de la Fundación (Firebase) y RD-01 limita formatos y tamaño. Los documentos son datos sensibles: solo deben verlos el postulante y quienes revisan o evalúan su postulación.

## What Changes

- El postulante ve los tipos de documento requeridos por su ciclo, con su carácter obligatorio u opcional, su estado y el avance de obligatorios (CA-06.4).
- Al elegir un archivo, el sistema valida que el tipo esté entre los requeridos, que el formato sea PDF, JPG o PNG (por la firma real del archivo) y que no exceda el tamaño máximo configurado (RD-01, RD-120; CA-06.2, CA-06.3, FA-1).
- El archivo se almacena en Firebase asociado a la postulación y al tipo; el documento queda **Cargado** y se registra `DocumentoCargado` (CA-06.1). Si el almacenamiento falla, el documento no cambia y se puede reintentar (FA-2, RD-122).
- Reemplazar crea una versión nueva vigente; la anterior se conserva en el historial y no se borra de Firebase; se registra `DocumentoReemplazado` (CA-06.5, FA-3, RD-121, D-06).
- Se carga y reemplaza en preparación o, ya Recibida, mientras el ciclo esté Abierto (HU-05 FA-7). Con el ciclo Cerrado solo se reemplaza por subsanación (FA-4, HU-09).
- Los archivos se descargan con enlaces firmados de corta duración y solo por el dueño o los roles autorizados; otro postulante recibe acceso denegado (CA-06.6, RD-123).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la carga, el reemplazo, el historial de versiones y el acceso a los documentos de soporte.

## Impact

- **Trazabilidad:**
  - RF-03 (documentos de soporte).
  - HU-06: CA-06.1 a CA-06.6 y FA-1 a FA-4; HU-05 FA-7.
  - Reglas RN-13 (Firebase), RD-01 (formatos y tamaño), RN-03 (bitácora).
  - Reglas implícitas nuevas: RD-120 a RD-123.
  - RNF de seguridad (acceso a archivos), disponibilidad (fallas del almacenamiento) y auditoría.
  - Bitácora: `DocumentoCargado`, `DocumentoReemplazado` (postulación, tipo, versión, fecha y hora).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): entidades `DocumentoPostulacion` y `VersionDocumento`, `ValidadorArchivo`, puerto `IAlmacenDeArchivos`.
  - Servicio de archivos de la Fundación (Firebase Storage): adaptador `AlmacenFirebase`.
  - Evaluación (Área 2): recibe los enlaces de los documentos en el expediente (HU-10).
- **Documentación de referencia:** `docs/ddd/area-1/08-agregado-postulacion.md` (Documentos), `11-value-objects.md` (`ReferenciaArchivo`), `12-servicios-fabricas-y-repositorios.md` (`ValidadorArchivo`, `AlmacenArchivos`), `15-consistencia-y-concurrencia.md`.
