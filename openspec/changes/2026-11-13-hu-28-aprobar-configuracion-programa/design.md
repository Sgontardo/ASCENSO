# Design: HU-28 Aprobar la configuración del programa

## Context

Ver `proposal.md` (Why) y `specs/revision-estados-bitacora.spec.md` (requisitos). Estado actual de `src/Becas.*` (HU-26 y HU-27, rama `feature/hu27-configurar-programa`, PR #12):

- **`ProgramaDeBeca`:**
  - Estados `EnConfiguracion`, `PendienteDeAprobacion` y `Vigente` (enum).
  - `EnviarAAprobacion` lleva de En configuración a Pendiente de aprobación (HU-27).
  - Nada lleva a Vigente: las pruebas lo fuerzan por reflexión.
  - La configuración se guarda como JSON (`ConfiguracionDelProgramaJson`).
- **Concurrencia:** no hay token de concurrencia. Dos guardados simultáneos se pisan (gana el último).
- **Autorización:**
  - `[RequiereTipoDeUsuario]` por request y `AlcanceDelProgramaBehavior` (HU-27).
  - `IUsuarioActual` sale de los claims del JWT.
  - Políticas `RequiereDireccion2FA` y `RequiereCoordinador2FA`.
- **Bitácora y avisos:** los handlers publican los eventos del agregado (`PublicadorDeEventosDeDominio`) dentro de `TransaccionBehavior`. Los manejadores escriben la bitácora y avisan (`INotificador.NotificarCoordinadorAsync`).
- **Errores:** `Error` tiene `Detalles` opcional; `ResultExtensions` mapea códigos a HTTP.

Modelo de referencia:
- `docs/ddd/area-3/06-agregado-programa-de-beca.md`: máquina de estados, INV-PRG-11 y tabla de acciones por estado.
- `12-value-objects.md` (`Observaciones`), `14-eventos-de-dominio.md` (`ProgramaDeBecaAprobado`, `ProgramaDeBecaDevuelto`), `16-consistencia-y-concurrencia.md` (concurrencia optimista) y `03-bounded-context-y-context-map.md` (relación con el Área 1).

## Goals / Non-Goals

**Goals:**
- Aprobar y devolver en el agregado con una sola tabla de transiciones (patrón State), probado sin base de datos con una tabla estado × acción.
- La decisión se toma sobre la versión revisada, y dos decisiones simultáneas no pueden aplicarse las dos.
- Bandeja y resumen para la Dirección; regla `PuedePublicarCiclos` consultable por el Área 1.

**Non-Goals:**
- Publicar ciclos (HU-03, Área 1). Aquí solo se ofrece la regla y su consulta; la prueba "HU-03 rechaza publicar" la escribe el Área 1 contra esta consulta.
- Nueva configuración para el siguiente ciclo de un programa Vigente (D-A3-09).
- Doble aprobación, cierre o desactivación de programas.
- PostgreSQL, outbox y Keycloak real (deuda técnica de la HU-29).

## Decisions

### 1. Patrón State para el estado del programa

El enum `EstadoPrograma` sigue siendo lo que se persiste. Detrás, cada estado es un objeto que decide qué acciones permite, y así queda **una sola tabla de transiciones**:

```csharp
internal abstract class EstadoDelPrograma
{
    public static EstadoDelPrograma Desde(EstadoPrograma estado) => estado switch { … };
    public abstract EstadoPrograma Valor { get; }
    public virtual Result<EstadoPrograma> EnviarAAprobacion() => Rechazo(nameof(EnviarAAprobacion));
    public virtual Result<EstadoPrograma> Aprobar()          => Rechazo(nameof(Aprobar));
    public virtual Result<EstadoPrograma> Devolver()         => Rechazo(nameof(Devolver));
    public virtual bool PermiteEditarConfiguracion => false;
    public virtual bool PuedePublicarCiclos => false;
}
// EnConfiguracion: EnviarAAprobacion → PendienteDeAprobacion; PermiteEditarConfiguracion
// PendienteDeAprobacion: Aprobar → Vigente; Devolver → EnConfiguracion
// Vigente: PuedePublicarCiclos
```

| Estado actual \ Acción | Enviar (HU-27) | Aprobar | Devolver | Editar configuración | Publicar ciclos |
|---|:-:|:-:|:-:|:-:|:-:|
| **En configuración** | → Pendiente | ✘ | ✘ | ✔ | ✘ |
| **Pendiente de aprobación** | ✘ | → Vigente | → En configuración | ✘ | ✘ |
| **Vigente** | ✘ | ✘ | ✘ | ✘ (D-A3-09) | ✔ |

Las acciones rechazadas devuelven `Revision.NoEstaPendiente` con el estado actual. El caso de la HU-27 (`ProgramaNoEditable` / `ProgramaVigente`) conserva sus errores: `EnviarAAprobacion` y `GuardarConfiguracion` pasan a consultar el estado, pero con los mismos mensajes, así que sus pruebas no cambian.

### 2. Métodos del agregado

```csharp
public Result Aprobar(Guid decisorId, int versionRevisada, string? comentario, DateTimeOffset ahora);  // → ProgramaDeBecaAprobado
public Result Devolver(Guid decisorId, int versionRevisada, Observaciones observaciones, DateTimeOffset ahora); // → ProgramaDeBecaDevuelto
public bool PuedePublicarCiclos { get; }       // CA-28.4
public int VersionDeRevision { get; }          // ver decisión 3
public DateTimeOffset? EnviadoAAprobacionEn { get; }   // orden de la bandeja
public Observaciones? UltimasObservaciones { get; }    // las ve el Coordinador al corregir
public IReadOnlyList<DecisionDeRevision> HistorialDeRevisiones { get; }
```

Orden de verificación en `Aprobar` y `Devolver`:
1. La versión revisada (`Revision.VersionDesactualizada`).
2. La transición del estado (`Revision.NoEstaPendiente`).
3. El comentario: hasta 2.000 caracteres (`Revision.ComentarioDemasiadoLargo`).

Después cambia el estado, agrega la decisión al historial, sube la versión y registra el evento. `Devolver` además guarda `UltimasObservaciones`. Que el decisor sea de la Dirección **no** lo verifica el dominio: es un dato de autorización (decisión 5).

### 3. Versión revisada y concurrencia

- **`VersionDeRevision` (entero) sube con cada cambio del agregado** que altera lo que la Dirección ve:
  - `Registrar` la deja en 1.
  - `Modificar`, `AsignarCoordinador`, `AgregarAporte`, `AumentarCupo`, `GuardarConfiguracion`, `EnviarAAprobacion`, `Aprobar` y `Devolver` la incrementan.
  - El resumen la devuelve y la decisión la reenvía. Si no coincide → `Revision.VersionDesactualizada` (409, "recargar").
- **La misma columna es el token de concurrencia de EF Core** (`IsConcurrencyToken`). Si dos decisiones leen la versión 4 y deciden a la vez, la segunda falla al guardar con `DbUpdateConcurrencyException`. Funciona igual en SQLite y en PostgreSQL. Al migrar se puede mantener o reemplazar por `xmin`.
- **Traducción del conflicto:**
  - `UnitOfWork.SaveChangesAsync` captura `DbUpdateConcurrencyException` y lanza `ConflictoDeConcurrenciaException`, definida en `Application/Abstractions`.
  - `TransaccionBehavior` la captura, revierte y devuelve `Result` fallido con `Concurrencia.Conflicto`, que la API traduce a 409.
  - Esto cierra el riesgo de "sin token de concurrencia" que quedó abierto en la HU-27.

### 4. Value Objects

| VO | Regla |
|---|---|
| `Observaciones` | Se recorta; no vacía; máximo 2.000 caracteres. Errores `Revision.ObservacionesRequeridas` y `Revision.ObservacionesDemasiadoLargas`. |
| `DecisionDeRevision` | `Tipo` (`Aprobado`, `Devuelto`), `DecisorId`, `Fecha`, `VersionRevisada`, `Texto?` (observaciones o comentario). Inmutable. |

### 5. Autorización

- Los cuatro requests de la Dirección (`AprobarPrograma`, `DevolverPrograma`, `ObtenerProgramasPendientesDeAprobacion`, `ObtenerResumenDeRevision`) declaran `[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]`. Un Coordinador, incluido el responsable, queda fuera por `AutorizacionBehavior` (CA-28.5). Si cambia el atributo, la prueba de arquitectura de la HU-27 lo detecta.
- Los comandos implementan `IOperacionDelPrograma`, así que `AlcanceDelProgramaBehavior` responde 404 si el programa no existe. La Dirección no tiene restricción de alcance.
- `ConsultarSiPuedePublicarCiclos` declara Coordinador y Dirección (quienes publican y supervisan ciclos). Cuando el Área 1 la llame servicio a servicio, se agregará su tipo de cliente.
- API: política `RequiereDireccion2FA` en los cuatro endpoints de decisión. La consulta de ciclos usa una política nueva, `RequiereUsuarioInterno2FA` (Coordinador o Dirección).

### 6. Casos de uso (MediatR, CQRS)

| Comando / consulta | Flujo |
|---|---|
| `AprobarProgramaCommand(ProgramaId, VersionRevisada, Comentario?)` | Cargar → `programa.Aprobar` → publicar eventos (bitácora + aviso). |
| `DevolverProgramaCommand(ProgramaId, VersionRevisada, Observaciones)` | Cargar → `Observaciones.Crear` → `programa.Devolver` → publicar eventos. |
| `ObtenerProgramasPendientesDeAprobacionQuery` | `IProgramaRepository.ObtenerPendientesDeAprobacionAsync` (ordenados por `EnviadoAAprobacionEn`) → `ProgramaPendienteDto` (id, nombre, Coordinador, fecha de envío, presupuesto). |
| `ObtenerResumenDeRevisionQuery(ProgramaId)` | `ResumenDeRevisionDto`: datos del programa, aportes por donante, presupuesto total, configuración (reutiliza `ConfiguracionDelProgramaDto` de la HU-27), `VersionDeRevision`, `UltimasObservaciones` e historial. |
| `ConsultarSiPuedePublicarCiclosQuery(ProgramaId)` | `PuedePublicarCiclosDto(ProgramaId, Estado, PuedePublicarCiclos)`. |

- Validadores FluentValidation:
  - `ProgramaId` no vacío y `VersionRevisada` mayor que 0.
  - Comentario de 2.000 caracteres como máximo.
  - Las observaciones las valida el VO, no el validador, para que el error tenga su propio código y la prueba de CA-28.3 lo vea.
- **Bitácora y aviso por eventos**, como en la HU-27:
  - Bitácora: `ProgramaDeBecaAprobadoBitacoraHandler` y `ProgramaDeBecaDevueltoBitacoraHandler` guardan versión revisada, estado anterior y nuevo; la justificación es el comentario o las observaciones.
  - Aviso: `…NotificacionHandler` avisa al Coordinador responsable. Si el aviso falla, el error se atrapa y la decisión se mantiene.

### 7. API

| Método y ruta | Política | Respuestas |
|---|---|---|
| `GET /api/programas/pendientes-de-aprobacion` | `RequiereDireccion2FA` | 200, 403 |
| `GET /api/programas/{id}/resumen-de-revision` | `RequiereDireccion2FA` | 200, 403, 404 |
| `POST /api/programas/{id}/aprobacion` `{ versionRevisada, comentario? }` | `RequiereDireccion2FA` | 204, 400, 403, 404, 409 (no pendiente, versión desactualizada o conflicto) |
| `POST /api/programas/{id}/devolucion` `{ versionRevisada, observaciones }` | `RequiereDireccion2FA` | 204, 400 (observaciones), 403, 404, 409 |
| `GET /api/programas/{id}/puede-publicar-ciclos` | `RequiereUsuarioInterno2FA` | 200, 403, 404 |

El cuerpo no incluye el estado destino: lo decide el caso de uso.

### 8. Persistencia

Columnas nuevas en `ProgramasDeBeca`:
- `VersionDeRevision`: entero, token de concurrencia.
- `EnviadoAAprobacionEn`: fecha, nullable.
- `UltimasObservaciones`: texto, nullable.
- `HistorialDeRevisiones`: JSON, con el mismo enfoque que la configuración de la HU-27 y reconstruido con `DecisionDeRevision`.

Se mantiene `EnsureCreated` sobre SQLite, así que hay que borrar el `becas.db` local. Las pruebas usan `ApiDePrueba`.

**Ajustes al implementar:**
- `HistorialDeRevisiones` es una vista de solo lectura. Lo que se persiste es su lista interna `_historialDeRevisiones`, que dejó de ser `readonly` para que EF la reconstruya al leer. Sigue siendo privada y solo cambia con `Aprobar`/`Devolver`.
- `UltimasObservaciones` se guarda como texto y se reconstruye con `Observaciones.Crear`.
- **Bandeja:** se filtra por estado en la base y se ordena por `EnviadoAAprobacionEn` en memoria, porque SQLite no ordena columnas `DateTimeOffset` en SQL. En PostgreSQL el orden puede ir en la consulta.
- **Concurrencia:** `UnitOfWork.SaveChangesAsync` traduce `DbUpdateConcurrencyException` en `ConflictoDeConcurrenciaException`. El token protege también los guardados simultáneos de la configuración (riesgo abierto en la HU-27).

## Risks / Trade-offs

- **[La versión sube con cualquier cambio]** → Un aporte nuevo registrado mientras la Dirección revisa obliga a recargar. Es lo correcto: el resumen mostraba otro presupuesto.
- **[Historial en JSON]** → No se puede consultar por SQL "todas las devoluciones del mes". La bitácora sí lo permite, porque tiene una fila por evento. En PostgreSQL, `jsonb` (igual que la configuración).
- **[`ConsultarSiPuedePublicarCiclos` con tipos de usuario humanos]** → El Área 1 todavía no tiene identidad de servicio. Mientras tanto, la HU-03 consulta con el token del Coordinador que publica.
- **[Un Vigente no vuelve a configuración]** → Igual que en la HU-27 (D-A3-09). Si la Dirección aprueba por error, no hay "desaprobar". Ver Open Questions.

## Migration Plan

- Columnas nuevas creadas por `EnsureCreated` en bases nuevas; hay que borrar el `becas.db` local. Los programas existentes (solo de desarrollo) quedan en la versión 1.
- Sin configuración nueva ni cambios en `.env.example`.
- Rollback: revertir el commit de la HU.
- Si el PR #12 cambia antes de integrarse, rebase de esta rama sobre `develop`.

## Open Questions

- ¿La Dirección necesita "desaprobar" un programa Vigente sin ciclos ni becas? Hoy no se puede (ni la HU-27 ni la HU-28 lo permiten).
- ¿El Área 1 consultará `puede-publicar-ciclos` por HTTP o recibirá `ProgramaDeBecaAprobado` por evento y guardará su propia copia? Se ofrecen las dos (el evento queda en el outbox cuando exista, HU-29).
- ¿Doble aprobación de la Dirección? El Avance no la pide; se asume un solo decisor.
