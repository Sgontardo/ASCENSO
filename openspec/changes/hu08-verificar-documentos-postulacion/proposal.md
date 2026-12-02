# Proposal: HU-08 Verificar los documentos de una postulación

## Why

Solo deben llegar a evaluación expedientes con documentación válida. RF-03 habla de "un documento rechazado por el equipo": la revisión documental ocurre antes de la evaluación y la hace la Fundación, no el comité, que solo ve postulaciones En evaluación. RN-16 exige motivo en todo rechazo y RN-02 excluye a quien tenga un conflicto de interés declarado.

## What Changes

- El Coordinador responsable, con verificación en dos pasos, abre la bandeja **Postulaciones en verificación** del ciclo: número, postulante y cantidad de documentos Cargados, Aprobados y Rechazados.
- Al abrir una postulación ve cada documento con su tipo, carácter, estado, versión vigente e historial (FA-5).
- **Aprobar** deja el documento Aprobado y registra `DocumentoAprobado` con quién y cuándo (CA-08.1). Cuando todos los obligatorios están Aprobados, la postulación queda marcada como "documentación verificada".
- **Rechazar** exige motivo no vacío (máx. 500 caracteres, RD-128); deja el documento Rechazado, registra `DocumentoRechazado` y notifica al postulante el documento, el motivo y la fecha límite de subsanación (CA-08.2, CA-08.3, FA-1, FA-2).
- Solo se revisa la versión vigente y la decisión sobre una versión es definitiva (RD-126, RD-127).
- Solo con la postulación En verificación y antes de la fecha límite vigente (la del ciclo o la propia reabierta en HU-11) (CA-08.4, CA-08.5, FA-3).
- Un Coordinador con conflicto de interés declarado con el postulante no ve la postulación (FA-4); el comité no accede a la bandeja (CA-08.6).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la bandeja de verificación y la aprobación o rechazo de documentos por el Coordinador.

## Impact

- **Trazabilidad:**
  - RF-03 (revisión de documentos por el equipo); RF-29 (notificación del rechazo); RF-39 (conflictos de interés).
  - HU-08: CA-08.1 a CA-08.6 y FA-1 a FA-5.
  - Reglas RN-02 (conflicto de interés), RN-16 (rechazo con motivo), RN-03 (bitácora).
  - Reglas implícitas nuevas: RD-126 a RD-128.
  - RNF de seguridad (verificación en dos pasos, alcance) y auditoría.
  - Bitácora: `DocumentoAprobado`, `DocumentoRechazado` (documento, versión, Coordinador, fecha y hora, motivo).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): métodos `AprobarDocumento` y `RechazarDocumento` de `Postulacion`, bandeja de lectura.
  - Usuarios y accesos (Área 7, HU-79) y Evaluación (Área 2, HU-17): eventos `ConflictoDeInteresDeclarado`, proyectados localmente (D-A1-10).
  - Comunicaciones (Área 6): consume `DocumentoRechazado` (con la fecha límite) para el correo al postulante.
  - Programas (Área 3): coordinador responsable del programa.
- **Documentación de referencia:** `docs/ddd/area-1/08-agregado-postulacion.md` (invariantes 7 y 8), `09-procesos-programados-y-verificacion-documental.md`, `12-servicios-fabricas-y-repositorios.md` (`ConflictoInteresPort`), `13-eventos-de-dominio.md`.
