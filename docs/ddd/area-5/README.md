# ASCENSO · Área 5 · Seguimiento Académico y Renovación · Documentación DDD

> **Stack de referencia:** .NET Core + PostgreSQL + ORM (EF Core). Cada área es un microservicio propio: la comunicación entre áreas es solo por eventos asíncronos publicados después de guardar (outbox) y por consultas de lectura; no hay transacciones entre áreas (ver [12](12-consistencia-y-concurrencia.md) y la decisión 5 de [15](15-decisiones-y-supuestos.md)).

Esta carpeta contiene el **modelo de dominio** de la capability `seguimiento`. El `spec.md` dice *qué* debe cumplir el sistema; estos documentos dicen *con qué piezas del dominio* se cumple y *dónde vive cada regla*. Cada `Requirement` del `spec.md` debe poder rastrearse a un método de un agregado, un servicio de dominio o un manejador de aplicación (ver [11-casos-de-uso.md](11-casos-de-uso.md)).

**Regla de oro:** *el código debe hablar como habla el negocio.* Los nombres de estos documentos son los nombres de las clases, métodos, eventos y tablas.

Fuentes: PRD de ASCENSO (RF-24 a RF-28, y efectos sobre `Beca` en RF-21/RF-22), historias de usuario del Área 5 (HU-51 a HU-61; el lado de `Beca` de HU-45 a HU-48 se implementa en el Área 4), reglas RN/RD, Clase 08 (DDD) y Clase 09 (Arquitectura).

## Contenido

```text
docs/ddd/area-5/
├── README.md                                    ← este archivo
├── 01-alcance-y-subdominios.md                  ← qué cubre (HU ↔ RF), core/soporte/genérico
├── 02-lenguaje-ubicuo.md                        ← glosario negocio → clase → tabla + palabras prohibidas
├── 03-bounded-context-y-context-map.md          ← la "Beca" en cada contexto, relaciones con Áreas 3 y 4, ACL universidades
├── 04-event-storming.md                         ← comandos, eventos, políticas y dudas resueltas
├── 05-agregados-resumen.md                      ← los 2 agregados, invariantes y por qué cada límite
├── 06-agregado-beca.md                          ← Beca, Suspensión, Renovación, SolicitudDePausa, transiciones
├── 07-agregado-seguimiento-academico.md         ← SeguimientoAcademico, ReporteAcademico, EvaluacionPermanencia, consecuencias
├── 08-value-objects.md                          ← Promedio, Consecuencia, CondicionDePermanencia…
├── 09-servicios-fabricas-y-repositorios.md      ← servicios de dominio, fábricas, repositorios, puertos de salida (ACL)
├── 10-eventos-de-dominio.md                     ← eventos publicados y consumidos
├── 11-casos-de-uso.md                           ← HU → comando/consulta → agregado · procesos programados · ejemplo de handler
├── 12-consistencia-y-concurrencia.md            ← bloqueo de la propia beca, concurrencia optimista, procesos idempotentes, consistencia eventual entre áreas
├── 13-trazabilidad-reglas.md                    ← RN/RD → dónde se protegen · invariante → CA que la prueba
├── 14-arquitectura-hexagonal-y-antipatrones.md  ← estructura .NET, test de arquitectura, anti-patrones
└── 15-decisiones-y-supuestos.md                 ← supuestos heredados y decisiones nuevas a confirmar
```

## Qué leer según la tarea

| Si vas a implementar… | Lee |
|---|---|
| Cualquier HU del área | [02](02-lenguaje-ubicuo.md) (nombres) + [11](11-casos-de-uso.md) (qué agregado y método) |
| Otorgamiento y activación de la beca desde eventos del Área 3 | [06](06-agregado-beca.md), [10](10-eventos-de-dominio.md) |
| HU-51 / HU-52 / HU-53 Reportes académicos | [07](07-agregado-seguimiento-academico.md), [09](09-servicios-fabricas-y-repositorios.md) (ACL de universidades) |
| HU-54 / HU-55 Permanencia y consecuencias (incluye `Suspender`/`Revocar`) | [07](07-agregado-seguimiento-academico.md), [06](06-agregado-beca.md), [09](09-servicios-fabricas-y-repositorios.md) (`EvaluadorDePermanencia`) |
| HU-56 / HU-57 / HU-58 Renovación y conclusión | [06](06-agregado-beca.md), [09](09-servicios-fabricas-y-repositorios.md) (`PoliticaDeRenovacion`) |
| HU-59 / HU-60 Pausa | [06](06-agregado-beca.md) |
| HU-61 Línea de tiempo | [11](11-casos-de-uso.md) |
| Value Objects, eventos, persistencia | [08](08-value-objects.md), [10](10-eventos-de-dominio.md), [12](12-consistencia-y-concurrencia.md) |
| Pruebas (TDD) | [13](13-trazabilidad-reglas.md) + [14](14-arquitectura-hexagonal-y-antipatrones.md) |

## Cómo usarlo con OpenSpec

El Área 5 se especifica en **11 changes** (`hu51` a `hu61`), tomando `hu51` como change base. El `design.md` y el `tasks.md` de cada change deben referenciar estos archivos para que la IA los lea durante `/opsx:apply`.

## Resumen del modelo

| Agregado | Tipo | HU | RF |
|---|---|---|---|
| `Beca` (con `Suspensión`, `Renovación`, `SolicitudDePausa`) | Core | HU-55 (`Suspender`/`Revocar` vía consecuencia), HU-56 a HU-60 y otorgamiento/activación (eventos). *(Lado de `Beca` de HU-45 a HU-48: fuera de esta área, Área 4)* | RF-25, RF-26, RF-27 (modelo compartido con RF-21, RF-22) |
| `SeguimientoAcademico` (con `ReporteAcademico`, `EvaluacionPermanencia`, `ConsecuenciaPropuesta`) | Core | HU-51 a HU-55 | RF-24, RF-25 |
| Consulta (sin agregado) | Core | HU-61 | RF-28 |

## Qué revisar antes de entregar

Los supuestos y decisiones de [15-decisiones-y-supuestos.md](15-decisiones-y-supuestos.md), en especial la decisión 5 (consistencia eventual entre áreas), la 3 (configuración del programa) y la 4 (eventos de presupuesto).