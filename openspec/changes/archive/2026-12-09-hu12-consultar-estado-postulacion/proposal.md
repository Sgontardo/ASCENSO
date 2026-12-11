# Proposal: HU-12 Consultar el estado de mi postulación

## Why

El PRD describe que el postulante quiere saber en qué etapa está sin tener que preguntar a la Fundación. RF-01, RF-03 y RF-04 generan estados, rechazos y motivos que el postulante debe ver con los nombres del PRD, mientras RF-08 exige mantener confidenciales las evaluaciones del comité.

## What Changes

- **Mis postulaciones** lista las postulaciones del postulante con número, programa, ciclo, periodo académico, estado actual y fecha del último cambio. Sin postulaciones, enlaza a las convocatorias abiertas (FA-1).
- Una postulación en preparación aparece como **No enviada**, con la fecha de cierre del ciclo y la acción Continuar (FA-3); una sin efecto aparece como "No enviada · ciclo cerrado".
- El detalle muestra la línea de etapas (Recibida → En verificación → En evaluación → resultado) con la fecha y hora de cada cambio (CA-12.1) y el estado con uno de los siete nombres del PRD (CA-12.2).
- Muestra cada documento con su estado y, si está rechazado, el motivo, la fecha límite vigente y la acción Reemplazar documento (CA-12.3).
- Muestra la próxima acción esperada con su fecha límite, calculada por una política (RD-135).
- No elegible: motivo y lista de documentos (FA-2). Otorgada: enlace a la oferta del Área 3 (FA-4).
- Nunca muestra puntuaciones, comentarios ni nombres de evaluadores (CA-12.4); una postulación ajena responde como no encontrada (CA-12.5, FA-5).
- Otorgada y Rechazada se reflejan al recibir los eventos `PostulacionOtorgada` y `PostulacionRechazada` de las Áreas 2 y 3.

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la consulta del estado de las postulaciones propias y los resultados finales recibidos de otras áreas.

## Impact

- **Trazabilidad:**
  - RF-01, RF-03 y RF-04 (necesidad del postulante); RF-08 (confidencialidad de evaluaciones).
  - HU-12: CA-12.1 a CA-12.5 y FA-1 a FA-5.
  - Regla RN-26 (un estado a la vez, nombres del PRD).
  - Regla implícita nueva: RD-135.
  - RNF de confidencialidad y usabilidad.
  - Bitácora: no aplica (consulta); los cambios a Otorgada y Rechazada se registran al consumir los eventos.
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): modelo de lectura `EstadoDePostulacionView`, `PoliticaDeProximaAccion`, consumidores de `PostulacionRechazada` (Área 2) y `PostulacionOtorgada` (Área 3).
  - Ofertas (Área 3): enlace a la oferta de beca.
- **Documentación de referencia:** `docs/ddd/area-1/08-agregado-postulacion.md` (`CambioDeEstado`, transiciones `EnEvaluacion → Otorgada | Rechazada`), `14-casos-de-uso.md`, `03-bounded-context-y-context-map.md`.
