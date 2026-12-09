# Design: HU-53 Alertar el reporte académico no entregado

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. Proceso programado de `Application` sobre Gestión de la Beca.

## Goals / Non-Goals

**Goals:** proceso diario idempotente, `ReporteAcademicoNoEntregado`, resumen al Coordinador, repetición cada 7 días y propuesta al tercer aviso.
**Non-Goals:** recordatorios antes del vencimiento (Área 6); la decisión sobre la propuesta (HU-55).

## Decisions

Gestión de la Beca detecta el vencimiento y registra el aviso y la propuesta. Comunicaciones entrega los avisos. La fuente de la consecuencia por falta de reporte queda en D4.

### 1. Proceso diario
Servicio de `Application` en Hangfire que usa un puerto de consulta (`IBecasQueries`): becas `Activa`/`Renovada`/`Suspendida` con seguimiento abierto, fecha límite vencida (`IReloj`) y sin reporte vigente (`Recibido` o `Evaluado`) de ningún origen. Usa el periodo y la fecha límite recibidos por `PeriodoDeReporteAbierto`.

### 2. Idempotencia
Tabla `avisos_de_reporte` con clave `(beca, periodo, día)`: no repite avisos del mismo día tras una interrupción. Cada 7 días (configurable) repite. Al llegar el reporte (HU-51 o HU-52) se marca el seguimiento y el proceso deja de alertar.

### 3. Pausa
Una beca con suspensión de tipo `PausaSolicitada` vigente durante todo el periodo se excluye. La excepción solo aplica si la pausa cubre todo el periodo cursado. `IBecasQueries` encapsula este predicado (con proyección mínima/stub verificable en `CA-53.4` que se conecta a `suspensiones` cuando se agregan en HU-55/HU-60).

### 4. Propuesta al tercer aviso
Se introduce `ConsecuenciaPropuesta` (estado `Pendiente`, origen `ReporteNoEntregado`) con la consecuencia configurada en el programa para el incumplimiento. HU-54 reutiliza la entidad con origen `Evaluacion`; HU-55 la decide. El Coordinador recibe la notificación con el enlace.

### 5. Eventos
`ReporteAcademicoNoEntregado`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoAcademicoId`, `periodo`, `diasDeAtraso`, `numeroDeAviso`, `instante`. Gestión de la Beca lo proyecta en su historial de reportes (`becaId` y `periodoAcademicoId`).

## Risks / Trade-offs

- [No está definido de dónde sale la consecuencia por no entregar] → se toma de `IConfiguracionDelPrograma`; si falta, se avisa sin proponer y se alerta a la Dirección.

## Migration Plan

Migración con `avisos_de_reporte` y la tabla `consecuencias_propuestas` (si aún no existe). Rollback: revertirla.

## Open Questions

- Campo de configuración del Área 3 con la consecuencia por reporte no entregado.
- Hora diaria de ejecución y zona horaria (`IReloj`, decisión 11).
