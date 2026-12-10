# Design: HU-68 Generar y compartir el reporte de impacto para un donante

> **Microservicio:** `Ascenso.Reporteria` (`src/Reporteria`, contexto Reportería). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/reporte-de-impacto/spec.md` (requisitos). Usa el microservicio `Ascenso.Reporteria` y la consulta de consentimientos de la HU-67 (PR #24).

Modelo de referencia:
- `docs/ddd/area-6/10-agregado-reporte-de-impacto.md` (agregados `ReporteDeImpacto` y `ProgramacionDeReporteDeImpacto`, umbral de grupos pequeños).
- `15-eventos-de-dominio.md` §3 (eventos que alimentan las proyecciones), `17-consistencia-y-concurrencia.md` y `19-arquitectura-hexagonal-y-antipatrones.md` (`IGeneradorDePdf`, `IAlmacenDeArchivos`).

## Goals / Non-Goals

**Goals:**
- Proyecciones de lectura por programa y periodo alimentadas por eventos (CQRS), para no consultar las bases transaccionales (RN-23).
- Cálculo del reporte con anonimización y perfiles por consentimiento, probado sin base de datos.
- Exportación a PDF, guardado en Firebase, envío al donante y programación al cierre de periodo.

**Non-Goals:**
- Reporte institucional (HU-69) y panel de indicadores (HU-80), aunque comparten proyecciones.
- Pantallas de Next.js.

## Decisions

### 1. Proyecciones (CQRS)
Esquema `reporteria_lectura` con tablas por `(Programa, Periodo)`: becarios por universidad y carrera, promedio, aportes por donante, comprometido, desembolsado, renovaciones, conclusiones y revocaciones. Las alimentan manejadores de eventos de las Áreas 3 a 5, idempotentes por id de evento.

### 2. `ReporteDeImpacto`
- `Generar(donante, programas, periodo, fechaDeCorte, consentimientos, umbral)` produce un objeto inmutable con la sección agregada y la sección individual. Evento `ReporteDeImpactoGenerado`.
- `AgruparGruposPequenos(umbral)`: las categorías con menos becarios que el umbral (5 por defecto) pasan a "Otras" (FA-1).
- La sección individual se arma con `ConsentimientoDePresentacion.AplicaA(periodo, fechaDeCorte)` y solo con `DatosAutorizados`. El modelo de lectura no tiene columnas de ingreso, composición familiar ni identificación, así que no pueden filtrarse por error (CA-68.2).
- Sin aportes ni becarios → resultado `SinDatos` sin crear el reporte (FA-3).

**Patrones:** Aggregate, Specification, Strategy (agrupación).

### 3. Exportar y enviar
`IGeneradorDePdf` arma el PDF; `IAlmacenDeArchivos` (Firebase) lo guarda; `INotificador` (Comunicaciones) lo envía. Si el donante no tiene correo válido, el reporte queda descargable con el aviso (FA-4). Evento `ReporteDeImpactoEnviado` en la bitácora local.

### 4. Programación (Hangfire)
`ProgramacionDeReporteDeImpacto` por donante. El manejador de `PeriodoActualCambiado` (Área 7) encola un trabajo por programación activa que genera y envía el reporte del periodo que terminó (FA-5).

### 5. Rendimiento
La generación lee solo proyecciones; objetivo menor a 2 minutos con 3 programas (CA-68.6). Prueba de rendimiento con datos sembrados.

### 6. Acceso
Permiso `GenerarReporteDeImpacto` verificado en el servidor con el servicio de autorización del Área 7 (RD-23).

## Risks / Trade-offs

- [Proyecciones desactualizadas] → Mitigación: la vista previa muestra la fecha de corte; proceso de reconstrucción desde eventos.
- [Grupos pequeños que se identifican por descarte entre "Otras" y el resto] → Mitigación: si "Otras" queda por debajo del umbral, se suma al grupo más pequeño restante.

## Open Questions

- Formato y diseño del PDF (logotipo y textos de la Fundación).
