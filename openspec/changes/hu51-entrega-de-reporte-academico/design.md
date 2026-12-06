# Design: HU-51 Entregar el reporte académico del periodo

## Context

Ver `proposal.md` (Why) y `specs/seguimiento/spec.md` (requisitos). Todavía no existe código de `Ascenso.Seguimiento`. El modelo está en `docs/ddd/area-5/`:

- Agregado `Beca` (solo nacimiento y estados en esta HU): `06-agregado-beca.md`.
- Agregado `SeguimientoAcademico`: `07-agregado-seguimiento-academico.md`.
- Términos, VO, eventos, casos de uso, trazabilidad y decisiones: `02`, `08`, `10`, `11`, `13`, `15`.

Restricciones:
- Servicio `seguimiento`: puerto 5005, prefijo `/api/seguimiento`, base `ascenso_seguimiento`, esquema `seguimiento` (base-comun-docker-compose.md).
- Usuarios, roles y 2FA los gestiona Keycloak (Área 7).
- La configuración del programa es del Área 3 (`GET /api/programas/{id}/configuracion`).
- La bitácora la escribe **este servicio** en su transacción; el Área 6 la consolida (RN-03).
- Coherencia con las áreas 2, 3 y 4: MediatR, behaviors, FluentValidation, `Result<T>`/`Error`, sobre común de integración (`SobreDeEvento`).
- Shared Kernel: `Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp`.

## Goals / Non-Goals

**Goals:**
- Esqueleto hexagonal de `Ascenso.Seguimiento` reutilizable por las HU-52 a HU-61.
- `Beca` con el conjunto completo de estados y la tabla de transiciones (`EstadoBeca.PuedePasarA`), pero con solo `Otorgar` y `Activar` como comportamiento.
- `SeguimientoAcademico` con `Abrir`, `RecibirReporteDelBecario` y `CorregirReporte`.
- Consumo idempotente de `OfertaAceptada`, `CompromisoAprobado` y `PeriodoDeReporteAbierto`.
- Consulta de estado de la beca para el Área 4.

**Non-Goals:**
- Pantallas de Next.js.
- **HU-45, HU-46, HU-47 y HU-48** (suspender, posponer revisión, reactivar y revocar como operaciones directas del Coordinador): se especifican fuera de esta área. Las operaciones `Beca.Suspender` y `Beca.Revocar` solo se implementan en HU-55 (consecuencia por incumplimiento) y HU-60 (pausa), y quedan sin endpoint propio.
- La evaluación de permanencia (HU-54): aquí el reporte `Recibido` solo publica el evento.
- El reporte desde la universidad (HU-52) y la alerta de no entrega (HU-53).

## Decisions

### 1. Microservicio `Ascenso.Seguimiento` en capas hexagonales
```
src/Seguimiento/
├── Ascenso.Seguimiento.sln
├── Ascenso.Seguimiento.Domain/          (sin EF Core, MediatR ni ASP.NET)
├── Ascenso.Seguimiento.Application/
├── Ascenso.Seguimiento.Infrastructure/  (EF Core + Npgsql, Hangfire, adaptadores)
├── Ascenso.Seguimiento.Api/
└── tests/ (Domain.Tests, Application.Tests, Integration.Tests, ArchitectureTests)
```
.NET 8, xUnit, FluentAssertions, NSubstitute, NetArchTest y Testcontainers, como las demás áreas. Los tipos base (`RaizDeAgregado`, `IEventoDeDominio`, `Result`, `Error`, ids tipados) van en `Domain/Comun` con los nombres en español del DDD.

### 2. `Beca`: nacimiento y estados
- `Beca.Otorgar(datos de OfertaAceptada, ContextoDeDecision)` → `Result<Beca>`; **usa como `BecaId` el que trae `OfertaAceptada`**; una sola beca por `OfertaId` (INV-BEC-13).
- `Beca.Activar(ContextoDeDecision)`: solo desde `Otorgada`; si ya está `Activa`, no hace nada ni publica (INV-BEC-14). Al activar se cuenta el primer periodo cubierto (supuesto de la decisión 15 del DDD).
- `EstadoBeca` con las seis estados, `EsActivo` y la tabla de transiciones completa de `06`, aunque aquí solo se usen `Otorgada → Activa`. `VersionDeEstado` crece en cada cambio.

### 3. Consumo de `OfertaAceptada` (contrato real del Área 3)
El evento trae `ofertaId`, `programaId`, `cicloId`, `postulacionId`, `postulanteId`, `becaId`, `becarioId`, `periodoAcademicoId` (Guid), `montoPorPeriodo`, `duracionEnPeriodos`, `condiciones`, `exigeCompromiso`. **No trae** `universidadId` ni el código de periodo ("2026-1"), que el Área 4 necesita en `BecaOtorgada`.
- `universidadId`: se resuelve escuchando `OfertaEmitida` (que sí lo trae) y guardándolo por `ofertaId`, o consultando la oferta al Área 3 (ver Open Questions).
- Código de periodo: se traduce desde `periodoAcademicoId` con el calendario del Área 7 (`IConsultaDePeriodos`).
- Si falta alguno de los dos, el manejador responde con fallo transitorio (se reintenta) y, tras el máximo de intentos, alerta. Ver `12-consistencia-y-concurrencia.md`.
- El manejador es idempotente por `(manejador, evento_id)` y por `OfertaId`.
- Si `exigeCompromiso` es falso, el mismo manejador llama a `Activar`.

### 4. Consumo de `CompromisoAprobado`
Trae `becaId`, `compromisoId`, `becarioId`, `programaId`, `coordinadorId` (alineado con `docs/ddd/area-5/10-eventos-de-dominio.md`). El manejador localiza la beca por `becaId` y la activa. Si la beca aún no existe (llegó antes que `OfertaAceptada`), responde con fallo transitorio **sin marcar el evento como procesado**, para que se reintente (mismo patrón 409 del Área 4).

### 5. Apertura del seguimiento por `PeriodoDeReporteAbierto`
El manejador abre un `SeguimientoAcademico` por cada beca `Activa`, `Renovada` o `Suspendida` que cubre el periodo (`IBecasQueries`); es idempotente (clave `BecaId` + `PeriodoAcademico`). El evento trae la fecha límite de entrega. El emisor (Área 3 o Área 7) queda por confirmar: el manejador no depende de quién lo emita.

### 6. Reporte del becario
`SeguimientoAcademico.RecibirReporteDelBecario(datos, constancias, condiciones, hoy)` valida el reporte completo (INV-SEG-01), marca `EntregaTardia` si `hoy` supera la fecha límite sin rechazarlo (INV-SEG-02) y publica `ReporteAcademicoRecibido` (y `ReporteAcademicoTardio`). Si la universidad ya certificó los datos académicos (FA-3), el agregado acepta solo las condiciones propias del programa faltantes sin sobrescribir el reporte certificado. `CorregirReporte` reemplaza el reporte solo mientras no esté `Evaluado` y conserva la versión anterior (INV-SEG-04). `Promedio` valida el rango según la escala de la universidad.
Las condiciones del programa salen de `IConfiguracionDelPrograma` (adaptador HTTP hacia el Área 3). Las constancias se guardan con `IAlmacenDeArchivos` (Firebase) y el agregado solo guarda la `ReferenciaDeArchivo`.

### 7. Consulta de estado para pagos
| Método y ruta (`/api/seguimiento`) | Contenido | Autorización |
|---|---|---|
| `GET /becas/{becaId}/estado-para-pagos` | `{ becarioId, estado }` con el nombre exacto del estado en texto | `Integracion` |
| `GET /becas/{becaId}` | `becarioId`, `programaId`, `universidadId`, `estado`, `periodo`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `compromisoAprobado`, `versionDeEstado` (respaldo provisional de HU-42) | `Integracion` |

El Área 4 rechaza valores numéricos y falla cerrado, así que el estado se serializa siempre como texto. Lectura sin bloqueo.

### 8. API del becario y autorización
JWT de Keycloak (`AddJwtBearer`); política `Becario` con el claim `becarioId`, que sale del token, nunca de la URL.

| Método y ruta (`/api/seguimiento`) | Caso de uso | Autorización |
|---|---|---|
| `GET /mi-beca/reportes/{periodo}` | consulta del formulario (fecha límite, condiciones, reporte certificado si existe) | `Becario` |
| `POST /mi-beca/reportes` | comando `EntregarReporteAcademico` | `Becario` |
| `PUT /mi-beca/reportes/{reporteId}` | comando `CorregirReporte` | `Becario` |

`ResultadoHttp`: `*.AccesoDenegado` → 403; `*.NoEncontrado` → 404; `Concurrencia.Conflicto` → 409; `Validacion.*` → 400; resto de errores de negocio → 422 con `ProblemDetails`.

### 9. Eventos hacia otros servicios
Todos usan el sobre común e incluyen ids y datos mínimos. Los campos exactos:
- `BecaOtorgada`: `becaId`, `ofertaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo` (código), `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido`, `versionDeEstado`, `instante`.
- `BecaActivada`: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante`.
- `ReporteAcademicoRecibido` / `ReporteAcademicoTardio`: `becaId`, `becarioId`, `personaId`, `programaId`, `periodoAcademicoId`, `periodo`, `origen`, `instante`.
El Área 3 lee `becaId` y `periodoAcademicoId` en los eventos de reporte; el Área 4 lee `periodo` en los de beca.

### 10. Persistencia, bitácora y outbox
- Migraciones de EF Core, nunca `EnsureCreated`. Tablas: `becas`, `seguimientos_academicos`, `reportes_academicos`, `ventanas_de_renovacion` y `periodos_de_reporte` (cuando se usen), `bitacora`, `outbox_mensajes`, `eventos_procesados`.
- Concurrencia optimista con `xmin`; `Beca` se lee con `SELECT … FOR UPDATE` cuando un comando la modifica.
- `IUnidadDeTrabajo.ConfirmarAsync()` escribe por cada evento una fila en `bitacora` (con `ContextoDeDecision`) y un mensaje en `outbox_mensajes`, en la misma transacción. Si falla la bitácora, falla la operación. Un disparador y los permisos del usuario de la aplicación impiden `UPDATE` y `DELETE` sobre `bitacora`.
- Despachador Hangfire con entrega "al menos una vez"; los consumidores deduplican por `eventoId`.

## Risks / Trade-offs

- [Faltan `universidadId` y código de periodo en `OfertaAceptada`] → fallo transitorio con reintento y alerta; el adaptador que los resuelve aísla la decisión.
- [Este change es grande] → solo contiene lo que HU-52 a HU-61 reutilizan.
- [Sin HU-45 a HU-48 en esta área, `Beca.Suspender` y `Beca.Revocar` aparecen recién en HU-55] → quedan documentados en Non-Goals y en los changes que los usan.

## Migration Plan

Servicio nuevo, sin datos previos. Primera migración con todas las tablas de arriba. Rollback: revertir la migración.

## Open Questions

- Cómo resolver `universidadId` (escuchar `OfertaEmitida` o consultar al Área 3) y la traducción de periodo (Área 7).
- Emisor de `PeriodoDeReporteAbierto` (Área 3 o Área 7) y contrato exacto con la fecha límite.
- Nombres de los claims `becarioId` y `personaId` en Keycloak (Área 7).
- Contrato final de `estado-para-pagos` y de `GET /becas/{becaId}` con el Área 4 (provisional en HU-42).
- `PeriodosCubiertos = 1` al activar es una propuesta del DDD (decisión 15); confirmar con el profesor.
