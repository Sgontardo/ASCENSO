# ASCENSO · Área 2 · Evaluación y Comité · Documentación DDD

> **Stack de referencia:** .NET Core + PostgreSQL + ORM (EF Core), microservicio propio, eventos publicados después de guardar.

Esta carpeta contiene el **modelo de dominio** de la capability `evaluacion`. El `spec.md` dice *qué* debe cumplir el sistema (Requirements y Scenarios); estos documentos dicen *con qué piezas del dominio* se cumple y *dónde vive cada regla*. Al implementar, cada `Requirement` del `spec.md` debe poder rastrearse a un método de un agregado, un servicio de dominio o un manejador de aplicación (ver [14-casos-de-uso.md](14-casos-de-uso.md)).

**Regla de oro:** *el código debe hablar como habla el negocio.* Los nombres de estos documentos son los nombres de las clases, métodos, eventos y tablas.

Fuentes: PRD de ASCENSO (RF-06 a RF-10), historias de usuario v2 del Área 2 (HU-14 a HU-25, reglas RN/RD), Clase 08 (DDD) y Clase 09 (Arquitectura).

## Contenido

```text
docs/ddd/area-2/
├── README.md                                    ← este archivo
├── 01-alcance-y-subdominios.md                  ← qué cubre (HU-14 a HU-25 ↔ RF), core/soporte/genérico
├── 02-lenguaje-ubicuo.md                        ← glosario negocio → clase → tabla + palabras prohibidas
├── 03-bounded-context-y-context-map.md          ← la "Postulación" en cada contexto, relaciones con A1, A3, A6, A7
├── 04-event-storming.md                         ← eventos por agregado y dudas resueltas
├── 05-agregados-resumen.md                      ← los 5 agregados, invariantes y por qué cada límite
├── 06-agregado-comite-evaluador.md              ← ComiteEvaluador, MiembroDelComite, jefatura
├── 07-agregado-ciclo-de-evaluacion.md           ← CicloDeEvaluacion, Rubrica, PeriodoDeRevision
├── 08-agregado-evaluacion.md                    ← Evaluacion, declaración de conflicto, envío, transiciones
├── 09-agregado-ranking.md                       ← Ranking, PosicionEnRanking, CasoLimite
├── 10-agregado-lista-de-espera.md               ← ListaDeEspera, propuesta y cierre
├── 11-value-objects.md                          ← Peso, Puntaje, Discrepancia, Dinero, Ids tipados…
├── 12-servicios-fabricas-y-repositorios.md      ← servicios de dominio, fábricas, repositorios, puertos de salida
├── 13-eventos-de-dominio.md                     ← eventos publicados y consumidos
├── 14-casos-de-uso.md                           ← HU → comando/consulta → agregado · ejemplos de handlers
├── 15-consistencia-y-concurrencia.md            ← concurrencia optimista e idempotencia
├── 16-trazabilidad-reglas.md                    ← RN/RD → dónde se protegen · CA → prueba unitaria
├── 17-arquitectura-hexagonal-y-antipatrones.md  ← estructura .NET, test de arquitectura, anti-patrones
└── 18-decisiones-y-supuestos.md                 ← supuestos heredados y decisiones nuevas a confirmar
```

## Qué leer según la tarea

| Si vas a implementar… | Lee |
|---|---|
| Cualquier HU del área | [02](02-lenguaje-ubicuo.md) (nombres) + [14](14-casos-de-uso.md) (qué agregado y método) |
| HU-14 Comité | [06](06-agregado-comite-evaluador.md) |
| HU-15 Rúbrica · HU-19 Cierre de revisión | [07](07-agregado-ciclo-de-evaluacion.md) |
| HU-16 Asignación | [07](07-agregado-ciclo-de-evaluacion.md), [08](08-agregado-evaluacion.md), [12](12-servicios-fabricas-y-repositorios.md) (`ServicioDeAsignacion`) |
| HU-17 Conflicto · HU-18 Evaluación | [08](08-agregado-evaluacion.md) |
| HU-20 a HU-23 Ranking, discrepancias, casos límite | [09](09-agregado-ranking.md), [12](12-servicios-fabricas-y-repositorios.md) (consolidación y línea de corte) |
| HU-24 / HU-25 Lista de espera | [10](10-agregado-lista-de-espera.md) |
| Value Objects, eventos, persistencia | [11](11-value-objects.md), [13](13-eventos-de-dominio.md), [15](15-consistencia-y-concurrencia.md) |
| Pruebas (TDD) | [16](16-trazabilidad-reglas.md) (un test por CA) + [17](17-arquitectura-hexagonal-y-antipatrones.md) |

## Cómo usarlo con OpenSpec

El change del Área 2 **todavía no existe** en `openspec/changes/`. Cuando se cree (`/opsx:propose`, por ejemplo `area-2-evaluacion`), su `design.md` y su `tasks.md` deben referenciar estos archivos para que la IA los lea durante `/opsx:apply`.

## Resumen del modelo

| Agregado | Tipo | HU | RF |
|---|---|---|---|
| `ComiteEvaluador` | Soporte | HU-14 | RF-06 |
| `CicloDeEvaluacion` (rúbrica + periodo de revisión) | Core | HU-15, HU-16, HU-19 | RF-06, RF-07, RF-08 |
| `Evaluacion` | Core | HU-16, HU-17, HU-18, HU-22 | RF-06, RF-08, RF-09 |
| `Ranking` | Core | HU-20, HU-21, HU-22, HU-23 | RF-09, RF-10 |
| `ListaDeEspera` | Core | HU-24, HU-25 | RF-10 |

## Qué revisar antes de entregar

Los supuestos y decisiones de [18-decisiones-y-supuestos.md](18-decisiones-y-supuestos.md), en especial el contrato del monto estimado con el Área 3 (decisión 11) y `Dinero` como Shared Kernel (decisión 14).
