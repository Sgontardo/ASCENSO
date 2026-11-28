# Proposal: HU-80 Consultar el panel de indicadores

## Why

La Dirección necesita seguir la gestión de la Fundación en el momento: cuántos postulantes hay activos, qué tasa de aprobación hay, cuánto presupuesto se ejecutó y qué becarios están en riesgo. RF-40 y el RNF de actualizaciones en tiempo real piden un panel que se actualice solo a medida que ocurren los hechos, sin recargar la página y sin frenar el trabajo diario del equipo.

## What Changes

- La Dirección abre el **Panel de indicadores** y ve, para el periodo Actual y todos los programas (CA-80.1):
  - postulantes activos por ciclo (postulaciones Recibidas, En verificación o En evaluación);
  - tasa de aprobación (Otorgadas entre las postulaciones con decisión final: Otorgada, Rechazada o No elegible) (CA-80.3);
  - presupuesto ejecutado frente a disponible (desembolsado, comprometido y disponible por programa);
  - becarios en riesgo de incumplimiento (becas en estado activo, RD-15, con permanencia No cumple o con un compromiso o reporte académico vencido) (CA-80.4).
- Filtra por periodo, programa o universidad.
- Cuando ocurre un evento relevante (nueva postulación, desembolso pagado, cambio de estado de una beca), el panel se actualiza solo en pocos segundos (CA-80.2).
- Los indicadores se calculan desde un modelo de lectura propio, sin afectar postulaciones ni desembolsos (CA-80.5).
- Clic en un indicador muestra la lista que lo compone; los datos socioeconómicos solo con ese permiso (FA-1, RD-25).
- Si se cae la conexión en tiempo real, muestra "Datos actualizados a las HH:MM", reintenta y se pone al día al reconectar (FA-2, CA-80.6).
- Sin datos, el indicador aparece en cero con "Sin datos para este filtro" (FA-3).
- Sin el permiso de ver el panel, acceso denegado (FA-4).

## Capabilities

### New Capabilities

- `panel-de-indicadores`: panel de la Dirección con los cuatro indicadores clave, actualizado en tiempo real desde un modelo de lectura separado (Área 7, RF-40; implementado sobre las proyecciones de Reportería del Área 6).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-40 (panel de indicadores) y RNF de actualizaciones en tiempo real.
  - HU-80: CA-80.1 a CA-80.6 y FA-1 a FA-4.
  - Reglas RD-15 (estados activos de una beca), RD-25 (datos socioeconómicos) y RN-23 (consultas sin afectar la operación).
  - Bitácora: ninguna (solo lectura).
- **Microservicios:**
  - `Ascenso.Reporteria` (**modificado**; lo crea la HU-67): proyección `ProyeccionDeIndicadores`, que puede compartir el modelo de lectura con el consolidado institucional (HU-69), y hub de tiempo real (D-A6-01).
  - Áreas 1 a 5: publican los eventos que alimentan los indicadores (postulaciones, decisiones, desembolsos, estado de becas, permanencia, compromisos y reportes vencidos).
  - Identidad y Acceso (Área 7): permiso de ver el panel y de ver datos socioeconómicos.
- **Documentación de referencia:** `docs/ddd/area-7/11-modelo-de-lectura-panel-de-indicadores.md`, `docs/ddd/area-6/20-decisiones-y-supuestos.md` (D-A6-01), `docs/ddd/area-6/15-eventos-de-dominio.md` y `docs/ddd/area-7/17-trazabilidad-reglas.md`.
