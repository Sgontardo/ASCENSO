# ASCENSO · Área 7 · Administración General · Documentación DDD

> **Stack de referencia:** .NET Core + PostgreSQL + ORM (EF Core), Keycloak (OIDC/JWT) detrás de una capa anticorrupción. Identidad y Acceso y Calendario viven en el microservicio Administración; el panel, en Reportería y Cumplimiento (D-A7-09). La autorización se decide en el servidor en cada operación; los eventos de integración se publican después de guardar (outbox). Ver [16](16-consistencia-y-concurrencia.md) y la decisión D-A7-06 de [19](19-decisiones-y-supuestos.md).

Esta carpeta contiene el **modelo de dominio** del Área 7, que cubre las capabilities `cuentas-y-autenticacion`, `usuarios-internos`, `tipos-de-usuario`, `control-de-acceso`, `conflictos-de-interes`, `calendario-academico` y `panel-de-indicadores`. El `spec.md` de cada capability dice *qué* debe cumplir el sistema (Requirements y Scenarios). Estos documentos dicen *con qué piezas del dominio* se cumple y *dónde vive cada regla*. Cada `Requirement` debe poder rastrearse a un método de un agregado, un servicio de dominio o un manejador de aplicación (ver [15-casos-de-uso.md](15-casos-de-uso.md)).

**Regla de oro:** *el código debe hablar como habla el negocio.* Los nombres de estos documentos son los nombres de las clases, métodos, eventos y tablas.

Fuentes: PRD de ASCENSO (RF-37 a RF-40 y la restricción técnica de verificación en dos pasos), historias de usuario del Área 7 (HU-73 a HU-80, reglas RN/RD), Clase 08 (DDD) y Clase 09 (Arquitectura).

## Contenido

```text
docs/ddd/area-7/
├── README.md                                       ← este archivo
├── 01-alcance-y-subdominios.md                     ← qué cubre (HU ↔ RF), core/soporte/genérico, actores
├── 02-lenguaje-ubicuo.md                           ← glosario por contexto + palabras prohibidas
├── 03-bounded-context-y-context-map.md             ← 2 contextos + panel, context map, relaciones con Áreas 1–6
├── 04-event-storming.md                            ← comandos, eventos, políticas y dudas resueltas
├── 05-agregados-resumen.md                         ← los agregados, invariantes y por qué cada límite
├── 06-agregado-usuario.md                          ← Usuario, estados de la cuenta, 2FA
├── 07-agregado-tipo-de-usuario.md                  ← TipoDeUsuario, lista fija de permisos, CatalogoDeIncompatibilidades
├── 08-agregado-conflicto-de-interes.md             ← ConflictoDeInteres, ResponsableAlterno
├── 09-servicio-de-autorizacion.md                  ← ServicioDeAutorizacion (control de acceso en cada operación)
├── 10-agregado-calendario-academico.md             ← CalendarioAcademico, PeriodoAcademico
├── 11-modelo-de-lectura-panel-de-indicadores.md    ← ProyeccionDeIndicadores (HU-80)
├── 12-value-objects.md                             ← Correo, Alcance, Permiso, CodigoDePeriodo, RangoDeFechas…
├── 13-servicios-fabricas-y-repositorios.md         ← servicios de dominio, fábricas, repositorios, puertos de salida
├── 14-eventos-de-dominio.md                        ← eventos publicados y consumidos
├── 15-casos-de-uso.md                              ← RF → HU → comando → agregado → capability → requisitos
├── 16-consistencia-y-concurrencia.md               ← permisos frescos, concurrencia optimista, outbox
├── 17-trazabilidad-reglas.md                       ← RN/RD → dónde se protegen
├── 18-arquitectura-hexagonal-y-antipatrones.md     ← estructura .NET, ACL con Keycloak, anti-patrones, pruebas
└── 19-decisiones-y-supuestos.md                    ← decisiones D-A7, inconsistencias, contratos con otras áreas
```

## Qué leer según la tarea

| Si vas a implementar… | Lee |
|---|---|
| Cualquier HU del área | [02](02-lenguaje-ubicuo.md) (nombres) + [15](15-casos-de-uso.md) (qué agregado y método) |
| HU-73 Cuentas · HU-74 Verificación en dos pasos · HU-75 Usuarios internos | [06](06-agregado-usuario.md) |
| HU-76 Tipos de usuario y permisos | [07](07-agregado-tipo-de-usuario.md) |
| HU-77 Control de acceso (lo usan todas las áreas) | [09](09-servicio-de-autorizacion.md) |
| HU-78 Calendario académico | [10](10-agregado-calendario-academico.md) |
| HU-79 Conflictos de interés (y HU-17 del Área 2) | [08](08-agregado-conflicto-de-interes.md) |
| HU-80 Panel de indicadores | [11](11-modelo-de-lectura-panel-de-indicadores.md) |
| Value Objects, eventos, persistencia | [12](12-value-objects.md), [14](14-eventos-de-dominio.md), [16](16-consistencia-y-concurrencia.md) |
| Pruebas (TDD) | [17](17-trazabilidad-reglas.md) + [18](18-arquitectura-hexagonal-y-antipatrones.md) |

## Cómo usarlo con OpenSpec

Las capabilities del Área 7 se especifican en un change de OpenSpec por historia de usuario (HU-73 a HU-80), en `openspec/changes/huNN-...`. El código está en `src/Administracion` (HU-73 a HU-79) y `src/Reporteria` (HU-80). El `design.md` y el `tasks.md` de cada change deben referenciar estos archivos para que la IA los lea durante `/opsx:apply`. El modelo del Área 6 (Comunicaciones, Reportería, Auditoría) está en [`docs/ddd/area-6/`](../area-6/README.md).

## Resumen del modelo

| Bounded context | Agregados / elementos principales | HU | RF |
|---|---|---|---|
| Identidad y Acceso | `Usuario`, `TipoDeUsuario`, `CatalogoDeIncompatibilidades`, `ConflictoDeInteres`, `ResponsableAlterno` + `ServicioDeAutorizacion` | HU-73 a HU-77, HU-79 | RF-37, RF-39, 2FA |
| Calendario Académico | `CalendarioAcademico` (con `PeriodoAcademico`) | HU-78 | RF-38 |
| Panel de indicadores (modelo de lectura, implementado en Reportería del Área 6) | `ProyeccionDeIndicadores` | HU-80 | RF-40 |

## Qué revisar antes de entregar

Las decisiones marcadas **⚠️ Validar** en [19-decisiones-y-supuestos.md](19-decisiones-y-supuestos.md):

- **D-A7-03:** un solo registro de conflictos de interés compartido con el Área 2 (HU-17).
- **D-A7-04:** se quitó "registrar + confirmar desembolsos" de las incompatibilidades porque el Administrador financiero base hace ambas cosas.
- **D-A7-08:** la lista de permisos de las Áreas 1–5 es una propuesta.
- Dónde vive el OTP de operaciones sensibles del Área 4.
