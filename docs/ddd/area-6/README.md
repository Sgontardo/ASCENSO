# ASCENSO · Área 6 · Comunicaciones, Reportería y Cumplimiento · Documentación DDD

> **Stack de referencia:** .NET Core + PostgreSQL + ORM (EF Core). Tres microservicios para las Áreas 6 y 7: Comunicaciones, Reportería y Cumplimiento, y Administración (D-A6-10). La bitácora se escribe **en la misma transacción** que cada decisión, en la base de cada servicio, y Auditoría la consolida (D-A6-02); los eventos de integración se publican después de guardar (outbox). Ver [17](17-consistencia-y-concurrencia.md) y la decisión D-A6-02 de [20](20-decisiones-y-supuestos.md).

Esta carpeta contiene el **modelo de dominio** del Área 6, que cubre las capabilities `notificaciones`, `recordatorios`, `consultas`, `consentimiento-de-presentacion`, `reporte-de-impacto`, `reporte-institucional`, `bitacora-de-auditoria` y `exportacion-para-auditoria`. El `spec.md` de cada capability dice *qué* debe cumplir el sistema (Requirements y Scenarios). Estos documentos dicen *con qué piezas del dominio* se cumple y *dónde vive cada regla*. Cada `Requirement` debe poder rastrearse a un método de un agregado, un servicio de dominio o un manejador de aplicación (ver [16-casos-de-uso.md](16-casos-de-uso.md)).

**Regla de oro:** *el código debe hablar como habla el negocio.* Los nombres de estos documentos son los nombres de las clases, métodos, eventos y tablas.

Fuentes: PRD de ASCENSO (RF-29 a RF-36), historias de usuario del Área 6 (HU-62 a HU-72, reglas RN/RD), Clase 08 (DDD) y Clase 09 (Arquitectura).

## Contenido

```text
docs/ddd/area-6/
├── README.md                                       ← este archivo
├── 01-alcance-y-subdominios.md                     ← qué cubre (HU ↔ RF), core/soporte/genérico, actores
├── 02-lenguaje-ubicuo.md                           ← glosario por contexto + palabras prohibidas
├── 03-bounded-context-y-context-map.md             ← 3 contextos, context map, relaciones con Áreas 1–5 y 7
├── 04-event-storming.md                            ← comandos, eventos, políticas y dudas resueltas
├── 05-agregados-resumen.md                         ← los agregados, invariantes y por qué cada límite
├── 06-agregado-notificacion.md                     ← Notificacion, Entrega, PlantillaDeNotificacion
├── 07-agregado-plazo-y-politica-de-comunicacion.md ← Plazo, PoliticaDeComunicacion (recordatorios)
├── 08-agregado-consulta.md                         ← Consulta, Mensaje
├── 09-agregado-consentimiento-de-presentacion.md   ← ConsentimientoDePresentacion
├── 10-agregado-reporte-de-impacto.md               ← ReporteDeImpacto, programación, exportación, proyecciones
├── 11-agregado-registro-de-bitacora.md             ← RegistroDeBitacora (consolidada), consulta de la bitácora
├── 12-agregado-exportacion-para-auditoria.md       ← ExportacionParaAuditoria
├── 13-value-objects.md                             ← Destinatario, AccionEsperada, Antelacion, Actor, Sello…
├── 14-servicios-fabricas-y-repositorios.md         ← servicios de dominio, fábricas, repositorios, puertos de salida
├── 15-eventos-de-dominio.md                        ← eventos publicados, consumidos y faltantes en otras áreas
├── 16-casos-de-uso.md                              ← RF → HU → comando → agregado → capability → requisitos
├── 17-consistencia-y-concurrencia.md               ← idempotencia, candado de la bitácora, outbox
├── 18-trazabilidad-reglas.md                       ← RN/RD → dónde se protegen · datos sensibles
├── 19-arquitectura-hexagonal-y-antipatrones.md     ← estructura .NET, puertos y adaptadores, anti-patrones, pruebas
└── 20-decisiones-y-supuestos.md                    ← decisiones D-A6, inconsistencias, contratos con otras áreas
```

## Qué leer según la tarea

| Si vas a implementar… | Lee |
|---|---|
| Cualquier HU del área | [02](02-lenguaje-ubicuo.md) (nombres) + [16](16-casos-de-uso.md) (qué agregado y método) |
| HU-62 Notificaciones · HU-64 Aviso al comité | [06](06-agregado-notificacion.md), [15](15-eventos-de-dominio.md) §3 (catálogo de eventos) |
| HU-63 Recordatorios · HU-64 Recordatorios al comité | [07](07-agregado-plazo-y-politica-de-comunicacion.md) |
| HU-65 / HU-66 Consultas | [08](08-agregado-consulta.md) |
| HU-67 Consentimiento | [09](09-agregado-consentimiento-de-presentacion.md) |
| HU-68 Reporte de impacto · HU-69 Consolidado institucional | [10](10-agregado-reporte-de-impacto.md) |
| HU-70 / HU-71 Bitácora | [11](11-agregado-registro-de-bitacora.md), [17](17-consistencia-y-concurrencia.md) |
| HU-72 Exportación para auditoría | [12](12-agregado-exportacion-para-auditoria.md) |
| Value Objects, eventos, persistencia | [13](13-value-objects.md), [15](15-eventos-de-dominio.md), [17](17-consistencia-y-concurrencia.md) |
| Pruebas (TDD) | [18](18-trazabilidad-reglas.md) + [19](19-arquitectura-hexagonal-y-antipatrones.md) |

## Cómo usarlo con OpenSpec

Las capabilities del Área 6 se especifican en un change de OpenSpec por historia de usuario (HU-62 a HU-72), en `openspec/changes/huNN-...`. El código está en `src/Comunicaciones` (HU-62 a HU-66) y `src/Reporteria` (HU-67 a HU-72). El `design.md` y el `tasks.md` de cada change deben referenciar estos archivos para que la IA los lea durante `/opsx:apply`. El modelo del Área 7 (Identidad y Acceso, Calendario Académico, panel de indicadores) está en [`docs/ddd/area-7/`](../area-7/README.md).

## Resumen del modelo

| Bounded context | Agregados principales | HU | RF |
|---|---|---|---|
| Comunicaciones | `Notificacion`, `PlantillaDeNotificacion`, `Plazo`, `PoliticaDeComunicacion`, `Consulta` | HU-62 a HU-66 | RF-29 a RF-32 |
| Reportería e Indicadores | `ConsentimientoDePresentacion`, `ReporteDeImpacto`, `ProgramacionDeReporteDeImpacto`, `ExportacionDeReporte` + proyecciones | HU-67, HU-68, HU-69 | RF-33, RF-34 |
| Auditoría y Cumplimiento | `RegistroDeBitacora` (consolidada), `ExportacionParaAuditoria` | HU-70, HU-71, HU-72 | RF-35, RF-36 |

## Qué revisar antes de entregar

Las decisiones y pendientes de [20-decisiones-y-supuestos.md](20-decisiones-y-supuestos.md), en especial:

- Los tres eventos que las Áreas 1 y 5 aún no publican y que los recordatorios necesitan (`PostulacionIniciada`, `PeriodoDeReporteAbierto`, `VentanaDeRenovacionAbierta`).
- Que las demás áreas publiquen `RegistroDeBitacora` (D-A6-02).
- El despliegue en tres microservicios de [19](19-arquitectura-hexagonal-y-antipatrones.md) (D-A6-10).
