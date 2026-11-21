# Proposal: HU-18 Registrar la evaluación de una postulación

## Why

Con la HU-17, el evaluador ya declara su conflicto de interés y ve el expediente y la rúbrica, pero todavía no puede puntuar. RF-08 pide registrar la evaluación de cada postulación según la rúbrica. Sin eso no hay puntajes de evaluador, y sin puntajes no se pueden hacer el cierre de la revisión (HU-19), el ranking (HU-20) ni las discrepancias (HU-21).

## What Changes

- El evaluador **guarda un borrador** de su evaluación, con una puntuación y un comentario por criterio, sin completarla (FA-1).
  - Cada guardado reemplaza el borrador anterior. El primero pasa la evaluación de Asignada a En borrador (RD-65).
  - Toda puntuación ingresada debe estar dentro del rango de su criterio y ser de un criterio de la rúbrica, también en el borrador (CA-18.3, RD-64).
- El evaluador **envía** la evaluación. El sistema la acepta solo si todos los criterios tienen una puntuación dentro de su rango y un comentario no vacío (FA-2, FA-3, CA-18.2).
  - Al enviarla, el sistema calcula el puntaje del evaluador, normalizado y ponderado sobre 100 con 2 decimales (CA-18.1).
  - La evaluación pasa a Enviada, ya no se puede modificar (CA-18.5) y se registra `EvaluacionEnviada` con el puntaje, sin las notas.
  - Un envío rechazado no guarda nada (RD-66).
- Guardar y enviar exigen la declaración sin conflicto (RD-63) y el periodo de revisión abierto (FA-4). La fecha límite vencida no lo impide (RD-68).
- Una evaluación Anulada (HU-14 FA-3 o HU-17) no se puede enviar (FA-6).
- **Doble envío:** dos envíos de la misma evaluación se procesan uno detrás del otro. El segundo informa que ya fue enviada (FA-5, RD-70).
- **Ceguera entre evaluadores:** el evaluador ve solo sus propias notas y su puntaje. Mientras el periodo esté abierto, nunca ve los de otros evaluadores (CA-18.4, RN-08, RD-69).
- **Concurrencia:**
  - Dos evaluadores que envían a la vez evaluaciones de la misma postulación no se afectan (CA-18.6).
  - Guardar, enviar y declarar leen el periodo de revisión con un bloqueo compartido, para no cruzarse con el cierre de la HU-19. Esto adelanta la decisión 48 de 18.
- **Reloj del sistema:** se recorta a microsegundos, la precisión con la que PostgreSQL guarda las fechas. Así, la fecha que devuelve un comando es la misma que se lee después.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `evaluacion`: se agregan los requisitos del registro de la evaluación:
  - borrador y envío;
  - completitud, rango y declaración previa;
  - revisión cerrada, inmodificable, doble envío y anulada;
  - ceguera, concurrencia, bitácora y acceso.

  Los requisitos de las HU-14 a HU-17 no cambian.

## Impact

- **Trazabilidad:**
  - RF-08 (registrar la evaluación con la rúbrica), RF-37 (acceso por tipo de usuario) y RF-35 (bitácora).
  - HU-18: CA-18.1 a CA-18.6 y FA-1 a FA-6.
  - Reglas RN-08, RN-02 y RN-03. Reglas implícitas nuevas: RD-63 a RD-70.
  - RNF de consistencia bajo concurrencia, confidencialidad, trazabilidad y seguridad (JWT validado en la API, 2FA para el comité).
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**):
    - `Evaluacion` incorpora las notas, el puntaje, el borrador y el envío.
    - La `Rubrica` verifica las notas y calcula el puntaje.
    - Dos endpoints nuevos del evaluador: `PUT …/borrador` y `POST …/envio`.
    - El expediente incluye las notas propias.
    - Bloqueos `FOR UPDATE` de la evaluación y `FOR SHARE` del ciclo.
    - Migración `Hu18RegistrarEvaluacion`.
  - Comunicaciones y Auditoría (Área 6): recibe `EvaluacionEnviada` por el outbox para consolidar la bitácora. No hay notificación.
  - Sin cambios en los contratos con el Área 1 ni con el Área 7.
- **Documentación de referencia:** `docs/ddd/area-2/02-lenguaje-ubicuo.md`, `07-agregado-ciclo-de-evaluacion.md`, `08-agregado-evaluacion.md`, `11-value-objects.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
