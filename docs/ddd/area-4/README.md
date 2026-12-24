# ASCENSO · Área 4 · Desembolsos y Pagos · Documentación DDD

[Diagramas de contexto, agregados, estados y OTP](diagramas.md)

> **Stack de referencia:** .NET Core + PostgreSQL + ORM (EF Core). Cada área es un microservicio propio: la comunicación entre áreas es solo por eventos asíncronos publicados después de guardar (outbox) y por consultas de lectura; no hay transacciones entre áreas (ver [12](12-consistencia-y-concurrencia.md) y la decisión 5 de [15](15-decisiones-y-supuestos.md)).

Esta carpeta contiene el **modelo de dominio** de la capability `desembolsos`. El `spec.md` dice *qué* debe cumplir el sistema; estos documentos dicen *con qué piezas del dominio* se cumple y *dónde vive cada regla*. Cada `Requirement` del `spec.md` debe poder rastrearse a un método de un agregado, un servicio de dominio o un manejador de aplicación (ver [11-casos-de-uso.md](11-casos-de-uso.md)).

**Regla de oro:** *el código debe hablar como habla el negocio.* Los nombres de estos documentos son los nombres de las clases, métodos, eventos y tablas.

Fuentes: PRD de ASCENSO (RF-19 a RF-23), historias de usuario del Área 4 (HU-40 a HU-50, más el lado financiero de HU-45, HU-47 y HU-48), reglas RN/RD, Clase 08 (DDD) y Clase 09 (Arquitectura).

## Contenido

```text
docs/ddd/area-4/
├── README.md                                    ← este archivo
├── 01-alcance-y-subdominios.md                  ← qué cubre (HU ↔ RF), core/soporte/genérico
├── 02-lenguaje-ubicuo.md                        ← glosario negocio → clase → tabla + palabras prohibidas
├── 03-bounded-context-y-context-map.md          ← la "Beca" en cada contexto, relaciones con Áreas 3 y 5
├── 04-event-storming.md                         ← comandos, eventos, políticas y dudas resueltas
├── 05-agregados-resumen.md                      ← los 3 agregados, invariantes y por qué cada límite
├── 06-agregado-calendario-de-desembolsos.md     ← CalendarioDeDesembolsos, Desembolso, transiciones
├── 07-agregado-datos-de-pago.md                 ← DatosDePagoDelBecario, historial, OTP
├── 08-value-objects.md                          ← Dinero, Destinatario, ComprobanteOtp, Ids tipados…
├── 09-servicios-fabricas-y-repositorios.md      ← servicios de dominio, fábricas, repositorios, puertos de salida
├── 10-eventos-de-dominio.md                     ← eventos publicados y consumidos
├── 11-casos-de-uso.md                           ← HU → comando/consulta → agregado · ejemplo de handler
├── 12-consistencia-y-concurrencia.md            ← concurrencia optimista, outbox, idempotencia, consistencia eventual entre áreas
├── 13-trazabilidad-reglas.md                    ← RN/RD → dónde se protegen · invariante → CA que la prueba
├── 14-arquitectura-hexagonal-y-antipatrones.md  ← estructura .NET, test de arquitectura, anti-patrones
└── 15-decisiones-y-supuestos.md                 ← supuestos heredados y decisiones nuevas a confirmar
```

## Qué leer según la tarea

| Si vas a implementar… | Lee |
|---|---|
| Cualquier HU del área | [02](02-lenguaje-ubicuo.md) (nombres) + [11](11-casos-de-uso.md) (qué agregado y método) |
| HU-40 / HU-41 Datos de pago | [07](07-agregado-datos-de-pago.md) |
| HU-42 Programar calendario | [06](06-agregado-calendario-de-desembolsos.md), [09](09-servicios-fabricas-y-repositorios.md) (`PlanificadorDeCalendario`) |
| HU-43 Confirmar pago (OTP) | [06](06-agregado-calendario-de-desembolsos.md), [12](12-consistencia-y-concurrencia.md) |
| HU-44 Fallido, devuelto, reprogramar | [06](06-agregado-calendario-de-desembolsos.md) |
| Efecto de suspender, reactivar y revocar sobre los pagos | [06](06-agregado-calendario-de-desembolsos.md) (sección "Efecto de la beca"), [10](10-eventos-de-dominio.md) |
| HU-46 Alertas de revisión de suspensión | [05](05-agregados-resumen.md), [10](10-eventos-de-dominio.md), [11](11-casos-de-uso.md) |
| HU-49 / HU-50 Consultas y reporte | [11](11-casos-de-uso.md) |
| Value Objects, eventos, persistencia | [08](08-value-objects.md), [10](10-eventos-de-dominio.md), [12](12-consistencia-y-concurrencia.md) |
| Pruebas (TDD) | [13](13-trazabilidad-reglas.md) + [14](14-arquitectura-hexagonal-y-antipatrones.md) |

## Cómo usarlo con OpenSpec

Cuando se cree el change del Área 4 (por ejemplo `area-4-desembolsos`), su `design.md` y su `tasks.md` deben referenciar estos archivos para que la IA los lea durante `/opsx:apply`.

## Resumen del modelo

| Agregado | Tipo | HU | RF |
|---|---|---|---|
| `CalendarioDeDesembolsos` (con `Desembolso`) | Soporte | HU-42, HU-43, HU-44; lado financiero de HU-45, HU-47, HU-48 | RF-19, RF-20, RF-21, RF-22 |
| `DatosDePagoDelBecario` | Soporte | HU-40, HU-41 | RF-19, RF-20 |
| `RevisionDeSuspension` | Soporte | HU-46 | RF-21 |
| Consultas (sin agregado) | Soporte | HU-49, HU-50 | RF-19, RF-20, RF-23 |

## Qué revisar antes de entregar

Los supuestos y decisiones de [15-decisiones-y-supuestos.md](15-decisiones-y-supuestos.md), en especial la decisión 5 (consistencia eventual entre áreas), la 2 (devolución parcial), la 3 (`Detenido` y el tope) y la 10 (eventos de presupuesto con el Área 3).
