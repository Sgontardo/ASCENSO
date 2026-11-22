# Proposal: HU-19 Cerrar el periodo de revisión del ciclo

## Why

Con la HU-18, los evaluadores envían sus evaluaciones, pero el periodo de revisión nunca se cierra. Mientras siga abierto, nadie puede ver las puntuaciones cruzadas (RN-08) ni consolidar el ranking (HU-20). RF-08 pide que el Coordinador cierre la revisión cuando cada postulación tiene sus evaluaciones independientes (RN-07), y que eso quede registrado y se notifique.

## What Changes

- El Coordinador consulta el **avance de revisión** del ciclo: por postulación, cuántas evaluaciones están Asignadas, En borrador, Enviadas y Anuladas, sin puntuaciones (CA-19.6, RD-76).
- El Coordinador **cierra el periodo de revisión**. El sistema lo cierra solo si se cumplen las dos condiciones:
  - ninguna evaluación válida está pendiente (FA-1, RD-72);
  - cada postulación En evaluación tiene el mínimo de evaluaciones Enviadas: dos, o una con excepción (FA-2).

  Una postulación sin evaluaciones también impide el cierre (RD-73), y solo cuentan las postulaciones En evaluación (RD-71). El cierre es definitivo (RD-74): se registra `PeriodoDeRevisionCerrado` y se notifica a los evaluadores (CA-19.1, RD-79).
- **Tras el cierre:**
  - no se aceptan envíos, borradores, declaraciones ni asignaciones (CA-19.5);
  - el evaluador ve las puntuaciones, los comentarios y el nombre de los demás evaluadores de las postulaciones que evaluó (CA-19.3, RD-75);
  - el evaluador no ve nada de lo que no evaluó (CA-19.4);
  - el Coordinador ve todas las evaluaciones (RD-76).
- **Alerta de vencimiento (FA-3, RF-26):** al vencer la fecha límite con evaluaciones pendientes, un proceso programado registra `FechaLimiteDeRevisionVencida`, una sola vez por ciclo, para avisar al Coordinador (RD-78). El periodo no se cierra solo.
- **Concurrencia:** el cierre y la asignación de evaluadores toman el ciclo con un bloqueo exclusivo. Así, el cierre nunca ve un avance desactualizado frente a envíos o asignaciones en curso (RD-77).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `evaluacion`: se agregan los requisitos del cierre del periodo de revisión:
  - avance;
  - cierre y sus bloqueos;
  - carácter definitivo;
  - efectos del cierre;
  - visibilidad cruzada;
  - alerta de vencimiento;
  - concurrencia, bitácora y acceso.

  Los requisitos de las HU-14 a HU-18 no cambian.

## Impact

- **Trazabilidad:**
  - RF-08 (cierre de la revisión), RF-26 (alertas programadas), RF-35 (bitácora) y RF-37 (acceso por tipo de usuario).
  - HU-19: CA-19.1 a CA-19.6 y FA-1 a FA-4.
  - Reglas RN-07, RN-08 y RN-03. Reglas implícitas nuevas: RD-71 a RD-79.
  - RNF de consistencia bajo concurrencia, confidencialidad, trazabilidad, procesamiento en segundo plano y seguridad.
- **Microservicios:**
  - `Ascenso.Evaluacion` (**modificado**):
    - `CicloDeEvaluacion` incorpora el cierre con reglas y la alerta de vencimiento.
    - Servicio de dominio `PoliticaDeVisibilidad`.
    - Consultas de avance y de puntuaciones del comité, y comandos de cierre y de alerta.
    - API del Coordinador `…/revision` y endpoint del evaluador `…/puntuaciones-del-comite`.
    - Trabajo recurrente de Hangfire.
    - Migración `Hu19CierreDeRevision`.
  - Comunicaciones y Auditoría (Área 6): recibe `PeriodoDeRevisionCerrado` (con los evaluadores a notificar) y `FechaLimiteDeRevisionVencida` (alerta al Coordinador) por el outbox.
  - Postulaciones (Área 1): sin cambios de contrato; se reutiliza el catálogo de postulaciones En evaluación.
- **Documentación de referencia:** `docs/ddd/area-2/02-lenguaje-ubicuo.md`, `07-agregado-ciclo-de-evaluacion.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md`.
