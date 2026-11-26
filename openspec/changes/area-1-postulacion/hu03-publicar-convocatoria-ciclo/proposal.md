# Proposal: HU-03 Publicar la convocatoria de un ciclo de postulación

## Why

Las postulaciones se reciben dentro de un ciclo de postulación de un programa: una ventana con fechas, cupo, documentos requeridos y criterios publicados. RF-02 pide que el Coordinador del programa publique esa convocatoria y que la recepción se abra y se cierre sola en sus fechas; RN-14 y RD-04 exigen que las ventanas no se extiendan una vez abiertas. Sin esta HU no hay convocatorias que consultar (HU-04) ni ciclos a los que postular (HU-05).

## What Changes

- El Coordinador responsable, con verificación en dos pasos, elige **Nuevo ciclo de postulación** en un programa Vigente. El sistema muestra en solo lectura lo heredado de la configuración aprobada (universidades y carreras elegibles, cobertura, duración y condiciones de permanencia) (CA-03.9).
- El Coordinador indica periodo académico, apertura y cierre (fecha y hora), fecha límite de subsanación, cupo (precargado con el cupo disponible del programa), documentos requeridos (obligatorio u opcional) y criterios adicionales opcionales (promedio mínimo y umbral de ingreso familiar).
- El sistema valida: apertura no en el pasado, apertura < cierre < subsanación (CA-03.3, FA-1); 0 < cupo ≤ disponible, con desglose (CA-03.4, FA-2); al menos un obligatorio (CA-03.5, FA-3); sin ventana superpuesta con otro ciclo del programa (FA-4).
- El ciclo queda **Programado**, o **Abierto** si la apertura es inmediata, y se registra `CicloDePostulacionPublicado` (CA-03.1).
- Un proceso programado abre el ciclo al llegar la apertura y lo cierra al llegar el cierre, registrando `CicloDePostulacionAbierto` y `CicloDePostulacionCerrado` (CA-03.2). Lo que ocurre con las postulaciones al cierre es de HU-07.
- Un ciclo Programado se puede editar con las mismas validaciones (`CicloDePostulacionModificado`, FA-5); uno Abierto o Cerrado no admite cambios de fechas, cupo ni documentos (CA-03.6, FA-6, RD-04).
- Se niega el acceso a un Coordinador que no es el responsable del programa (CA-03.7) y no se publica en un programa que no está Vigente (CA-03.8, FA-7).
- Se exponen a otras áreas los datos del ciclo que el Área 2 ya consume (`GET /ciclos/{id}`).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la publicación, edición, apertura y cierre automáticos de los ciclos de postulación.

## Impact

- **Trazabilidad:**
  - RF-02 (convocatorias y ciclos de postulación).
  - HU-03: CA-03.1 a CA-03.9 y FA-1 a FA-7.
  - Reglas RN-14 (ventanas con fecha límite que no se extienden), RN-15, RD-04 (inmutabilidad con el ciclo Abierto), RN-03 (bitácora); estados del programa (HU-28).
  - Reglas implícitas nuevas: RD-109 a RD-114.
  - RNF de seguridad (verificación en dos pasos, alcance por programa) y de auditoría.
  - Bitácora: `CicloDePostulacionPublicado`, `CicloDePostulacionModificado`, `CicloDePostulacionAbierto`, `CicloDePostulacionCerrado`.
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): agregado `CicloPostulacion`, trabajo de Hangfire de apertura y cierre.
  - Programas y fondos (Área 3): estado del programa, configuración aprobada, coordinador responsable (HU-26) y cupo disponible (cupo, ofertas emitidas vigentes y becas vigentes).
  - Calendario (Área 7, HU-78): periodos académicos registrados.
  - Evaluación (Área 2): consume `GET /ciclos/{id}` y `CicloDePostulacionCerrado`.
  - Comunicaciones (Área 6): consume `CicloDePostulacionCerrado` (sin notificación en esta HU).
- **Documentación de referencia:** `docs/ddd/area-1/07-agregado-ciclo-de-postulacion.md`, `09-procesos-programados-y-verificacion-documental.md`, `11-value-objects.md`, `13-eventos-de-dominio.md` y `15-consistencia-y-concurrencia.md`.
