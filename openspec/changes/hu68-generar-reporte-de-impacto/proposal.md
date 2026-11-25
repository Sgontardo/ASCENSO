# Proposal: HU-68 Generar y compartir el reporte de impacto para un donante

## Why

Los donantes quieren saber cómo se usan sus fondos. Hoy armar ese informe lleva días de trabajo manual y se corre el riesgo de exponer datos sensibles de los becarios. RF-33 pide generar el reporte de impacto "en minutos, no en días", solo con datos agregados, salvo los perfiles de los becarios que dieron su consentimiento (HU-67, RN-22).

## What Changes

- La Dirección entra a **Reportes › Impacto para donante** y elige el donante, uno o todos los programas que financia y el periodo académico.
- El sistema calcula por programa: número de becarios, distribución por universidad y carrera, aporte del donante frente a lo comprometido y desembolsado, promedio académico agregado y tasas de renovación, conclusión y revocación (CA-68.1).
- Excluye todos los datos personales y socioeconómicos individuales (CA-68.2). Una carrera o universidad con menos de 5 becarios (configurable) se agrupa en "Otras" (FA-1, CA-68.4).
- Agrega una sección de perfiles individuales solo con los becarios con consentimiento Otorgado y con los datos que autorizaron (CA-68.3); si no hay ninguno, lo indica (FA-2).
- Muestra la vista previa con la fecha de corte; la Dirección elige **Exportar y enviar**: se genera el PDF, se guarda en Firebase, se envía al contacto del donante y se registra `ReporteDeImpactoEnviado` (CA-68.5).
- Si el donante no tiene correo válido, el PDF se puede descargar pero no se envía (FA-4). Si no hay aportes ni becarios en el periodo, se informa y se conservan los filtros (FA-3).
- La Dirección puede programar el envío automático al cierre de cada periodo (FA-5).
- El reporte se genera sin trabajo manual en menos de 2 minutos (CA-68.6).

## Capabilities

### New Capabilities

- `reporte-de-impacto`: reporte de impacto agregado por donante y periodo, con perfiles individuales solo con consentimiento, exportación a PDF, envío y programación (Área 6, BC Reportería).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-33 (reporte de impacto para donantes).
  - HU-68: CA-68.1 a CA-68.6 y FA-1 a FA-5.
  - Reglas RN-22 (agregados salvo consentimiento), RN-23 (consultas pesadas sin afectar la operación), RN-12 (verificación en dos pasos de la Dirección) y RN-03 (bitácora).
  - Bitácora: `ReporteDeImpactoGenerado`, `ReporteDeImpactoEnviado`.
- **Microservicios:**
  - `Ascenso.Reporteria` (**modificado**; lo crea la HU-67). Cambios en el dominio:
    - Agregados `ReporteDeImpacto` y `ProgramacionDeReporteDeImpacto`.
    - Proyecciones de lectura alimentadas por eventos (becas, aportes, desembolsos, resultados académicos).
    - Usa la consulta de consentimientos vigentes de la HU-67.
  - Programas y Fondos (Área 3): aportes y donantes (HU-29), contacto del donante.
  - Desembolsos (Área 4) y Seguimiento académico (Área 5): publican los eventos que alimentan las proyecciones.
  - Comunicaciones (Área 6): envía el correo al donante.
  - Calendario académico (Área 7): `PeriodoActualCambiado` dispara los envíos programados.
- **Documentación de referencia:** `docs/ddd/area-6/10-agregado-reporte-de-impacto.md`, `15-eventos-de-dominio.md` §3, `17-consistencia-y-concurrencia.md`, `18-trazabilidad-reglas.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.
