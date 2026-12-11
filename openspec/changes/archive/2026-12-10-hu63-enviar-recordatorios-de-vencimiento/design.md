# Design: HU-63 Enviar recordatorios antes de un vencimiento

> **Microservicio:** `Ascenso.Comunicaciones` (`src/Comunicaciones`, contexto Comunicaciones). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/recordatorios/spec.md` (requisitos). El microservicio `Ascenso.Comunicaciones`, sus canales y su envío en segundo plano los define la HU-62 (change `hu62-notificar-hitos-del-proceso`, PR #19), que todavía no está mergeada en develop.

Modelo de referencia:
- `docs/ddd/area-6/07-agregado-plazo-y-politica-de-comunicacion.md` (agregados `Plazo` y `PoliticaDeComunicacion`, invariantes I-P1 a I-P5, tabla de eventos que abren, cumplen y anulan cada plazo).
- `14-servicios-fabricas-y-repositorios.md` (`ProgramadorDeRecordatorios`), `15-eventos-de-dominio.md` §3 y §4, `18-trazabilidad-reglas.md` (RD-21) y `20-decisiones-y-supuestos.md` (D-A6-04: la política de comunicación es del Área 6).

Restricciones:
- Los plazos se abren y se cumplen solo por eventos de otras áreas; Comunicaciones no lee sus bases de datos.
- Tres eventos no existen todavía en las HU de otras áreas: `PostulacionIniciada` (Área 1), `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` (Área 5).

## Goals / Non-Goals

**Goals:**
- Agregados `Plazo` y `PoliticaDeComunicacion` con sus invariantes, probados sin base de datos.
- Manejadores de eventos que abren, cumplen y anulan plazos.
- Proceso diario idempotente que envía los recordatorios del día por los canales de la HU-62.
- Endpoint para que el Coordinador o la Dirección cambien la antelación del programa.

**Non-Goals:**
- Recordatorios al comité (HU-64): se reutiliza el mismo agregado con el tipo `RevisionDelComite`, pero sus reglas van en esa HU.
- Alertas posteriores al vencimiento (HU-53, HU-36, HU-46).
- Pantallas de Next.js.

## Decisions

### 1. `PoliticaDeComunicacion` por programa
- `AntelacionesDeRecordatorio` (días; por defecto 7 y 2), positivas, sin repetidos, ordenadas de mayor a menor, máximo 5.
- `CambiarAntelaciones(lista, ahora)` guarda la lista nueva con `VigenteDesde = día siguiente` (FA-2). El proceso diario usa la versión vigente en la fecha que procesa.
- Si el programa no tiene política, se crea con los valores por defecto.

### 2. `Plazo`
- Fábrica `Abrir(tipo, responsable, referencia, programa, fechaLimite, ahora)`: si ya hay un plazo Pendiente con la misma referencia y tipo, actualiza la fecha.
- `Cumplir(motivo)`, `Anular(motivo)`, `DebeRecordarse(hoy, antelaciones)` y `RegistrarRecordatorio(antelacion)`.
- `RecordatoriosEnviados` evita duplicados (I-P2, FA-4). `CreadoEn` sirve para descartar antelaciones que ya pasaron al crear el plazo (I-P3, FA-3).
- El plazo de reporte académico se cumple con `ReporteAcademicoRecibido` o con `ReporteAcademicoCertificadoPorUniversidad` (I-P5, CA-63.5).

**Patrones:** Aggregate, Factory Method, Specification (`DebeRecordarse`).

### 3. Proceso diario (Hangfire)
- Trabajo recurrente `EnviarRecordatoriosDelDia` a la hora configurada (zona horaria de la Fundación).
- Por cada plazo Pendiente, `ProgramadorDeRecordatorios` pide a la política la antelación del día; si corresponde, crea la notificación de recordatorio (reutiliza `Notificacion` de la HU-62 con tipo `Recordatorio`) y registra la antelación en el plazo en la misma transacción.
- La clave de idempotencia de la notificación es `(PlazoId, Antelacion)`: si el proceso se reanuda, no se duplica (FA-4).
- Una falla de envío la maneja la HU-62 (reintentos); el plazo no cambia (RD-20).

### 4. Contenido
Plantilla por tipo de plazo con `{queVence}`, `{fechaLimite}`, `{tiempoRestante}` y `{enlace}`. La hora límite se muestra en la zona horaria de la Fundación.

### 5. API
`PUT /programas/{programaId}/politica-de-comunicacion/antelaciones`, autorizado para el Coordinador responsable del programa o la Dirección (Área 7). Respuesta 400 si la lista es inválida.

### 6. Persistencia y bitácora
EF Core en la base `ascenso_comunicaciones`: tablas `plazo`, `plazo_recordatorio` (índice único plazo + antelación) y `politica_de_comunicacion`. `RecordatorioEnviado` se escribe en la bitácora local como registro técnico. Migración `Hu63Recordatorios`.

## Risks / Trade-offs

- [Eventos de apertura que faltan en las Áreas 1 y 5] → Mitigación: alternativas de `15-eventos-de-dominio.md` §4 (consultar al área o derivar la fecha de la configuración del programa) mientras se acuerdan.
- [Diferencias de zona horaria] → Mitigación: todas las fechas límite se comparan en la zona horaria de la Fundación.
- [Un proceso diario largo] → Mitigación: procesa por lotes y es idempotente.

## Open Questions

- Hora del día en que corre el proceso diario (propuesta: 07:00, hora de la Fundación).
- Fecha límite del reporte académico y de la ventana de renovación mientras el Área 5 no publique sus eventos de apertura.
