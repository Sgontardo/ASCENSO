# Proposal: HU-13 Retirar voluntariamente una postulación

## Why

Las circunstancias del postulante pueden cambiar. RF-05 le permite desistir antes de que comience la evaluación, para no ocupar tiempo del comité ni cupo. RN-26 exige que el retiro sea un estado único e irreversible, y la reportería necesita contar los retiros.

## What Changes

- Desde el detalle de su postulación (HU-12), el postulante ve **Retirar postulación** solo si está Recibida o En verificación (FA-1).
- Al confirmar, con advertencia de que no se puede deshacer y motivo opcional (máx. 500 caracteres), el sistema verifica de nuevo el estado, la deja **Retirada** y registra `PostulacionRetirada` con estado previo, fecha, hora y motivo (CA-13.1). Cancelar no cambia nada (FA-2).
- Si mientras confirmaba la postulación pasó a En evaluación, el retiro se rechaza e informa el estado actual (CA-13.4, FA-3).
- Retirada es terminal: nadie la devuelve a otro estado (CA-13.3).
- Se notifica al postulante y, si estaba En verificación, al Coordinador.
- La retirada no cuenta para RD-02: con el ciclo Abierto puede crear otra postulación en él; la retirada sigue en su historial y en los reportes (FA-4, CA-13.5, RD-136).
- Una postulación en preparación no se retira: se abandona y queda sin efecto al cierre (RD-137).
- Los intentos por API sobre postulaciones ajenas o en estados no permitidos se rechazan (FA-5).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega el retiro voluntario de una postulación.

## Impact

- **Trazabilidad:**
  - RF-05 (retiro voluntario).
  - HU-13: CA-13.1 a CA-13.5 y FA-1 a FA-5.
  - Reglas RN-26, RN-03, RD-02.
  - Reglas implícitas nuevas: RD-136 y RD-137.
  - RNF de concurrencia y auditoría.
  - Bitácora: `PostulacionRetirada` (postulante, estado previo, motivo, fecha y hora).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): método `Retirar` de `Postulacion`.
  - Comunicaciones (Área 6): consume `PostulacionRetirada` (confirmación, aviso al Coordinador, anula plazos).
  - Reportería (Área 6): cuenta los retiros por ciclo.
- **Documentación de referencia:** `docs/ddd/area-1/08-agregado-postulacion.md` (invariante 9), `15-consistencia-y-concurrencia.md` (retiro simultáneo), `13-eventos-de-dominio.md`.
