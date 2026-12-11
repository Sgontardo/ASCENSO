# Design: HU-80 Consultar el panel de indicadores

> **Microservicio:** `Ascenso.Reporteria` (`src/Reporteria`, contexto Reportería). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/panel-de-indicadores/spec.md` (requisitos). La HU es del Área 7 (RF-40), pero D-A6-01 decide implementar el panel sobre las proyecciones de Reportería del Área 6. Usa `Ascenso.Reporteria` (HU-67, PR #24) y comparte el modelo de lectura con el consolidado institucional (HU-69, PR #26). Nada de eso está mergeado todavía en develop.

Modelo de referencia:
- `docs/ddd/area-7/11-modelo-de-lectura-panel-de-indicadores.md` (proyección, fórmulas y eventos que la alimentan).
- `docs/ddd/area-6/20-decisiones-y-supuestos.md` (D-A6-01), `docs/ddd/area-6/15-eventos-de-dominio.md` §3 y `docs/ddd/area-7/17-trazabilidad-reglas.md` (RD-15, RD-25).
- Nota de diseño de la HU: modelo de lectura CQRS alimentado por eventos y enviado al navegador por WebSocket.

## Goals / Non-Goals

**Goals:**
- `ProyeccionDeIndicadores` por `(Periodo, Programa, Universidad, Ciclo)` alimentada por eventos.
- Cálculo de los cuatro indicadores con sus fórmulas exactas, probado sin base de datos.
- Empuje en tiempo real al panel y recuperación tras una desconexión.

**Non-Goals:**
- Consolidado exportable (HU-69).
- Alertas sobre los indicadores.

## Decisions

### 1. Proyección (CQRS)
Tablas en `reporteria_lectura`: postulaciones por estado y ciclo, decisiones finales, presupuesto (comprometido, desembolsado) por programa y becas en riesgo con su motivo. Manejadores idempotentes por id de evento; `ActualizadoEn` por fila.

### 2. Fórmulas
- Activos por ciclo = Recibida + En verificación + En evaluación.
- Tasa = Otorgadas / (Otorgadas + Rechazadas + No elegibles); sin decisiones → "Sin datos para este filtro".
- Disponible = presupuesto − comprometido.
- Riesgo = beca en estado activo (RD-15) y (permanencia No cumple o compromiso vencido o reporte vencido). `BecaConcluida` o `BecaRevocada` la saca de la lista.

### 3. Tiempo real (SignalR)
Hub `IndicadoresHub` con un grupo por filtro. Al aplicar un evento, el manejador publica el indicador recalculado en pocos segundos (CA-80.2). El cliente guarda la hora de la última actualización; si se desconecta muestra "Datos actualizados a las HH:MM", reintenta con espera creciente y al reconectar pide el estado completo (CA-80.6).

### 4. Detalle y acceso
`VerDetalleDeIndicador(indicador, filtros)` devuelve la lista; los campos socioeconómicos solo con `VerDatosSocioeconomicos` (RD-25). Permiso `VerPanelDeIndicadores` verificado en el servidor con segundo factor.

## Risks / Trade-offs

- [Eventos de vencimiento que faltan (compromiso o reporte vencido)] → Mitigación: `CompromisoNoEntregadoATiempo` y `ReporteAcademicoNoEntregado` ya están en el catálogo; acordar sus campos con las Áreas 3 y 5.

## Open Questions

- Qué estados exactos cuentan como "estado activo" de RD-15 para el indicador (Otorgada, Activa, Suspendida, Renovada) a confirmar con el Área 5.
