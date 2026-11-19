# Proposal: HU-15 Configurar la rúbrica de evaluación del ciclo

## Why

El comité solo puede evaluar según las prioridades del programa si antes existe una rúbrica: criterios con peso y rango, un umbral de discrepancia y, si el programa lo usa, un puntaje mínimo de aprobación (RF-07). La HU-16 (asignación), la HU-18 (cálculo del puntaje) y la HU-21 (discrepancias) dependen de ella. Además, para que las evaluaciones sean comparables, la rúbrica no puede cambiar una vez iniciada la evaluación (RN-06b, RD-06).

## What Changes

- El Coordinador responsable del programa define la rúbrica de **un ciclo de postulación**: criterios con nombre, descripción para el evaluador, peso en porcentaje y rango de puntuación; el umbral de discrepancia (0 a 100); y el puntaje mínimo de aprobación, opcional (RD-08).
- Al guardar, el sistema valida que los pesos sumen exactamente 100 (RN-06a), que cada peso sea mayor que cero, que los rangos sean válidos y que el umbral y el mínimo estén entre 0 y 100. Si todo es válido, la rúbrica pasa de Borrador a Vigente y se registra `RubricaGuardada`; si no, no se guarda nada y se informa el problema.
- Mientras no haya asignaciones, el Coordinador puede modificar la rúbrica Vigente (`RubricaModificada`). Una modificación inválida conserva la versión Vigente anterior (RD-40), y guardar sin cambios no registra nada (RD-44).
- La primera asignación de evaluadores del ciclo congela la rúbrica (`RubricaCongelada`, RD-06). No se puede iniciar la evaluación sin una rúbrica Vigente (RD-41). Una rúbrica Congelada rechaza cualquier cambio (RN-06b).
- Al abrir la rúbrica, el sistema ofrece como punto de partida una copia de la rúbrica del ciclo anterior del mismo programa (RD-45). La copia no cambia nada hasta que el Coordinador guarda.
- Reglas de forma: nombres de criterio únicos (RD-42) y valores con hasta 2 decimales (RD-43).
- Solo el Coordinador responsable del programa, con verificación en dos pasos, consulta y modifica la rúbrica. El Administrador financiero no puede modificarla (RF-37), y un ciclo de otro programa se trata como inexistente (RD-46).
- Los tres eventos se registran en la bitácora del servicio en la misma transacción que el cambio (RN-03, D-A2-03).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `evaluacion`: se agregan los requisitos de la rúbrica de evaluación del ciclo (definición y validación, modificación, congelamiento, copia del ciclo anterior, acceso y bitácora). Los requisitos de la HU-14 no cambian.

## Impact

- **Trazabilidad:**
  - RF-07 (rúbrica), RF-37 (control de acceso por tipo de usuario) y RF-35 (bitácora).
  - HU-15: CA-15.1 a CA-15.6 y FA-1 a FA-4.
  - Reglas RN-06a, RN-06b, RD-06, RD-08 y RN-03; reglas implícitas nuevas RD-40 a RD-46.
  - RNF de seguridad (validación en la API a partir del JWT), de trazabilidad y de concurrencia.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**): nuevo agregado `CicloDeEvaluacion` con su `Rubrica`, API de la rúbrica y migración con las tablas `ciclo_de_evaluacion`, `rubrica` y `criterio`. La política de autorización del coordinador se renombra a `CoordinadorDelPrograma`; no cambia su comportamiento.
  - Postulaciones y Documentación (Área 1): se **consulta** el ciclo de postulación (HU-03: existencia, programa y fecha de apertura) mediante un puerto anticorrupción. Hay que acordar el contrato con el Área 1.
  - Identidad y Acceso (Área 7): sin cambios; se usan el rol y los programas a cargo del JWT.
  - Comunicaciones y Auditoría (Área 6): consumen por outbox los nuevos eventos para consolidar la bitácora. No hay notificaciones en esta HU.
- **Documentación de referencia:** `docs/ddd/area-2/07-agregado-ciclo-de-evaluacion.md`, `11-value-objects.md`, `02-lenguaje-ubicuo.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
