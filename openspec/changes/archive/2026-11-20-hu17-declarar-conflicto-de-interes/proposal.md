# Proposal: HU-17 Declarar conflicto de interés antes de evaluar

## Why

La regla transversal del PRD exige que quien decide declare su conflicto de interés antes de participar (RN-02). Hoy la HU-16 asigna evaluaciones, pero nada impide que un evaluador vea el expediente de un postulante con quien tiene parentesco o relación, y no queda constancia de que la regla se cumplió. Además, la HU-16 ya excluye de futuras asignaciones a quien tiene conflicto con el postulante (RD-52), pero hasta ahora ningún flujo registraba esos conflictos. La HU-18 (evaluar) depende de que la declaración exista.

## What Changes

- El Miembro del comité tiene su **bandeja**: las evaluaciones no Anuladas de todos sus programas. Por cada una ve solo el nombre del postulante, su universidad y su carrera hasta declarar (RD-60).
- Antes de ver el expediente y la rúbrica, el evaluador **declara** si tiene o no conflicto de interés con el postulante (CA-17.1).
  - **Sin conflicto:** se registra `DeclaracionSinConflictoRegistrada` con fecha y hora, una sola vez (RD-57). A partir de ahí el evaluador puede ver el expediente y la rúbrica (CA-17.2).
  - **Con conflicto:** el evaluador indica la causa (parentesco, relación académica, laboral, personal u otra) y una explicación obligatoria (FA-3, RD-59). La evaluación queda Anulada, sale de su bandeja y se registran `ConflictoDeInteresDeclarado` y `EvaluacionAnulada` (CA-17.3). La decisión es definitiva (RD-58).
- El conflicto también puede declararse después de abrir el expediente, con la evaluación En borrador o Enviada. Si estaba Enviada, deja de contar para el consolidado (FA-2, CA-17.4, RD-07).
- Con el periodo de revisión cerrado no se registra ninguna declaración y se sugiere avisar al Coordinador (FA-5). El vencimiento de la fecha límite no lo impide (RD-62).
- El Coordinador recibe la alerta de que la postulación requiere reasignación (HU-16 FA-3), sin la causa ni la explicación, que quedan solo en la bitácora (RD-61).
- El miembro con conflicto queda excluido de las demás postulaciones del mismo postulante en el ciclo (CA-17.5, RD-52).
- Solo el evaluador asignado, con rol de Miembro del comité y verificación en dos pasos, declara y ve el expediente. Para cualquier otro usuario, la evaluación no existe (RD-56).
- Las declaraciones quedan en la bitácora inmutable (CA-17.6, RN-03).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `evaluacion`: se agregan los requisitos de la declaración de conflicto de interés (declaración previa, sin conflicto, con conflicto, conflicto descubierto después, revisión cerrada, carácter definitivo, bandeja del evaluador, expediente protegido, acceso, bitácora y notificación). Los requisitos de las HU-14 a HU-16 no cambian.

## Impact

- **Trazabilidad:**
  - RF-06 (comité y evaluación), RF-37 (acceso por tipo de usuario) y RF-35 (bitácora).
  - HU-17: CA-17.1 a CA-17.6 y FA-1 a FA-5.
  - Reglas RN-02, RN-03 y RD-07. Reglas implícitas nuevas: RD-56 a RD-62.
  - RNF de seguridad (JWT validado en la API, 2FA para el comité), confidencialidad, trazabilidad y consistencia bajo concurrencia.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**):
    - `Evaluacion` incorpora la `DeclaracionDeConflicto` y la anulación por conflicto.
    - Nuevos comandos, consultas y la API del evaluador (`/mis-evaluaciones`).
    - Nueva política de autorización para el Miembro del comité.
    - Migración `Hu17DeclaracionDeConflicto`.
  - Postulaciones y Documentación (Área 1):
    - Se **consulta** el expediente de una postulación mediante un puerto anticorrupción nuevo (`AREA1_EXPEDIENTES_URL`).
    - Se amplía el catálogo de postulaciones de la HU-16 con la universidad y la carrera.
    - Hay que acordar ambos contratos con el Área 1.
  - Comunicaciones y Auditoría (Área 6): la alerta al Coordinador se arma a partir de `EvaluacionAnulada` (motivo `Conflicto`); `ConflictoDeInteresDeclarado` es solo para auditoría.
  - Identidad y Acceso (Área 7): se usa el rol `MiembroDelComite` y el `amr` del JWT; sin cambios.
- **Documentación de referencia:** `docs/ddd/area-2/08-agregado-evaluacion.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `02-lenguaje-ubicuo.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
