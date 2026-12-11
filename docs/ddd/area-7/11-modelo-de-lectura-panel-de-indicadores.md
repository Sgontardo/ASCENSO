# 11 · Modelo de lectura `ProyeccionDeIndicadores` (panel de indicadores)

**RF:** RF-40 · **HU:** HU-80
**Propósito:** que la Dirección vea al instante cuatro indicadores de la gestión, sin frenar la operación diaria.

No es un agregado: es un **modelo de lectura (CQRS)** alimentado por eventos. Su definición es del Área 7; se **implementa** con la misma técnica y en el mismo almacén de lectura que las proyecciones del contexto Reportería e Indicadores del Área 6 ([`area-6/10`](../area-6/10-agregado-reporte-de-impacto.md) §4), porque es un modelo igual al del consolidado institucional (D-A7-02).

## 1. Indicadores

| Indicador | Definición |
|---|---|
| Postulantes activos por ciclo | Postulaciones en Recibida, En verificación o En evaluación, por ciclo |
| Tasa de aprobación | Otorgadas ÷ (Otorgada + Rechazada + No elegible). Si el divisor es 0, se muestra "Sin datos" |
| Presupuesto ejecutado vs. disponible | Por programa: desembolsado, comprometido (`PresupuestoReservado` − `PresupuestoLiberado` − desembolsado), disponible = total − comprometido − desembolsado |
| Becarios en riesgo | Becas en estado activo (Otorgada, Activa, Suspendida, Renovada — RD-15) con `PermanenciaIncumplida` vigente, `CompromisoNoEntregadoATiempo` o `ReporteAcademicoNoEntregado` sin resolver |

## 2. Eventos que lo actualizan

| Indicador | Eventos |
|---|---|
| Postulantes activos | `PostulacionRecibida`, `PostulacionEnVerificacion`, `PostulacionEnEvaluacion`, `PostulacionNoElegible`, `PostulacionRetirada`, `PostulacionOtorgada`, `PostulacionRechazada` |
| Tasa de aprobación | `PostulacionOtorgada`, `PostulacionRechazada`, `PostulacionNoElegible` |
| Presupuesto | `AporteRegistrado`, `AporteAjustado`, `PresupuestoReservado`, `PresupuestoLiberado`, `DesembolsoPagado`, `DesembolsoDevuelto` |
| Becarios en riesgo | `PermanenciaIncumplida`, `PermanenciaCumplida`, `LlamadoDeAtencionRegistrado`, `CompromisoNoEntregadoATiempo`, `ReporteAcademicoNoEntregado`, `ReporteAcademicoRecibido`, cambios de estado de la beca (`BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRenovada`, `BecaConcluida`, `BecaRevocada`) |

Cada evento que cambia un indicador publica `IndicadoresActualizados` (técnico) para empujar el cambio por tiempo real.

## 3. Reglas

- Se alimenta **solo** de eventos de integración, guarda su `FechaDeActualizacion` y **nunca** se usa para decidir operaciones transaccionales (RN-23).
- Al reconectarse, el panel muestra "datos actualizados a las HH:MM".
- El detalle de un indicador muestra datos socioeconómicos solo a quien tiene `VerDatosSocioeconomicos` (RD-25).

## 4. Consultas y acceso

| Consulta | Quién |
|---|---|
| `ConsultarPanelDeIndicadores(filtros)` | Permiso `VerPanelDeIndicadores` (base: Dirección) |
| `VerDetalleDeIndicador(indicador, filtros)` | Igual; con datos socioeconómicos solo con `VerDatosSocioeconomicos` |

Sin comandos ni bitácora (son consultas).

## 5. Puertos

| Puerto | Implementación prevista |
|---|---|
| `IProyeccionStore` | Tablas de lectura en la base `ascenso_reporteria` del microservicio Reportería y Cumplimiento (Área 6) |
| `IEmisorEnTiempoReal` | WebSocket (SignalR) |
| `IServicioDeAutorizacion` | Identidad y Acceso |
