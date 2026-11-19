# Design: HU-14 Conformar el comité evaluador del programa

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (requisitos). Es la primera HU del Área 2: todavía no existe código del microservicio `Ascenso.Evaluacion` en `main`. El modelo de dominio ya está documentado en `docs/ddd/area-2/`; este diseño lo concreta para la HU-14:

- Agregado `ComiteEvaluador` con la entidad `MiembroDelComite`: `docs/ddd/area-2/06-agregado-comite-evaluador.md`.
- Términos y tablas: `02-lenguaje-ubicuo.md`. Eventos: `13-eventos-de-dominio.md`. Casos de uso: `14-casos-de-uso.md`. Reglas RN/RD y dónde se protegen (incluidas RD-37 a RD-39 de esta HU): `16-trazabilidad-reglas.md`. Estructura y anti-patrones: `17-arquitectura-hexagonal-y-antipatrones.md`. Decisiones transversales del área (D-A2-01 a D-A2-10): `18-decisiones-y-supuestos.md`.

Restricciones:
- Los usuarios, los roles y la verificación en dos pasos los gestiona Keycloak (Área 7).
- La notificación al miembro la envía Comunicaciones (Área 6).
- La bitácora la escribe **este servicio** en su transacción; el Área 6 la consolida después para reportes y auditoría (D-A2-03).
- El agregado `Evaluacion` pertenece a las HU-16 y HU-18, pero el CA-14.4 ya necesita anular evaluaciones.
- Coherencia con la implementación de la HU-26 (Área 3): MediatR, behaviors, FluentValidation y `Result<T>`/`Error`, con las correcciones de D-A2-05, D-A2-06 y D-A2-08.

## Goals / Non-Goals

**Goals:**
- Esqueleto hexagonal del microservicio `Ascenso.Evaluacion` (Domain, Application, Infrastructure, Api y pruebas), reutilizable por las HU-15 a HU-25.
- Agregado `ComiteEvaluador` completo, con sus invariantes probadas sin base de datos (TDD).
- Comandos y consultas de la HU-14 expuestos por la API, con autorización en cada endpoint.
- Bitácora propia, de solo inserción, escrita en la misma transacción que el cambio.
- Publicación confiable de eventos de integración después de guardar (outbox).

**Non-Goals:**
- Pantallas de Next.js (las consume el frontend con los endpoints de esta HU).
- El envío real de la notificación (Área 6) y la consolidación de las bitácoras de todos los servicios (Área 6).
- Alta de usuarios evaluadores y asignación del rol (Área 7, HU-75).
- Asignación de evaluadores y reasignación de las postulaciones afectadas (HU-16). Aquí solo se genera la alerta.
- El resto del ciclo de vida de `Evaluacion` (declaración de conflicto, borrador, envío: HU-17 y HU-18).

## Decisions

### 1. Microservicio `Ascenso.Evaluacion` en capas hexagonales
Estructura de `17-arquitectura-hexagonal-y-antipatrones.md`, con su propia solución dentro de la carpeta del servicio:
```
src/Evaluacion/
├── Ascenso.Evaluacion.sln
├── Ascenso.Evaluacion.Domain/          (sin referencias a EF Core, MediatR ni ASP.NET)
├── Ascenso.Evaluacion.Application/     (MediatR, FluentValidation, puertos, DTOs)
├── Ascenso.Evaluacion.Infrastructure/  (EF Core + Npgsql, Hangfire, adaptadores)
├── Ascenso.Evaluacion.Api/             (controladores, JWT, composición)
└── tests/
    ├── Ascenso.Evaluacion.Domain.Tests/
    ├── Ascenso.Evaluacion.Application.Tests/
    ├── Ascenso.Evaluacion.Integration.Tests/
    └── Ascenso.Evaluacion.ArchitectureTests/
```
Se usa .NET 8 y las mismas librerías de pruebas que la HU-26 (xUnit, FluentAssertions, NSubstitute, NetArchTest).
Los tipos base (`RaizDeAgregado`, `IEventoDeDominio`, `Result`, `Result<T>`, `Error`, ids tipados) se crean en `Domain/Comun` de este servicio, con los nombres en español del DDD.
**Alternativa:** compartir `Ascenso.sln` y los tipos base con `Becas.*` (HU-26). Se descarta porque cada microservicio debe poder compilarse y desplegarse solo, y porque mezclar soluciones genera conflictos entre ramas de distintas áreas.

### 2. `ComiteEvaluador` como agregado, con errores como `Result`
Un comité por programa, identificado por `ProgramaId`. Nace con el primer miembro, mediante la fábrica `ComiteEvaluador.Conformar(programaId)`, que usa el caso de uso cuando el repositorio no devuelve comité.
Métodos (Domain Model rico, setters privados). Los errores esperados del negocio se devuelven como `Result`, no como excepciones (D-A2-02):
- `Result AgregarMiembro(MiembroCandidato, DateTimeOffset ahora)`, donde `MiembroCandidato` lleva `UsuarioId`, nombre y `TipoDeMiembro` (`Interno` o `Externo`).
  - Si el miembro ya está activo, no hace nada (idempotente).
  - Si estaba inactivo, lo reactiva (RD-37).
  - Si es nuevo, lo agrega activo.
  - Si hubo cambio, registra `MiembroAgregadoAlComite`.
- `Result DesactivarMiembro(UsuarioId, DateTimeOffset ahora)`: falla con `ComiteErrors.MiembroNoEncontrado` si no es miembro. Lo marca inactivo; si era la jefatura, la limpia (RD-38). Registra `MiembroDesactivadoDelComite`. Desactivar a un inactivo no genera evento.
- `Result DesignarJefatura(UsuarioId, DateTimeOffset ahora)`: falla con `ComiteErrors.MiembroNoActivo` si no es un miembro activo. Reemplaza a la anterior y registra `JefaturaDelComiteDesignada` con `JefaturaAnteriorId?`.
- `bool CumpleMinimoDeMiembros` (`>= 2` activos) es una consulta, no una invariante: el caso de uso la traduce en una advertencia de la respuesta (FA-1, no bloquea).

**Invariantes:** una sola jefatura; la jefatura es un miembro activo; no hay miembros duplicados por `UsuarioId`.
**Patrones:** Aggregate, Factory Method, Value Object (`TipoDeMiembro`, ids tipados), Domain Events, Result (Notification de errores).
Los errores viven en `ComiteErrors` (`Error(Codigo, Descripcion)`), con códigos estables como `Comite.MiembroNoActivo`.

### 3. Anulación de evaluaciones por consistencia eventual (CA-14.4, RD-39)
`DesactivarMiembro` no toca las evaluaciones (regla "una transacción, un agregado").
- El manejador `AnularEvaluacionesDelMiembroDesactivado` se ejecuta en su **propia transacción** cuando el despachador del outbox entrega `MiembroDesactivadoDelComite` dentro del mismo servicio.
- El manejador carga con `IEvaluacionRepository.ObtenerPendientesDelMiembro(miembroId, programaId)` las evaluaciones Asignadas o En borrador, y llama a `Evaluacion.AnularPorDesactivacionDelMiembro` en cada una. Cada anulación registra `EvaluacionAnulada` (motivo `MiembroDesactivado`) y su entrada de bitácora.
- Las Enviadas no se cargan, así que se conservan.
- La operación es idempotente: la tabla `eventos_procesados` evita procesar dos veces el mismo evento.

Para cumplir el CA-14.4 en esta HU se crea un **agregado `Evaluacion` mínimo**, que las HU-16 y HU-18 amplían sin romper estas pruebas:
- Datos: identidad, `CicloId`, `ProgramaId`, `PostulacionId`, `EvaluadorId`, `EstadoEvaluacion` (Asignada, EnBorrador, Enviada, Anulada) y `MotivoDeAnulacion?`.
- Comportamiento: `AnularPorDesactivacionDelMiembro()`, una máquina de estados con una sola transición por ahora. Desde Enviada o Anulada devuelve `EvaluacionErrors.TransicionNoPermitida` y no cambia.

La alerta "requiere reasignación" se expone como consulta de las evaluaciones Anuladas con ese motivo (bandeja del Coordinador). Además, el evento `EvaluacionAnulada` se publica hacia Comunicaciones.
**Alternativa:** dejar el CA-14.4 para la HU-16. Se descarta porque la HU-14 no quedaría terminada contra sus criterios.

### 4. Casos de uso con MediatR y behaviors (AOP), como en la HU-26
Cada caso de uso es un `IRequest<Result<T>>` con su handler (CQRS: comandos marcados con `IComando`, consultas con `IConsulta`). Los comandos pasan por esta cadena de behaviors, en orden:

1. `RegistroTecnicoBehavior`: log técnico estructurado con id de correlación, actor, comando, duración y resultado.
2. `AlcanceDelProgramaBehavior`: para los comandos que implementan `IRequiereProgramaACargo`, verifica que el `programaId` esté entre los programas a cargo del usuario actual. Si no lo está, devuelve `Error.AccesoDenegado` (defensa en profundidad del CA-14.5).
3. `ValidacionBehavior`: FluentValidation (ids no vacíos, lista de usuarios no vacía) → `Error.Validacion`.
4. `TransaccionBehavior`: abre la transacción, ejecuta el handler y, si el `Result` es éxito, llama a `IUnidadDeTrabajo.ConfirmarAsync()` (decisión 8) y confirma. Si es fallo o hay excepción, revierte.

Los handlers solo orquestan, sin `if` de negocio:
1. Cargan con los repositorios.
2. Consultan los puertos externos.
3. Llaman al agregado.
4. Si el agregado devuelve `EsFallo`, lo propagan.

Los handlers **no** escriben la bitácora ni publican: eso lo hace la unidad de trabajo.
**Alternativa:** handlers propios con excepciones y decoradores manuales. Se descarta para mantener un solo estilo en todo el equipo (D-A2-01).

### 5. Directorio de evaluadores como puerto con ACL hacia Keycloak
Puerto de salida `IDirectorioDeEvaluadores` (Application):
- `Buscar(texto)`: usuarios con rol `MiembroDelComite`.
- `Obtener(usuarioId)`: devuelve `MiembroCandidato?`, o null si no existe o no tiene el rol.

Adaptadores:
- `DirectorioDeEvaluadoresKeycloak` (Infrastructure): usa la Admin API de Keycloak y traduce el atributo de usuario `tipoDeMiembro` a `TipoDeMiembro`. Las credenciales salen de `KEYCLOAK_*`, nunca del código.
- `DirectorioDeEvaluadoresSimulado`: con datos configurables, registrado **solo** en el entorno `Development` y en las pruebas. En producción, si falta la configuración de Keycloak, el servicio no arranca (D-A2-08).

El caso de uso `AgregarMiembrosAlComite` **vuelve a validar** cada usuario con `Obtener`. Si alguno no tiene el rol, devuelve `ComiteErrors.UsuarioSinRolDeEvaluador` y no agrega a nadie (FA-2: un rechazo en el servidor, no solo un filtro en la búsqueda).
**Patrones:** Adapter / Anti-Corruption Layer.

### 6. Autorización por JWT de Keycloak en cada endpoint
Se valida el JWT real de Keycloak (`AddJwtBearer`, con authority y audiencia tomadas de `KEYCLOAK_*`). El esquema de autenticación de prueba existe **solo** en el proyecto de pruebas de integración (D-A2-06).

La política `CoordinadorDelComite` exige el rol `Coordinador` y la verificación en dos pasos (claim `amr` con `otp`). El alcance por programa lo verifica el `AlcanceDelProgramaBehavior` (decisión 4) con el claim de programas a cargo, expuesto por `IUsuarioActual.ProgramasACargo`. Toda denegación responde `403` sin modificar nada.

| Método y ruta (`/api/evaluacion`) | Caso de uso | Autorización |
|---|---|---|
| `GET /programas/{programaId}/comite` | consulta `ObtenerComiteDelPrograma` | `CoordinadorDelComite` + alcance |
| `GET /programas/{programaId}/comite/candidatos?texto=` | consulta `BuscarCandidatosAlComite` | `CoordinadorDelComite` + alcance |
| `POST /programas/{programaId}/comite/miembros` `{ usuarioIds: [] }` | comando `AgregarMiembrosAlComite` | `CoordinadorDelComite` + alcance |
| `POST /programas/{programaId}/comite/miembros/{usuarioId}/desactivacion` | comando `DesactivarMiembroDelComite` | `CoordinadorDelComite` + alcance |
| `PUT /programas/{programaId}/comite/jefatura` `{ usuarioId }` | comando `DesignarJefaturaDelComite` | `CoordinadorDelComite` + alcance |
| `GET /programas/{programaId}/evaluaciones/requieren-reasignacion` | consulta `ObtenerEvaluacionesQueRequierenReasignacion` | `CoordinadorDelComite` + alcance |

Las consultas también implementan `IRequiereProgramaACargo`, así que pasan por el mismo behavior de alcance.

Las respuestas de los comandos devuelven el `ComiteDto` y `advertencias: string[]` (la advertencia de mínimo, FA-1).

`ResultadoHttp` (en Api) traduce el `Error.Codigo` a HTTP:

| Código | HTTP |
|---|---|
| `*.AccesoDenegado` | `403` |
| `*.NoEncontrado` | `404` |
| `Concurrencia.Conflicto` | `409` |
| `Validacion.*` | `400` |
| Resto de errores de negocio (p. ej. `Comite.MiembroNoActivo`, `Comite.UsuarioSinRolDeEvaluador`) | `422` con `ProblemDetails` y el mensaje del error |

### 7. CQRS, persistencia y concurrencia
- **Escritura:** los comandos cargan y guardan el agregado con `IComiteEvaluadorRepository.ObtenerDelPrograma / Agregar` (EF Core con seguimiento).
- **Lectura:** las consultas usan un `DbContext` de solo lectura (`AsNoTracking`), con proyección directa a DTOs y sin pasar por el agregado. La consulta del comité ordena los activos primero y marca la jefatura.
- **Base de datos:** PostgreSQL (Npgsql) con **migraciones** de EF Core, nunca `EnsureCreated` (D-A2-05). Esquema `evaluacion`:
  - `comite_evaluador` (`programa_id` PK, `jefatura_id`).
  - `miembro_del_comite` (`programa_id`, `usuario_id`, `nombre`, `tipo`, `activo`, fechas; PK compuesta).
  - `evaluacion` (mínima, decisión 3).
  - `bitacora`, `outbox` y `eventos_procesados`.
- **Concurrencia optimista:** `xmin` como token de EF Core en cada raíz. Dos Coordinadores que designan jefatura a la vez: uno gana y el otro recibe `409` y reintenta.
- **Configuración:** la cadena de conexión sale de `POSTGRES_*`.

### 8. Bitácora en la transacción y eventos por outbox
`IUnidadDeTrabajo.ConfirmarAsync()` (Infrastructure) se ejecuta dentro de la transacción abierta por `TransaccionBehavior`:
1. Recoge los eventos pendientes de los agregados que sigue EF Core.
2. Por cada evento, escribe una fila en `evaluacion.bitacora`: id, evento, actor y rol (de `IUsuarioActual`), `programa_id`, datos del evento en JSON, fecha y hora (UTC, de `IReloj`) e id de correlación.
3. Por cada evento, escribe también un mensaje de integración en `evaluacion.outbox`.
4. Ejecuta `SaveChanges` y limpia los eventos.

Si falla la escritura de la bitácora, falla toda la transacción y **el cambio no se confirma** (RN-03, RF-35, D-A2-03).

**Bitácora inmutable:** la migración crea un disparador que rechaza `UPDATE` y `DELETE` sobre `evaluacion.bitacora`, y el usuario de base de datos de la aplicación solo tiene `INSERT` y `SELECT` sobre esa tabla.

**Consolidación en el Área 6:** el despachador del outbox (Hangfire recurrente, cada pocos segundos) publica cada mensaje hacia Comunicaciones (para la notificación al miembro) y hacia Auditoría (para consolidar la bitácora en reportes). Además, entrega dentro del servicio los eventos que tienen manejador local (decisión 3). La entrega es "al menos una vez" y los consumidores deduplican por id de evento. Si el cambio se rechaza, no hay fila de bitácora ni de outbox (último escenario de la spec).
**Patrones:** Unit of Work, Transactional Outbox.
**Alternativa:** que el Área 6 escriba la bitácora al recibir los eventos. Se descarta porque una decisión podría quedar sin registro si se pierde el mensaje.

## Risks / Trade-offs

- [El transporte entre microservicios (bus o HTTP) aún no está definido] → El outbox y el puerto `IPublicadorDeIntegracion` aíslan la decisión: solo cambia el adaptador del despachador. Mientras tanto, el despachador usa un adaptador HTTP configurable y, en desarrollo, uno que solo registra en el log.
- [El claim de programas a cargo y el atributo `tipoDeMiembro` dependen de cómo el Área 7 configure Keycloak] → Acordar los nombres con el Área 7; mientras tanto, se usan constantes en un solo lugar (`ClaimsDeAscenso`).
- [La anulación de la HU-14 FA-3 se superpone con la del Área 7 al desactivar un usuario (HU-75 FA-4, spec `usuarios-internos`)] → Esta HU solo reacciona a `MiembroDesactivadoDelComite`. Si el Área 7 publica `UsuarioDesactivado`, se agrega luego un manejador que desactive al miembro en todos sus comités (mismo flujo).
- [El agregado `Evaluacion` mínimo puede necesitar cambios en las HU-16 y HU-18] → Las pruebas de esta HU fijan solo la transición de anulación.
- [Consistencia eventual entre desactivación y anulación] → Manejador idempotente, reintentos de Hangfire, y la anulación solo afecta a las Asignadas o En borrador.
- [Cada servicio tiene su propia bitácora; la vista completa depende de la consolidación del Área 6] → Cada fila lleva id de evento y de correlación, y el formato se acuerda con el Área 6 (`06-bc-auditoria-y-cumplimiento.md`).

## Migration Plan

Es un servicio nuevo, así que no hay datos previos.
- **Primera migración de EF Core:** esquema `evaluacion`, tablas del comité, `evaluacion` mínima, `bitacora` (con el disparador de solo inserción), `outbox` y `eventos_procesados`.
- **Rollback:** revertir la migración (todavía no hay dependencias externas).

## Open Questions

- Nombre exacto del claim de programas a cargo y del atributo de tipo de miembro en Keycloak (Área 7). No cambia el comportamiento; solo afecta a las constantes de `ClaimsDeAscenso`.
- Mecanismo de transporte del despachador del outbox y formato de consolidación con el Área 6. No cambia ni la spec ni las tareas de esta HU, solo los adaptadores.
