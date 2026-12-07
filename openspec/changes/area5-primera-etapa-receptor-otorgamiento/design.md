# Design: Área 5 · Primera etapa: servicio base y receptor de otorgamiento

## Context

Ver `proposal.md` y `specs/seguimiento/spec.md`. El DDD del Área 5 (`docs/ddd/area-5/`) describe la topología final con Otorgamiento dentro de `Ascenso.GestionDeBecas`. Este change especifica la **primera etapa operativa**: `Programas` (Área 3) conserva Otorgamiento y emite `OfertaAceptada` y `CompromisoAprobado` usando el mismo `becaId`, mientras `Ascenso.GestionDeBecas` levanta su infraestructura base, recibe ambos eventos, administra el nacimiento y la activación del agregado `Beca`, publica `BecaOtorgada` y `BecaActivada`, y expone el estado para pagos.

Restricciones:
- Servicio de Área 5 en puerto `5005`, integrado en `docker-compose.yml` siguiendo `docs/acuerdos/base-comun-docker-compose.md`.
- Durante la primera etapa se usa la base ya aprovisionada `ascenso_seguimiento` (`deploy/postgres/init.sql`) y se mantienen las rutas de lectura `/api/seguimiento/becas/{becaId}` y `/api/seguimiento/becas/{becaId}/estado-para-pagos` que consumen los adaptadores actuales de Desembolsos (el cambio definitivo de prefijo/base queda en D13).
- Coherencia con las áreas 2, 3 y 4: .NET 8, MediatR, behaviors, FluentValidation, `Result<T>`/`Error`, sobre común de integración (`SobreDeEvento`), PostgreSQL + EF Core, Hangfire outbox, xUnit, FluentAssertions, NSubstitute, NetArchTest y Testcontainers.
- Shared Kernel alineado al código real de `Ascenso.Desembolsos`: `Dinero`, `PeriodoAcademico`, `ContextoDeDecision`, `ComprobanteOtp`.

## Goals / Non-Goals

**Goals:**
- Crear la solución hexagonal `src/GestionDeBecas/Ascenso.GestionDeBecas.sln` reutilizable por HU-51 a HU-61 y por la futura segunda etapa de traslado de Otorgamiento.
- Implementar `Beca` con los seis estados, tabla completa de transiciones (`EstadoBeca.PuedePasarA`), `VersionDeEstado`, `Otorgar` y `Activar`.
- Formalizar e implementar el receptor idempotente de `OfertaAceptada` y `CompromisoAprobado` desde Programas con el mismo `becaId`.
- Publicar `BecaOtorgada` y `BecaActivada` vía outbox en la misma transacción que la bitácora inmutable.
- Exponer la consulta de estado de la beca para Desembolsos (`Integracion`).
- Verificar en Docker Compose los dos casos junto con Programas: programa que exige compromiso (`Otorgada` → `Activa` al aprobar compromiso) y programa que no exige compromiso (`Otorgada` → `Activa` inmediata al aceptar oferta).

**Non-Goals:**
- Trasladar HU-34 a HU-39 (Oferta, Compromiso, Becario, Historial) desde Programas: queda para la segunda etapa.
- Comandos directos de HU-45 a HU-48 (suspender, posponer revisión, reactivar, revocar).
- Agregado `SeguimientoAcademico` y reportes académicos (HU-51 a HU-61).
- Pantallas de Next.js.

## Decisions

### 1. Microservicio `Ascenso.GestionDeBecas` en capas hexagonales
```text
src/GestionDeBecas/
├── Ascenso.GestionDeBecas.sln
├── Dockerfile
├── Ascenso.GestionDeBecas.Domain/          (sin EF Core, MediatR ni ASP.NET)
├── Ascenso.GestionDeBecas.Application/
├── Ascenso.GestionDeBecas.Infrastructure/  (EF Core + Npgsql, Hangfire, adaptadores)
├── Ascenso.GestionDeBecas.Api/
└── tests/
    ├── Ascenso.GestionDeBecas.Domain.Tests/
    ├── Ascenso.GestionDeBecas.Application.Tests/
    ├── Ascenso.GestionDeBecas.Integration.Tests/
    └── Ascenso.GestionDeBecas.ArchitectureTests/
```
Los tipos base (`RaizDeAgregado`, `IEventoDeDominio`, `Result`, `Result<T>`, `Error`, ids tipados `BecaId`, `BecarioId`, `PersonaId`, `ProgramaId`, `OfertaId`, `UniversidadId`) viven en `Domain/Comun` con los nombres en español del DDD.

### 2. Agregado `Beca`: nacimiento, activación y máquina de estados
- `EstadoBeca` implementa los seis estados (`Otorgada`, `Activa`, `Renovada`, `Suspendida`, `Concluida`, `Revocada`), `EsActivo` y `PuedePasarA` según `docs/ddd/area-5/06-agregado-beca.md`.
- `Beca.Otorgar(...)` → `Result<Beca>`: usa exactamente el `BecaId` que llega en `OfertaAceptada`; garantiza una sola beca por `OfertaId` (INV-BEC-13); inicia `VersionDeEstado = 1` y registra `BecaOtorgada`. Si `compromisoExigido == false`, ejecuta `Activar` en la misma operación (incrementando `VersionDeEstado` y registrando `BecaActivada`).
- `Beca.Activar(ContextoDeDecision)`: solo permite transición desde `Otorgada`; si la beca ya está `Activa`, retorna éxito sin modificar estado ni registrar otro evento (INV-BEC-14). Al activar, fija `PeriodosCubiertos = 1`.
- `Concluida` y `Revocada` son finales e inmodificables (INV-BEC-02).

### 3. Contrato acordado de primera etapa con Programas (Área 3)

Los eventos llegan a `POST /internos/eventos` envueltos en el `SobreDeEvento` común (`eventoId`, `tipo`, `origen`, `ocurridoEn`, `correlacion`, `contenido`), despachados por el outbox de Programas vía `EVENTOS_DESTINOS`.

#### `OfertaAceptada` (origen: `Ascenso.Programas`)

| Campo en `contenido` | Tipo | Estado en Programas hoy | Uso en Gestión de la Beca |
|---|---|---|---|
| `becaId` | `uuid` | Emitido | **Clave compartida** (`Beca.Id`) con `CompromisoAprobado` |
| `ofertaId` | `uuid` | Emitido | Clave de unicidad de otorgamiento (INV-BEC-13) |
| `becarioId` | `uuid` | Emitido | Identificador del becario titular |
| `personaId` / `postulanteId` | `uuid` | Hoy emite `postulanteId` | Confirmar equivalencia o incluir `personaId` explícito |
| `programaId` | `uuid` | Emitido | Programa asociado a la beca |
| `universidadId` | `uuid` | **Agregar** (hoy solo sale en `OfertaEmitida`) | Necesario en `Beca` y en `BecaOtorgada` / `BecaActivada` para Desembolsos |
| `periodoAcademicoId` | `uuid` | Emitido | Identificador del periodo en calendario |
| `periodo` | `string` (`AAAA-N`) | **Acordar** (agregar en evento o resolver por contrato D1) | Código legible requerido por `Beca`, `BecaOtorgada` y Área 4 |
| `montoPorPeriodo` | `decimal` (+ moneda o USD por defecto) | Emitido | `MontoAprobadoDelPeriodo` inicial |
| `duracionEnPeriodos` | `int` | Emitido | `DuracionEnPeriodos` de la beca |
| `exigeCompromiso` | `bool` | Emitido | Define si queda `Otorgada` (`true`) o se activa de inmediato (`false`) |

> **Nota de acuerdo con Área 3:** Incluir `universidadId` (y de ser posible `periodo` y `personaId`) directamente en `OfertaAceptada` evita suscripciones auxiliares a `OfertaEmitida` y elimina dependencias externas innecesarias para la prueba conjunta en Compose. Si faltan datos obligatorios para construir `Beca`, el receptor rechaza el mensaje sin marcarlo procesado para permitir corrección y reintento.

#### `CompromisoAprobado` (origen: `Ascenso.Programas`)

| Campo en `contenido` | Tipo | Estado en Programas hoy | Uso en Gestión de la Beca |
|---|---|---|---|
| `compromisoId` | `uuid` | Emitido | Correlación y auditoría |
| `becaId` | `uuid` | Emitido | **Mismo `becaId` de `OfertaAceptada`** para localizar y activar `Beca` |
| `becarioId` | `uuid` | Emitido | Verificación y auditoría |
| `programaId` | `uuid` | Emitido | Auditoría |
| `coordinadorId` | `uuid` | Emitido | Actor del `ContextoDeDecision` |

### 4. Idempotencia y tolerancia a entregas fuera de orden
- `eventos_procesados` deduplica por `eventoId` en la misma transacción que guarda el agregado.
- Además de la deduplicación por `eventoId`, `BecaRepository` impone índice único sobre `oferta_id` (INV-BEC-13) y `Beca.Activar` es idempotente si la beca ya está `Activa` (INV-BEC-14).
- Si llega `CompromisoAprobado` para un `becaId` que todavía no existe (porque `OfertaAceptada` aún no se procesó), el manejador **no** marca el evento como procesado y el endpoint devuelve un fallo transitorio (`503 Service Unavailable`) para que el outbox de Programas reintente con backoff.

### 5. Eventos publicados por `Ascenso.GestionDeBecas`
Todos salen por outbox con `SobreDeEvento` y `origen = "Ascenso.GestionDeBecas"`:
- `BecaOtorgada`: `becaId`, `ofertaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `duracionEnPeriodos`, `compromisoExigido`, `versionDeEstado`, `instante`.
- `BecaActivada`: `becaId`, `becarioId`, `personaId`, `programaId`, `universidadId`, `periodo`, `periodoAcademicoId`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `versionDeEstado`, `instante`.

### 6. Consulta de estado para pagos (Área 4)
Se mantienen las rutas compatibles con `SEGUIMIENTO_URL` de Desembolsos (D13 definirá el prefijo objetivo `/api/becas` y su conmutación):

| Método y ruta | Contenido | Autorización |
|---|---|---|
| `GET /api/seguimiento/becas/{becaId}/estado-para-pagos` | `{ becarioId, estado }` con el nombre exacto del estado en texto | `Integracion` |
| `GET /api/seguimiento/becas/{becaId}` | `becarioId`, `programaId`, `universidadId`, `estado`, `periodo`, `montoAprobadoDelPeriodo`, `compromisoExigido`, `compromisoAprobado`, `versionDeEstado` | `Integracion` |

Lectura sin bloqueo; el estado se serializa siempre como texto (nunca numérico).

### 7. Persistencia, bitácora inmutable y outbox
- Migraciones de EF Core, nunca `EnsureCreated`; en `Development` se aplican al iniciar si `GestionDeBecas__AplicarMigracionesAlIniciar=true`.
- Tablas iniciales: `becas`, `bitacora`, `outbox_mensajes`, `eventos_procesados` (más esquema Hangfire propio).
- Concurrencia optimista con `xmin`; `ObtenerPorIdConBloqueo` usa `SELECT … FOR UPDATE`.
- `IUnidadDeTrabajo.ConfirmarAsync()` escribe por cada evento de dominio una fila en `bitacora` (con `ContextoDeDecision`) y un mensaje en `outbox_mensajes` dentro de la misma transacción. Si falla la bitácora, se revierte todo. Un disparador impide `UPDATE` y `DELETE` sobre `bitacora`.

### 8. Integración en Docker Compose
- Servicio en `docker-compose.yml` compilando `./src/GestionDeBecas`, expuesto en `${GESTION_BECAS_PORT:-5005}:8080`, usando `POSTGRES_DB: ascenso_seguimiento`, `KEYCLOAK_URL: http://keycloak:8080` y `Hangfire__Habilitado: "true"`.
- `programas` incluye la URL interna del receptor de Gestión de la Beca en `EVENTOS_DESTINOS` para probar los dos flujos en Compose sin intervención manual.

## Risks / Trade-offs

- [Contrato de `OfertaAceptada` incompleto al iniciar] → Acordar con Área 3 la inclusión de `universidadId`, `periodo` y `personaId` antes de ejecutar la prueba en Compose; mientras tanto, las pruebas unitarias e integración validan el contrato completo.
- [Entrega fuera de orden entre `OfertaAceptada` y `CompromisoAprobado`] → El receptor responde `503` sin registrar en `eventos_procesados`, delegando el reintento al outbox de Programas.
- [Convivencia temporal de nombres `seguimiento` vs `gestion-de-becas`] → Se conserva `ascenso_seguimiento` y el prefijo `/api/seguimiento` en esta etapa para no romper Desembolsos ni `init.sql`, difiriendo el renombrado final a D13.

## Migration Plan

1. Acordar y confirmar con Área 3 los campos finales de `OfertaAceptada` y `CompromisoAprobado`.
2. Construir `src/GestionDeBecas` con migración inicial y pruebas en verde.
3. Levantar `postgres`, `keycloak`, `programas` y `gestion-de-becas` en Docker Compose.
4. Ejecutar ambos casos de prueba en Compose (programa con compromiso y programa sin compromiso) verificando `becas`, `bitacora`, `outbox_mensajes` y las consultas de estado.
5. Una vez estable esta integración, habilitar HU-51 y planificar en un change separado el traslado de Otorgamiento (segunda etapa).

## Open Questions

- Confirmar con Área 3 la adición de `universidadId`, `periodo` (código `AAAA-N`) y `personaId` (o equivalencia exacta con `postulanteId`) en `OfertaAceptada`.
- Confirmar si el receptor `POST /internos/eventos` en esta primera etapa exige JWT de `Integracion` / `ServicioInterno` o red interna de Compose, alineado con cómo despacha `DespachadorDeOutbox` en Programas.
