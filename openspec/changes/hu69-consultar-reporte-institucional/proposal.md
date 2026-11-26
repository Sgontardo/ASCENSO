# Proposal: HU-69 Consultar el reporte consolidado institucional

## Why

La Dirección necesita evaluar la gestión global de la Fundación: cuántos postulantes y becarios activos hay y cuánto presupuesto se gestiona y se desembolsa, por periodo, universidad, carrera y programa (RF-34). Hoy eso exige juntar datos de varias áreas a mano, y una consulta grande sobre las bases transaccionales podría ralentizar postulaciones, evaluaciones y desembolsos (RN-23).

## What Changes

- La Dirección entra a **Reportes › Consolidado institucional** y ve los totales del periodo actual: postulaciones por estado, becarios con beca Activa o Renovada, presupuesto gestionado (suma de aportes) y desembolsado, con la fecha y hora de actualización de los datos (CA-69.1, CA-69.4).
- Filtra o agrupa por periodo académico, universidad, carrera y programa, y el sistema recalcula la vista (CA-69.2).
- Exporta la vista en CSV o PDF; si la exportación tarda, se genera en segundo plano y se notifica al terminar (FA-1). Cada exportación registra `ReporteInstitucionalExportado`.
- La consulta se resuelve sobre un modelo de lectura separado, sin degradar las operaciones diarias aunque abarque todos los periodos (FA-1, CA-69.3).
- Si los filtros no tienen datos, los totales aparecen en cero y se conservan los filtros (FA-2).
- Un Coordinador o un Administrador financiero no acceden a esta vista (FA-3, CA-69.5).

## Capabilities

### New Capabilities

- `reporte-institucional`: vista consolidada de todos los programas con totales filtrables y agrupables, y su exportación (Área 6, BC Reportería).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-34 (reporte consolidado institucional).
  - HU-69: CA-69.1 a CA-69.5 y FA-1 a FA-3.
  - Reglas RN-23 (consultas pesadas sin afectar la operación), RN-12 (verificación en dos pasos) y RN-03 (las exportaciones quedan en la bitácora).
  - Bitácora: `ReporteInstitucionalExportado` (la consulta en sí no se registra).
- **Microservicios:**
  - `Ascenso.Reporteria` (**modificado**; lo crea la HU-67). Cambios:
    - Proyección `ProyeccionInstitucional` alimentada por eventos, compartida con las proyecciones de la HU-68 y con el panel de la HU-80.
    - Agregado `ExportacionDeReporte` para las exportaciones en segundo plano.
  - Áreas 1 a 5: publican los eventos de postulaciones, becas, aportes y desembolsos que alimentan la proyección.
  - Comunicaciones (Área 6): aviso de exportación lista.
- **Documentación de referencia:** `docs/ddd/area-6/05-agregados-resumen.md`, `15-eventos-de-dominio.md` §3, `17-consistencia-y-concurrencia.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.
