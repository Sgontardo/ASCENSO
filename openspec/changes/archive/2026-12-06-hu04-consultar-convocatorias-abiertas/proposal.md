# Proposal: HU-04 Consultar las convocatorias abiertas

## Why

El postulante necesita saber a qué programas puede postular y si califica, sin preguntar a la Fundación. RF-02 pide que las convocatorias muestren sus requisitos; el PRD describe que el postulante quiere "entender si califica". Esta HU es la puerta de entrada a HU-05.

## What Changes

- **Convocatorias** lista solo los ciclos en estado Abierto, ordenados por la fecha de cierre más próxima (CA-04.1).
- Cada ciclo muestra programa, tipo de cobertura con monto o porcentaje, periodo académico, universidades y carreras elegibles, fecha y hora de cierre y cupo.
- El detalle muestra los criterios adicionales, los documentos requeridos con su carácter obligatorio u opcional, la fecha límite de subsanación y la acción **Postular** (CA-04.2).
- Si el postulante tiene perfil, cada ciclo indica si su universidad y su carrera están entre las elegibles; si no lo están, se muestra "Tu carrera no es elegible en este programa" y no se ofrece Postular (CA-04.3, FA-2).
- Sin ciclos Abiertos, se muestra el aviso y los Programados con su fecha de apertura (CA-04.4, FA-1).
- Sin perfil, al elegir Postular se pide registrar el perfil (FA-3). Ante un error de carga se ofrece Reintentar (FA-4).
- La lista es pública; el indicador de elegibilidad solo se calcula con un token de postulante (RD-115).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la consulta de convocatorias abiertas y el indicador de elegibilidad.

## Impact

- **Trazabilidad:**
  - RF-02 (consulta de convocatorias); RF-11 y RF-14 (universidades y carreras elegibles del programa).
  - HU-04: CA-04.1 a CA-04.4 y FA-1 a FA-4.
  - Regla RN-14 (ventanas).
  - Regla implícita nueva: RD-115.
  - RNF de rendimiento (consulta frecuente) y de usabilidad.
  - Bitácora: no aplica (consulta).
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): modelo de lectura `ConvocatoriaAbiertaView`.
  - Programas (Área 3): cobertura con monto o porcentaje del programa (se copia al publicar el ciclo, HU-03).
  - Frontend Next.js: páginas Convocatorias y detalle.
- **Documentación de referencia:** `docs/ddd/area-1/07-agregado-ciclo-de-postulacion.md` (Lectura HU-04), `14-casos-de-uso.md`.
