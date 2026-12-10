# Proposal: HU-09 Reemplazar un documento rechazado

## Why

Un rechazo no debe excluir al postulante si puede corregirlo a tiempo. RN-16 permite reemplazar un documento rechazado antes de la fecha límite de subsanación y RN-14 exige que esa fecha no se extienda. La versión rechazada se conserva con su motivo para que el Coordinador y la auditoría vean el historial (D-06).

## What Changes

- Al abrir su postulación, el postulante ve el aviso de documentación por corregir: documento, motivo del rechazo y fecha límite de subsanación (CA-09.1).
- **Reemplazar documento** solo aparece sobre documentos Rechazados, con la postulación En verificación y antes de la fecha límite vigente (la del ciclo o la propia reabierta en HU-11) (CA-09.3, FA-1).
- El archivo nuevo se valida (RD-01, FA-2), se almacena en Firebase como versión nueva y el documento vuelve a **Cargado**; la versión rechazada se conserva con su motivo (CA-09.2, CA-09.4).
- Se registra `DocumentoReemplazado` con las versiones anterior y nueva, y se notifica al Coordinador que hay un documento subsanado por revisar.
- No hay límite de intentos mientras no venza el plazo (FA-3). Los documentos Cargados o Aprobados no se reemplazan con el ciclo Cerrado (CA-09.5, FA-4); un opcional Rechazado también se puede reemplazar (RD-129).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la subsanación de documentos rechazados durante la verificación.

## Impact

- **Trazabilidad:**
  - RF-03 (reemplazo del documento rechazado); RF-29 (notificación al Coordinador).
  - HU-09: CA-09.1 a CA-09.5 y FA-1 a FA-4.
  - Reglas RN-16, RN-14, RN-13, RD-01, RN-03.
  - Regla implícita nueva: RD-129.
  - RNF de auditoría (historial de versiones) y seguridad.
  - Bitácora: `DocumentoReemplazado` (documento, versión anterior y nueva, fecha y hora).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): método `SubsanarDocumento` de `Postulacion`; reutiliza `ValidadorArchivo` y `IAlmacenDeArchivos` de HU-06.
  - Comunicaciones (Área 6): consume `DocumentoReemplazado` (aviso al Coordinador y cumplimiento del plazo de subsanación, HU-63).
- **Documentación de referencia:** `docs/ddd/area-1/08-agregado-postulacion.md` (Documentos, invariante 6), `09-procesos-programados-y-verificacion-documental.md`, `13-eventos-de-dominio.md`.
