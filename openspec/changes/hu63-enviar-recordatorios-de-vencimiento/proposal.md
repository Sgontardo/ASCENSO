# Proposal: HU-63 Enviar recordatorios antes de un vencimiento

## Why

Las notificaciones de la HU-62 avisan cuando algo ya pasó, pero no evitan que un postulante o becario deje vencer una tarea: subsanar un documento, responder una oferta, cargar el compromiso, entregar el reporte académico o pedir la renovación. RF-30 pide recordar esos plazos **antes** de que venzan, con la antelación que configure cada programa, y sin molestar a quien ya cumplió (RD-21). Las alertas posteriores al vencimiento siguen en sus propias HU (HU-53, HU-36, HU-46).

## What Changes

- Un proceso programado diario busca los plazos pendientes que vencen exactamente dentro de alguno de los días de antelación del programa (por defecto 7 y 2 días antes) y envía un recordatorio por cada uno.
- Plazos cubiertos: cierre del ciclo con postulación en preparación, fecha límite de subsanación, respuesta a la oferta, entrega del compromiso, entrega del reporte académico y cierre de la ventana de renovación. Cada plazo se omite si la tarea ya se cumplió (RD-21, FA-1).
- El reporte académico se da por cumplido tanto con el reporte del becario como con el que envía la universidad (CA-63.5).
- El recordatorio dice qué vence, la fecha y hora límite, el tiempo restante y el enlace para cumplirlo, y sale por los mismos canales que las notificaciones de la HU-62 (CA-63.4).
- El Coordinador responsable del programa (o la Dirección) cambia los días de antelación del programa; el cambio aplica desde el día siguiente (FA-2, CA-63.3).
- Si el plazo se creó con menos tiempo que la antelación más larga, solo se envían los recordatorios que todavía caen en el futuro (FA-3).
- Si el proceso diario se interrumpe, al reanudarse no repite los recordatorios ya enviados (FA-4).
- Cada envío queda registrado como `RecordatorioEnviado`.

## Capabilities

### New Capabilities

- `recordatorios`: recordatorios previos al vencimiento de los plazos de postulantes, becarios y miembros del comité (Área 6, BC Comunicaciones). Esta HU agrega los recordatorios de postulantes y becarios; la HU-64 agregará los del comité a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-30 (recordatorios antes del vencimiento).
  - HU-63: CA-63.1 a CA-63.5 y FA-1 a FA-4.
  - Reglas RN-14 (plazos con fecha límite), RD-21 (sin recordatorio de tareas cumplidas) y RD-20 (una falla de envío no revierte nada).
  - Invariantes I-P1, I-P2, I-P3 e I-P5 del agregado `Plazo`; invariantes de `PoliticaDeComunicacion`.
  - Bitácora: `RecordatorioEnviado`.
- **Microservicios:**
  - `Ascenso.Comunicaciones` (**modificado**; lo crea la HU-62). Cambios en el dominio:
    - Agregados `Plazo` y `PoliticaDeComunicacion`.
    - Servicio de dominio `ProgramadorDeRecordatorios`.
    - Reutiliza los canales y el envío en segundo plano de la HU-62.
  - Áreas 1, 3 y 5: publican los eventos que abren, cumplen y anulan cada plazo, con su fecha límite. Faltan `PostulacionIniciada` (Área 1), `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` (Área 5); hay que acordarlos (ver `docs/ddd/area-6/15-eventos-de-dominio.md` §4).
  - Programas y Fondos (Área 3): la HU-27 configura el programa; la política de comunicación es del Área 6 (D-A6-04).
- **Documentación de referencia:** `docs/ddd/area-6/07-agregado-plazo-y-politica-de-comunicacion.md`, `14-servicios-fabricas-y-repositorios.md`, `15-eventos-de-dominio.md`, `16-casos-de-uso.md`, `18-trazabilidad-reglas.md` y `20-decisiones-y-supuestos.md`.
