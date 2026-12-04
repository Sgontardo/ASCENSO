# ASCENSO · Área 3 · Programas, Fondos y Otorgamiento de Becas · Documentación DDD

> **Stack de referencia:** .NET Core + PostgreSQL + ORM (EF Core). La bitácora se escribe en la misma transacción que el cambio del agregado; los eventos de integración salen después de guardar (outbox + Hangfire). La reserva de presupuesto y cupo es la única operación que bloquea el programa de forma pesimista (ver [16](16-consistencia-y-concurrencia.md)).

Esta carpeta contiene el **modelo de dominio** de la capability `programas-y-fondos`. El `spec.md` de cada change de OpenSpec dice *qué* debe cumplir el sistema; estos documentos dicen *con qué piezas del dominio* se cumple y *dónde vive cada regla*. Cada `Requirement` debe poder rastrearse a un método de un agregado, un servicio de dominio o un manejador de aplicación (ver [15-casos-de-uso.md](15-casos-de-uso.md)).

**Regla de oro:** *el código debe hablar como habla el negocio.* Los nombres de estos documentos son los nombres de las clases, métodos, eventos y tablas.

Fuentes: PRD de ASCENSO (RF-11 a RF-18), documento de Avance con las historias de usuario del Área 3 (HU-26 a HU-39), reglas RN/RD del área, consultas con el profesor (22-oct, 5-nov, 12-nov y 14-nov), Clase 08 (DDD), Clase 09 (Arquitectura) y la implementación de referencia de la HU-26 (`src/Programas/Ascenso.Programas.*`).

## Contenido

```text
docs/ddd/area-3/
├── README.md                                    ← este archivo
├── 01-alcance-y-subdominios.md                  ← qué cubre (HU ↔ RF), core/soporte/genérico
├── 02-lenguaje-ubicuo.md                        ← glosario negocio → clase → tabla + palabras prohibidas
├── 03-bounded-context-y-context-map.md          ← "Programa", "Oferta" y "Beca" en cada contexto; contratos con Áreas 1, 2, 4, 5, 6 y 7
├── 04-event-storming.md                         ← comandos, eventos, políticas y dudas resueltas
├── 05-agregados-resumen.md                      ← los 6 agregados, invariantes y por qué cada límite
├── 06-agregado-programa-de-beca.md              ← ProgramaDeBeca, Aporte, AjusteDeAporte, ConfiguracionDelPrograma, ReservaDePresupuesto
├── 07-agregado-donante.md                       ← Donante, identificación fiscal, Activo/Inactivo
├── 08-agregado-universidad-aliada.md            ← UniversidadAliada, Convenio, CarreraDelConvenio, CostoDeMatriculaDeReferencia
├── 09-agregado-oferta-de-beca.md                ← OfertaDeBeca, CartaDeOtorgamiento, Emitida/Aceptada/Rechazada/Expirada
├── 10-agregado-compromiso-del-becario.md        ← CompromisoDelBecario, versiones, Pendiente/En revisión/Aprobado/Rechazado
├── 11-entidad-becario.md                        ← Becario: el postulante que aceptó una oferta
├── 12-value-objects.md                          ← Dinero, Cobertura, Cupo, IdentificacionFiscal, VigenciaDelConvenio…
├── 13-servicios-fabricas-y-repositorios.md      ← servicios de dominio, fábricas, repositorios, puertos de salida (ACL)
├── 14-eventos-de-dominio.md                     ← eventos publicados y consumidos
├── 15-casos-de-uso.md                           ← HU → comando/consulta → agregado · procesos programados · ejemplo de handler
├── 16-consistencia-y-concurrencia.md            ← reserva atómica (HU-33), concurrencia optimista, procesos idempotentes
├── 17-trazabilidad-reglas.md                    ← RN/RD → dónde se protegen · invariante → CA que la prueba
├── 18-arquitectura-hexagonal-y-antipatrones.md  ← estructura .NET, behaviors, test de arquitectura, anti-patrones
└── 19-decisiones-y-supuestos.md                 ← decisiones del área, contratos con otras áreas, deuda técnica de la HU-26
```

## Qué leer según la tarea

| Si vas a implementar… | Lee |
|---|---|
| Cualquier HU del área | [02](02-lenguaje-ubicuo.md) (nombres) + [15](15-casos-de-uso.md) (qué agregado y método) |
| HU-26 Registrar programa | [06](06-agregado-programa-de-beca.md), [12](12-value-objects.md) |
| HU-27 / HU-28 Configurar y aprobar el programa | [06](06-agregado-programa-de-beca.md) (configuración y máquina de estados), [08](08-agregado-universidad-aliada.md) |
| HU-29 Donantes y aportes | [07](07-agregado-donante.md), [06](06-agregado-programa-de-beca.md) (aportes y ajustes) |
| HU-30 / HU-31 Universidades, convenios y costos | [08](08-agregado-universidad-aliada.md) |
| HU-32 / HU-33 Presupuesto y reserva | [06](06-agregado-programa-de-beca.md), [13](13-servicios-fabricas-y-repositorios.md), [16](16-consistencia-y-concurrencia.md) |
| HU-34 / HU-35 / HU-36 Oferta | [09](09-agregado-oferta-de-beca.md), [11](11-entidad-becario.md), [16](16-consistencia-y-concurrencia.md) |
| HU-37 / HU-38 Compromiso | [10](10-agregado-compromiso-del-becario.md) |
| HU-39 Historial de becas | [15](15-casos-de-uso.md) (modelo de lectura), [03](03-bounded-context-y-context-map.md) |
| Value Objects, eventos, persistencia | [12](12-value-objects.md), [14](14-eventos-de-dominio.md), [16](16-consistencia-y-concurrencia.md) |
| Pruebas (TDD) | [17](17-trazabilidad-reglas.md) + [18](18-arquitectura-hexagonal-y-antipatrones.md) |

## Prueba de humo del portal · Fase 2

El 1 de diciembre de 2026 se verificó el flujo desde el portal Next.js en Edge con Playwright, la API de Programas y una base PostgreSQL 16 temporal con las migraciones aplicadas.

| Historia | Resultado |
|---|---|
| HU-29 y HU-32 · Donantes y presupuesto | Finanzas registró un donante Activo y un aporte de USD 2.000. El portal y la API mostraron el incremento de USD 5.000 a USD 7.000. La API devolvió USD 2.000 netos por donante y PostgreSQL confirmó USD 7.000 tanto en el total como en el disponible. |
| HU-30 · Convenios | Dirección registró una universidad con un documento PDF de prueba y renovó el convenio con otro documento. La API y PostgreSQL confirmaron un convenio Vigente y el anterior Vencido. |
| HU-31 · Matrícula | Dirección registró USD 1.450 para Arquitectura en 2027-1. La API y PostgreSQL confirmaron que el valor de 2026-2 seguía en USD 1.200. |

La sesión usó un proveedor OpenID Connect local. La configuración de inicio de sesión se inyectó en el navegador de prueba y el segundo factor se representó mediante un atributo del token, sin ejecutar OTP real. Los documentos se almacenaron localmente. La ejecución no requirió cambios en el código de la aplicación.

## Cómo usarlo con OpenSpec

Cada HU del área tiene su propio change (`openspec/changes/huXX-…`) con `proposal.md`, `design.md`, `tasks.md` y `specs/programas-y-fondos/spec.md`. Su `design.md` y su `tasks.md` deben citar los archivos de esta carpeta que usan, para que la IA los lea durante `/opsx:apply`. Al terminar la HU, el change se archiva en `openspec/changes/archive/`.

## Resumen del modelo

| Agregado | Tipo | HU | RF |
|---|---|---|---|
| `ProgramaDeBeca` (con `Aporte`, `AjusteDeAporte`, `ConfiguracionDelPrograma`, `ReservaDePresupuesto`) | Core | HU-26, HU-27, HU-28, HU-29 (aportes), HU-32, HU-33 | RF-11, RF-12, RF-13 |
| `Donante` | Soporte | HU-29 | RF-13 |
| `UniversidadAliada` (con `Convenio`, `CarreraDelConvenio`, `CostoDeMatriculaDeReferencia`) | Soporte | HU-30, HU-31 | RF-14 |
| `OfertaDeBeca` (con `CartaDeOtorgamiento`) | Core | HU-34, HU-35, HU-36 | RF-15, RF-16 |
| `CompromisoDelBecario` (con `VersionDelCompromiso`) | Core | HU-37, HU-38 | RF-17 |
| `Becario` | Soporte | HU-35 | RF-16 |
| Consulta (sin agregado): historial de becas | Core | HU-39 | RF-18 |

El agregado `Beca` **no** es de esta área: su dueño es el Área 5 (`AcademicContext`). El Área 3 decide cuándo nace (al aceptar la oferta) y cuándo pasa de Otorgada a Activa (sin compromiso, o al aprobarse el compromiso), y se lo comunica al Área 5 por evento (ver [03](03-bounded-context-y-context-map.md) y la decisión D-A3-03 de [19](19-decisiones-y-supuestos.md)).

## Prueba de humo del portal con Programas

El 1 de diciembre de 2026 se recorrió el flujo en Edge con Playwright, el portal Next.js, el proxy `/api/programas`, la API de Programas y una base limpia de PostgreSQL 16 con las migraciones del servicio.

| Operación | Resultado |
|---|---|
| HU-26 · Registro por Dirección | La API respondió 201 y el portal confirmó el estado En configuración. |
| HU-27 · Configuración por el Coordinador asignado | El guardado y el envío devolvieron 204. El portal confirmó el envío a aprobación. |
| HU-28 · Aprobación por Dirección | El programa apareció en la bandeja. La aprobación devolvió 204 y el programa quedó Vigente. |
| HU-32 · Consulta por Finanzas | La pantalla, la respuesta HTTP y la fila en PostgreSQL coincidieron en 5.000 de presupuesto total y disponible, cero comprometido, cero desembolsado y cinco cupos disponibles. |
| Controles de acceso de la HU-32 | El proxy devolvió 403 a un Coordinador ajeno al programa y a un usuario de Dirección sin segundo factor. |

Se usó un proveedor OpenID Connect local con PKCE, firmas JWT y roles de prueba. La API validó la firma, la audiencia y los roles configurados. El inicio de sesión compartido no leyó las variables públicas de Keycloak al arrancar el portal con ellas. El navegador de prueba recibió esas variables mediante Playwright para completar el recorrido. El acceso con el realm institucional queda por verificar.

## Prueba de humo del portal · Fase 3

El 1 de diciembre de 2026 se probó el portal en Edge con Playwright, la API de Programas y una base temporal de PostgreSQL 16 con las migraciones aplicadas.

| Historia | Resultado |
|---|---|
| HU-34 · Emisión de ofertas | El Coordinador emitió dos ofertas y la API registró USD 2.400 comprometidos. |
| HU-35 · Respuesta | El portal ocultó una oferta ajena y la API devolvió 404. El rechazo liberó USD 1.200. La aceptación de la otra oferta generó un compromiso pendiente. |
| HU-36 · Expiración | Pasaron las tres pruebas de integración con PostgreSQL, incluida la liberación del presupuesto y la emisión de eventos una sola vez. Las pruebas de pantalla también verificaron que una oferta expirada no admite respuesta. |
| HU-37 y HU-38 · Compromiso | El Becario cargó la primera versión en PDF. El Coordinador la aprobó y el portal mostró los desembolsos habilitados. |
| HU-39 · Historial | La consulta por identificación mostró la beca Otorgada. Tras enviar un evento local BecaActivada, la búsqueda por identificación y periodo mostró Activa y PostgreSQL confirmó el cambio. |

La sesión empleó un proveedor OpenID Connect local con roles de prueba, configuración inyectada en el navegador y segundo factor simulado en el token. Los documentos se almacenaron localmente. PostgreSQL confirmó la versión cargada y los eventos OfertaAceptada, OfertaRechazada, CompromisoCargado y CompromisoAprobado en el outbox. También pasaron las 17 pruebas de componentes y reglas de la fase 3. Para preparar la bandeja se envió un evento de prueba con los datos completos de cada postulante. La prueba de integración con el JSON de Evaluación confirmó que su selección de solo identificadores sigue devolviendo 500 y deja la bandeja vacía.

Al abrir una ruta protegida con una carga completa, el portal devolvió al usuario a la pantalla de inicio de sesión. Se continuó desde la navegación interna del portal. Al repetir una búsqueda de historial con los mismos filtros, el portal conservó el resultado anterior sin volver a consultar la API. El aviso de aprobación anunció la activación de la beca mientras el historial todavía mostraba Otorgada, a la espera de BecaActivada.

## Qué revisar antes de entregar

Los supuestos y decisiones de [19-decisiones-y-supuestos.md](19-decisiones-y-supuestos.md), en especial los contratos con otras áreas (D-A3-03 a D-A3-07) y la deuda técnica de la HU-26 (sección "Deuda técnica"), que se corrige dentro de la primera HU que toque cada pieza.
