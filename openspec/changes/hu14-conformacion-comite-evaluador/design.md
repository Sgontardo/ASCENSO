# Design: HU-14 Conformar el comité evaluador del programa

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (requisitos). Es la primera HU del Área 2: todavía no existe código del microservicio `Ascenso.Evaluacion` en `main`. El modelo de dominio ya está documentado en `docs/ddd/area-2/`; este diseño lo concreta para la HU-14:

- Agregado `ComiteEvaluador` con la entidad `MiembroDelComite`: `docs/ddd/area-2/06-agregado-comite-evaluador.md`.
- Términos y tablas: `02-lenguaje-ubicuo.md`. Eventos: `13-eventos-de-dominio.md`. Casos de uso: `14-casos-de-uso.md`. Reglas RN/RD y dónde se protegen (incluidas RD-37 a RD-39 de esta HU): `16-trazabilidad-reglas.md`. Estructura de proyectos y prueba de arquitectura: `17-arquitectura-hexagonal-y-antipatrones.md`.

Restricciones: los usuarios, los roles y la verificación en dos pasos los gestiona Keycloak (Área 7). La notificación y la bitácora inmutable las realiza el Área 6 a partir de eventos. El agregado `Evaluacion` pertenece a las HU-16 y HU-18, pero el CA-14.4 ya necesita anular evaluaciones.

## Goals / Non-Goals

**Goals:**
- Esqueleto hexagonal del microservicio `Ascenso.Evaluacion` (Domain, Application, Infrastructure, Api y pruebas), reutilizable por las HU-15 a HU-25.
- Agregado `ComiteEvaluador` completo, con sus invariantes probadas sin base de datos (TDD).
- Comandos y consultas de la HU-14 expuestos por la API, con autorización en cada endpoint.
- Publicación confiable de eventos después de guardar (outbox).

**Non-Goals:**
- Pantallas de Next.js (las consume el frontend con los endpoints de esta HU; se hacen en su propia tarea del equipo de frontend).
- El envío real de la notificación y el almacenamiento de la bitácora (Área 6).
- Alta de usuarios evaluadores y asignación del rol (Área 7, HU-75).
- Asignación de evaluadores y reasignación de las postulaciones afectadas (HU-16). Aquí solo se genera la alerta.
- El resto del ciclo de vida de `Evaluacion` (declaración de conflicto, borrador, envío: HU-17 y HU-18).

## Decisions

### 1. Microservicio `Ascenso.Evaluacion` en capas hexagonales
Estructura de `docs/ddd/area-2/17-arquitectura-hexagonal-y-antipatrones.md`: `src/Evaluacion/Ascenso.Evaluacion.{Domain,Application,Infrastructure,Api}` y `tests/Ascenso.Evaluacion.{Domain.Tests,Application.Tests,ArchitectureTests}`. El dominio no referencia EF Core ni ASP.NET; una prueba de NetArchTest lo protege.
Los tipos base (`RaizDeAgregado`, `IEventoDeDominio`, `IReloj`, ids tipados) se crean en `Domain/Comun` de este servicio.
**Alternativa:** una librería `Ascenso.SharedKernel` común a todos los servicios. Se descarta por ahora porque no existe en `main` y crearla obliga a coordinarse con las otras áreas. Se puede extraer después sin cambiar el comportamiento.

### 2. `ComiteEvaluador` como agregado, identificado por `ProgramaId`
Un comité por programa. El comité nace con el primer `AgregarMiembro`, a través de la fábrica `ComiteEvaluador.Conformar(programaId)` que usa el caso de uso cuando el repositorio no devuelve comité.
Métodos (Domain Model rico, setters privados):
- `AgregarMiembro(MiembroCandidato, IReloj)`, donde `MiembroCandidato` lleva `UsuarioId`, nombre y `TipoDeMiembro` (`Interno` o `Externo`). Si el miembro ya está activo, no hace nada (idempotente); si estaba inactivo, lo reactiva. En los demás casos registra `MiembroAgregadoAlComite`.
- `DesactivarMiembro(UsuarioId, IReloj)`: lo marca inactivo, y si era la jefatura la limpia. Registra `MiembroDesactivadoDelComite`.
- `DesignarJefatura(UsuarioId, IReloj)`: lanza `MiembroNoActivoException` si no es un miembro activo; reemplaza a la anterior y registra `JefaturaDelComiteDesignada` con `JefaturaAnteriorId?`.
- `CumpleMinimoDeMiembros` (`>= 2` activos) es una consulta, no una invariante: el caso de uso la traduce en una advertencia de la respuesta (FA-1, no bloquea).

**Invariantes:** una sola jefatura; la jefatura es miembro activo; no hay miembros duplicados por `UsuarioId` y un inactivo agregado de nuevo se reactiva (RD-37); desactivar a la jefatura la limpia (RD-38).
**Patrones:** Aggregate, Factory Method, Value Object (`TipoDeMiembro`, ids tipados), Domain Events.

### 3. Anulación de evaluaciones por consistencia eventual (CA-14.4, RD-39)
`DesactivarMiembro` no toca las evaluaciones (regla "una transacción, un agregado"). El manejador `AnularEvaluacionesDelMiembroDesactivado`, suscrito a `MiembroDesactivadoDelComite`, carga con `IEvaluacionRepository.ObtenerPendientesDelMiembro(miembroId, programaId)` las evaluaciones Asignadas o En borrador y llama a `Evaluacion.AnularPorDesactivacionDelMiembro`, que registra `EvaluacionAnulada` con el motivo `MiembroDesactivado`. Las Enviadas no se cargan, así que se conservan.
Para cumplir el CA-14.4 en esta HU se crea un **agregado `Evaluacion` mínimo**: identidad, `CicloId`, `ProgramaId`, `PostulacionId`, `EvaluadorId`, `EstadoEvaluacion` (Asignada, EnBorrador, Enviada, Anulada) y `AnularPorDesactivacionDelMiembro`. Es una máquina de estados con una sola transición por ahora. Las HU-16 y HU-18 lo amplían sin romper estas pruebas.
La alerta "requiere reasignación" se expone como consulta de las evaluaciones Anuladas con ese motivo (bandeja del Coordinador), además del evento que consume Comunicaciones.
**Alternativa:** dejar el CA-14.4 para la HU-16. Se descarta porque la HU-14 no quedaría terminada contra sus criterios.

### 4. Directorio de evaluadores como puerto con ACL hacia Keycloak
Puerto de salida `IDirectorioDeEvaluadores` (Application):
- `Buscar(texto)`: usuarios con rol `MiembroDelComite`.
- `Obtener(usuarioId)`: devuelve `MiembroCandidato?`, o null si no existe o no tiene el rol.

El adaptador `DirectorioDeEvaluadoresKeycloak` (Infrastructure) usa la Admin API de Keycloak y traduce el atributo de usuario `tipoDeMiembro` a `TipoDeMiembro`. El caso de uso `AgregarMiembrosAlComite` **vuelve a validar** cada usuario con `Obtener` (FA-2: un rechazo en el servidor, no solo un filtro en la búsqueda).
**Patrones:** Adapter / Anti-Corruption Layer.
Las credenciales del cliente de Keycloak salen de variables de entorno (`KEYCLOAK_*` en `.env.example`), nunca del código.

### 5. Autorización por JWT en cada endpoint
Política `CoordinadorResponsableDelPrograma`: rol `Coordinador`, claim `programas` que contiene el `{programaId}` de la ruta, y claim `amr` que incluye `otp` (2FA). Se implementa como `AuthorizationHandler` de ASP.NET Core (AOP). Toda denegación responde `403` sin modificar nada.

| Método y ruta (`/api/evaluacion`) | Caso de uso | Autorización |
|---|---|---|
| `GET /programas/{programaId}/comite` | consulta `ObtenerComiteDelPrograma` | `CoordinadorResponsableDelPrograma` |
| `GET /programas/{programaId}/comite/candidatos?texto=` | consulta `BuscarCandidatosAlComite` | `CoordinadorResponsableDelPrograma` |
| `POST /programas/{programaId}/comite/miembros` `{ usuarioIds: [] }` | comando `AgregarMiembrosAlComite` | `CoordinadorResponsableDelPrograma` |
| `POST /programas/{programaId}/comite/miembros/{usuarioId}/desactivacion` | comando `DesactivarMiembroDelComite` | `CoordinadorResponsableDelPrograma` |
| `PUT /programas/{programaId}/comite/jefatura` `{ usuarioId }` | comando `DesignarJefaturaDelComite` | `CoordinadorResponsableDelPrograma` |
| `GET /programas/{programaId}/evaluaciones/requieren-reasignacion` | consulta `ObtenerEvaluacionesQueRequierenReasignacion` | `CoordinadorResponsableDelPrograma` |

Las respuestas de los comandos devuelven el `ComiteDto` y `advertencias: string[]` (la advertencia de mínimo, FA-1). Los errores de dominio se mapean así: `MiembroNoActivoException` → `422`; usuario sin rol → `422` con "Debe darse de alta primero como Miembro del comité evaluador"; conflicto de concurrencia → `409`.

### 6. CQRS: comandos sobre el agregado, consultas proyectadas
Los comandos cargan y guardan el agregado con el repositorio (`IComiteEvaluadorRepository.ObtenerDelPrograma / Guardar`). Las consultas usan EF Core con `AsNoTracking` y proyección directa a DTOs, sin pasar por el agregado. Los handlers de comandos y de consultas están separados. La consulta del comité ordena los activos primero y marca la jefatura.

### 7. Persistencia y concurrencia
Esquema PostgreSQL `evaluacion`, con las tablas `comite_evaluador` (`programa_id` PK, `jefatura_id`, `version`), `miembro_del_comite` (`programa_id`, `usuario_id`, `nombre`, `tipo`, `activo`, fechas; PK compuesta) y `evaluacion` (mínima, decisión 3). Concurrencia optimista con `xmin` como token de EF Core: dos Coordinadores que designan jefatura a la vez → uno gana y el otro recibe `409` y reintenta. Las migraciones de EF Core van en Infrastructure. La cadena de conexión sale de `POSTGRES_*`.

### 8. Eventos publicados después de guardar (outbox) y bitácora
El agregado registra los eventos. `IPublicadorDeEventos` los escribe en la tabla `evaluacion.outbox` **en la misma transacción** que el agregado, y un despachador en segundo plano (Hangfire recurrente) los entrega a Comunicaciones y Auditoría. Si el cambio se rechaza, no hay evento (último escenario de la spec). Cada evento lleva el actor (`CoordinadorId`), `ProgramaId`, `UsuarioId` y la fecha, que es lo que la bitácora necesita (RN-03).
Además, un decorador de comandos (AOP) escribe un log técnico estructurado por operación, con un id de correlación.

## Risks / Trade-offs

- [El transporte entre microservicios (bus o HTTP) aún no está definido en el stack] → El outbox y el puerto `IPublicadorDeEventos` aíslan la decisión: solo cambia el adaptador del despachador.
- [El claim de programas a cargo y el atributo `tipoDeMiembro` dependen de cómo el Área 7 configure Keycloak] → Acordar los nombres de claims y atributos con el Área 7; mientras tanto, se usan constantes en un solo lugar (`ClaimsDeAscenso`).
- [La regla de anulación de la HU-14 FA-3 se superpone con la del Área 7 al desactivar un usuario (HU-75 FA-4, spec `usuarios-internos`)] → Esta HU solo reacciona a `MiembroDesactivadoDelComite`. Si el Área 7 publica `UsuarioDesactivado`, se agrega luego un manejador que desactive al miembro en todos sus comités (mismo flujo).
- [El agregado `Evaluacion` mínimo puede necesitar cambios en las HU-16 y HU-18] → Las pruebas de esta HU fijan solo la transición de anulación; los demás campos se agregan sin romperlas.
- [Consistencia eventual entre desactivación y anulación] → Manejador idempotente (tabla `eventos_procesados`), reintentos de Hangfire, y la anulación solo afecta a las Asignadas o En borrador.

## Migration Plan

Es un servicio nuevo, así que no hay datos previos. Primera migración de EF Core: esquema `evaluacion`, tablas del comité, `evaluacion` mínima, `outbox` y `eventos_procesados`. Rollback: revertir la migración (sin dependencias externas todavía).

## Open Questions

- Nombre exacto del claim de programas a cargo y del atributo de tipo de miembro en Keycloak (Área 7). No cambia el comportamiento; solo afecta a las constantes de `ClaimsDeAscenso`.
- Mecanismo de transporte del despachador del outbox. No cambia ni la spec ni las tareas de esta HU, solo el adaptador.
