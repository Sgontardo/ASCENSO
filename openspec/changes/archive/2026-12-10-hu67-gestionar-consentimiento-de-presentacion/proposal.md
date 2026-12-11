# Proposal: HU-67 Dar o retirar el consentimiento de presentación al donante

## Why

RF-33 pide reportes de impacto para los donantes con datos agregados, "salvo que el becario haya aceptado explícitamente ser presentado de forma individual a su donante". Hace falta que el propio becario pueda dar ese consentimiento, elegir qué datos autoriza y retirarlo cuando quiera, y que la Fundación tenga constancia de cada decisión (RN-22). Sin esta HU, el reporte de impacto (HU-68) no puede incluir perfiles individuales sin exponer a nadie.

## What Changes

- El Becario entra a **Mi beca › Privacidad**, ve qué donantes financian su programa y qué se compartiría si acepta: nombre, universidad, carrera, promedio y un testimonio opcional. El sistema explica que nunca se comparten ingreso familiar, composición familiar ni identificación.
- El Becario acepta ser presentado de forma individual (con su testimonio opcional) y confirma. Queda un consentimiento **Otorgado** con fecha, hora, beca y datos autorizados; se registra `ConsentimientoOtorgado` y el becario recibe una confirmación (CA-67.2).
- Todo becario que nunca decidió se considera **sin consentimiento** y solo aparece en datos agregados (FA-2, CA-67.1).
- El Becario puede **retirar** su consentimiento: queda Retirado, se registra `ConsentimientoRetirado` y desde ese momento ningún reporte nuevo incluye sus datos individuales; los ya enviados no cambian (FA-1, CA-67.3).
- Si la beca queda Concluida o Revocada, el consentimiento deja de aplicarse a los periodos posteriores (FA-3).
- Los datos prohibidos nunca pueden autorizarse ni aparecer en el perfil individual (CA-67.4).

## Capabilities

### New Capabilities

- `consentimiento-de-presentacion`: consentimiento explícito del becario para ser presentado de forma individual a su donante, con su historial (Área 6, BC Reportería).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-33 (presentación individual solo con consentimiento explícito).
  - HU-67: CA-67.1 a CA-67.4 y FA-1 a FA-3.
  - Reglas RN-22 (datos agregados salvo consentimiento) y RN-03 (bitácora); RNF de protección de datos personales.
  - Bitácora: `ConsentimientoOtorgado`, `ConsentimientoRetirado`.
- **Microservicios:**
  - `Ascenso.Reporteria` (**nuevo**, primera HU del contexto Reportería), con su estructura hexagonal, su bitácora local y su outbox, que reutilizan las HU-68, HU-69 y HU-80. Cambios en el dominio:
    - Agregado `ConsentimientoDePresentacion` con su historial de cambios.
    - Value object `DatosAutorizados`.
  - Becas (Áreas 3 a 5): publican `BecaConcluida` y `BecaRevocada`; se consulta qué donantes financian el programa de la beca (Área 3).
  - Comunicaciones (Área 6): envía la confirmación al becario.
- **Documentación de referencia:** `docs/ddd/area-6/09-agregado-consentimiento-de-presentacion.md`, `13-value-objects.md`, `15-eventos-de-dominio.md`, `18-trazabilidad-reglas.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.
