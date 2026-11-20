# Proposal: HU-16 Asignar postulaciones a evaluadores

## Why

Con el comité conformado (HU-14) y la rúbrica Vigente (HU-15), el ciclo todavía no puede evaluarse: falta repartir las postulaciones En evaluación entre los miembros del comité. RF-06 exige al menos dos evaluaciones independientes por postulación (RN-07), sin evaluadores con conflicto (RN-02), dentro de una fecha límite. La primera asignación es además el momento en que empieza la evaluación y se congela la rúbrica (RD-06). Las HU-17 (conflicto), HU-18 (evaluar) y HU-19 (cierre de la revisión) dependen de las evaluaciones que crea esta HU.

## What Changes

- El Coordinador responsable abre la **asignación de evaluadores del ciclo**. Ve las postulaciones En evaluación con su cantidad de evaluaciones válidas (las Anuladas no cuentan, RD-07) y, por cada una, si "Requiere reasignación" (RD-54).
- Por cada postulación, el sistema ofrece solo miembros activos del comité del programa que no tengan conflicto declarado con el postulante en el ciclo (RN-02, RD-52) y que no hayan tenido ya una evaluación de esa postulación (FA-6, RD-50). Si no queda nadie, informa que hay que incorporar un miembro o autorizar la excepción (FA-4).
- El Coordinador asigna una o varias postulaciones a la vez. Por cada par postulación–evaluador se crea una evaluación **Asignada** y se registra `EvaluadorAsignado`.
- Cada postulación debe quedar con al menos dos evaluaciones válidas (RN-07). Si quedaría con una sola, el sistema exige una justificación y registra `ExcepcionDeEvaluadorUnicoAutorizada` (FA-1, FA-2, RD-53).
- El lote es atómico: si una postulación no cumple, no se asigna ninguna (RD-48, RD-49). Un evaluador no disponible enviado directo a la API se rechaza en el servidor (RD-51).
- En la primera asignación del ciclo, el Coordinador fija la **fecha límite de revisión** (futura y fija, RD-47). Esa asignación abre el periodo de revisión y congela la rúbrica (RD-06, HU-15 paso 8). No se asigna con la rúbrica en Borrador (FA-5, RD-41) ni con el periodo de revisión cerrado (RD-55).
- Cada evaluador recibe la notificación de lo que se le asignó, con la fecha límite. La notificación sale por outbox hacia el Área 6, y una falla de envío no revierte la asignación.
- La bandeja "Requiere reasignación" de la HU-14 pasa a ser una marca de la postulación: deja de mostrarla cuando la postulación vuelve a alcanzar su mínimo (RD-54).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `evaluacion`: se agregan los requisitos de asignación de evaluadores (mínimo de dos, excepción de evaluador único, conflictos, duplicados, fecha límite y periodo de revisión, lote atómico, bandeja de asignación, acceso, bitácora y notificación). Se modifica "La primera asignación congela la rúbrica", que ahora también fija la fecha límite y abre el periodo, y "Anulación de evaluaciones al desactivar un miembro", porque la alerta de reasignación desaparece al reasignar.

## Impact

- **Trazabilidad:**
  - RF-06 (comité y asignación), RF-37 (acceso por tipo de usuario) y RF-35 (bitácora).
  - HU-16: CA-16.1 a CA-16.6 y FA-1 a FA-6.
  - Reglas RN-07, RN-02, RN-03, RD-06 y RD-07. Reglas implícitas nuevas: RD-47 a RD-55.
  - RNF de seguridad (validación en la API a partir del JWT), de trazabilidad, de confidencialidad y de consistencia bajo concurrencia.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**). Cambios en el dominio:
    - `CicloDeEvaluacion` incorpora el periodo de revisión, la fecha límite y las excepciones de evaluador único.
    - `Evaluacion` gana la fábrica `Asignar` y el `PostulanteId`.
    - Se agrega el servicio de dominio `ServicioDeAsignacion`.

    Además: API de asignación y migración `Hu16AsignacionDeEvaluadores`.
  - Postulaciones y Documentación (Área 1): se **consultan** las postulaciones En evaluación de un ciclo (id, postulante, nombre, fecha de recepción) mediante un puerto anticorrupción nuevo (`AREA1_POSTULACIONES_URL`). Hay que acordar el contrato con el Área 1.
  - Comunicaciones y Auditoría (Área 6): consumen por outbox `EvaluadorAsignado` (notificación al evaluador con la fecha límite) y `ExcepcionDeEvaluadorUnicoAutorizada` (auditoría). Los recordatorios previos al cierre son del Área 6 (RF-31).
  - Identidad y Acceso (Área 7): sin cambios.
- **Documentación de referencia:** `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md`, `08-agregado-evaluacion.md`, `12-servicios-fabricas-y-repositorios.md`, `02-lenguaje-ubicuo.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
