# Proposal: HU-07 Pasar las postulaciones a En verificación al cerrar el ciclo

## Why

La Fundación revisa la documentación de un grupo cerrado de postulaciones: las que se recibieron dentro de la ventana. RF-03 y RF-04 ubican la verificación después de la recepción; la decisión D-01 eligió el cierre del ciclo como disparador porque es un único momento verificable y deja un periodo claro entre el cierre y la fecha límite de subsanación.

## What Changes

- Al pasar el ciclo a Cerrado (HU-03), un proceso programado cambia cada postulación **Recibida** del ciclo a **En verificación** y registra `PostulacionEnVerificacion` con actor Sistema (CA-07.1).
- Las postulaciones en preparación nunca enviadas quedan sin efecto: no pasan a ningún estado del PRD y ya no pueden enviarse (CA-07.3); se registra `PostulacionSinEfecto` en la bitácora (RD-125).
- Las Retiradas no cambian (CA-07.2, FA-1). Si un retiro coincide con el cierre, prevalece el primer cambio registrado (FA-4).
- Cada postulante recibe "Tu postulación está en verificación" con la fecha límite de subsanación (CA-07.5).
- El Coordinador recibe una sola vez el resumen del cierre con el total en verificación, o el aviso de que no se recibieron postulaciones (FA-2, RD-131).
- El proceso es idempotente y reanudable: si se interrumpe o se repite, solo procesa las que siguen Recibidas y no duplica eventos ni notificaciones (CA-07.4, FA-3, RD-124).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega el procesamiento de las postulaciones al cierre del ciclo.

## Impact

- **Trazabilidad:**
  - RF-03 y RF-04 (verificación documental posterior a la recepción); RF-29 (notificaciones).
  - HU-07: CA-07.1 a CA-07.5 y FA-1 a FA-4; decisión D-01.
  - Reglas RN-26 (un estado a la vez, sin saltos), RN-03 (bitácora).
  - Reglas implícitas nuevas: RD-124, RD-125 y RD-131.
  - RNF de rendimiento (picos al cierre) y confiabilidad (reanudación).
  - Bitácora: `CicloDePostulacionCerrado`, `PostulacionEnVerificacion` (actor Sistema), `PostulacionSinEfecto`.
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): caso de uso `ProcesarCierreDeCiclo`, consumido desde el trabajo de Hangfire de HU-03.
  - Comunicaciones (Área 6, HU-62 y HU-63): consume `PostulacionEnVerificacion` (con la fecha límite de subsanación), `CicloDePostulacionCerrado` (resumen) y `PostulacionSinEfecto` (anula el plazo de la postulación en preparación).
- **Documentación de referencia:** `docs/ddd/area-1/09-procesos-programados-y-verificacion-documental.md`, `08-agregado-postulacion.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`.
