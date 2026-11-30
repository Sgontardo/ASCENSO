# Proposal: HU-02 Verificar el no doble beneficio al iniciar una postulación

## Why

La Fundación no permite el doble beneficio. RF-01 prohíbe postular a un programa si el postulante ya tiene una beca vigente en el mismo periodo académico, salvo que el programa permita acumulación (Regla A), y RN-01 prohíbe siempre dos becas de cobertura completa vigentes a la vez (Regla B). La verificación debe ocurrir antes de crear la postulación (HU-05, paso 2), para no ocupar tiempo del postulante ni del equipo con una postulación que no podría otorgarse.

## What Changes

- Al elegir **Postular**, el sistema consulta las becas vigentes del postulante por su identificación, en todos los programas (HU-02 paso 2). Cuenta como vigente una beca Otorgada, Activa, Suspendida o Renovada (RD-05); Concluida o Revocada no cuenta (CA-02.5, CA-02.6).
- Sin becas vigentes, el postulante puede continuar (CA-02.1).
- Regla A: beca vigente en el mismo periodo académico del ciclo destino y programa sin acumulación → bloqueo con el mensaje de la HU (CA-02.2, FA-1).
- Regla A con acumulación: si no se viola la Regla B, se permite continuar y la postulación queda marcada **con acumulación**, indicando la beca con la que se acumula (CA-02.3, FA-2).
- Regla B: beca vigente de cobertura completa (en cualquier periodo) y programa destino de cobertura completa → bloqueo, aunque el programa permita acumulación (CA-02.4, FA-3, RD-106).
- Cada bloqueo registra `PostulacionBloqueadaPorDobleBeneficio` con postulante, programa destino, beca que causó el bloqueo y regla aplicada; no se crea la postulación.
- Si el servicio de becas (Área 5) o el de programas (Área 3) no responde, el sistema no permite continuar (falla cerrada, RD-107).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `postulaciones`: agrega la verificación de no doble beneficio previa a la creación de la postulación.

## Impact

- **Trazabilidad:**
  - RF-01 (no doble beneficio y acumulación).
  - HU-02: CA-02.1 a CA-02.6 y FA-1 a FA-3.
  - Reglas RN-01 (Regla B), RD-05 (beca vigente), RN-03 (bitácora del bloqueo).
  - Reglas implícitas nuevas: RD-106 a RD-108.
  - RNF de disponibilidad (falla cerrada) y de auditoría.
  - Bitácora: `PostulacionBloqueadaPorDobleBeneficio`.
- **Microservicios:**
  - `Ascenso.Postulaciones` (modificado): política `PoliticaDobleBeneficio` y servicio `VerificadorDeDobleBeneficio`, usados por `IniciarPostulacion` (HU-05).
  - Becas y seguimiento (Área 5) / ofertas (Área 3): consulta de becas vigentes por identificación (puerto `IHistorialDeBecas`).
  - Programas (Área 3): tipo de cobertura y si permite acumulación del programa destino (puerto `IProgramas`).
  - La Regla B se vuelve a verificar al emitir y aceptar la oferta (Área 3); esta HU no la sustituye.
- **Documentación de referencia:** `docs/ddd/area-1/10-consulta-de-becas-vigentes.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md` y `16-trazabilidad-reglas.md`.
