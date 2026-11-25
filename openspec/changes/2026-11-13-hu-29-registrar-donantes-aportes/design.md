# Design: HU-29 Registrar donantes y sus aportes

## Context

Ver `proposal.md` (Why) y `specs/donantes-aportes-inmutables.spec.md` (requisitos). Estado actual de `src/Becas.*` en `develop` (HU-26, HU-27 y HU-28 integradas):

- **`Aporte`:** entidad hija inmutable de `ProgramaDeBeca` con `DonanteId`, `Monto` y `FechaRegistro`. Le faltan el periodo académico, la fecha del aporte, la referencia del acuerdo y quién lo registró (deuda técnica 3 de `docs/ddd/area-3/19-decisiones-y-supuestos.md`).
  - `ProgramaDeBeca.AgregarAporte` no registra evento.
  - `Aporte.Crear` reutiliza el error `Programa.SinAportes` para un monto inválido.
  - `PresupuestoTotal` = suma de aportes.
- **Donantes:** no existe el agregado.
  - `IDonanteReader` (HU-26) lo implementa `DonanteReader`, simulado y en memoria, que da por activo a cualquier identificador.
  - `RegistrarProgramaHandler` solo rechaza a los inactivos que conoce.
- **Concurrencia:** `VersionDeRevision` es el token de concurrencia de `ProgramaDeBeca` (HU-28) y sube en cada cambio, también en `AgregarAporte`. `UnitOfWork` traduce el conflicto en `ConflictoDeConcurrenciaException` y la API responde 409.
- **Autorización:**
  - `[RequiereTipoDeUsuario]` por request (HU-27) y `TiposDeUsuario.AdministradorFinanciero` ya existe.
  - Políticas de API: `RequiereDireccion2FA`, `RequiereCoordinador2FA` y `RequiereUsuarioInterno2FA`.
- **Bitácora:** los handlers publican los eventos del agregado (`PublicadorDeEventosDeDominio`) y los manejadores escriben la bitácora en la misma transacción (HU-27 y HU-28).

Modelo de referencia:
- `docs/ddd/area-3/07-agregado-donante.md` (agregado, INV-DON-01 a INV-DON-04).
- `06-agregado-programa-de-beca.md` (`Aporte`, `AjusteDeAporte`, INV-PRG-01 a INV-PRG-04 e INV-PRG-12).
- `12-value-objects.md` (`IdentificacionFiscal`, `ContactoDelDonante`, `Justificacion`) y `14-eventos-de-dominio.md`.

## Goals / Non-Goals

**Goals:**
- Agregado `Donante` con identificación única y normalizada.
- Aportes completos e inmutables en el programa, y ajustes que nunca dejan el disponible ni el neto de un aporte por debajo de cero, todo probado sin base de datos.
- Inmutabilidad también en la persistencia (interceptor) y unicidad bajo concurrencia (índice único).
- `IDonanteReader` real: un programa solo recibe aportes de donantes registrados y activos.

**Non-Goals:**
- Reserva, comprometido y desembolsado (HU-33 y Área 4). Aquí `Disponible = PresupuestoTotal`, y la HU-33 le resta el comprometido.
- Pantalla de presupuesto en vivo (HU-32), reporte financiero (RF-23) y reactivación de donantes.
- Deuda técnica de infraestructura: PostgreSQL con migraciones, outbox, Keycloak real y `src/Programas/` (decisión 9).

## Decisions

### 1. Agregado `Donante`

```csharp
public sealed class Donante : AggregateRoot
{
    public Guid Id { get; }
    public NombreODenominacion Nombre { get; }
    public TipoDeDonante Tipo { get; }                  // Empresa, Egresado, Persona
    public IdentificacionFiscal Identificacion { get; } // no cambia (FA-6)
    public ContactoDelDonante Contacto { get; private set; }
    public EstadoDonante Estado { get; private set; }   // Activo, Inactivo

    public static Result<Donante> Registrar(NombreODenominacion, TipoDeDonante, IdentificacionFiscal, ContactoDelDonante, DateTimeOffset ahora); // → DonanteRegistrado
    public Result ActualizarContacto(ContactoDelDonante nuevo, DateTimeOffset ahora); // → DonanteActualizado (sin evento si no cambia)
    public Result Desactivar(DateTimeOffset ahora);                                   // → DonanteDesactivado (sin efecto si ya está Inactivo)
    public bool PuedeAportar => Estado == EstadoDonante.Activo;
}
```

- `IdentificacionFiscal` usa el patrón **Strategy**, con una regla de formato por tipo de donante:
  - Empresa: RIF `[JGC]` más 9 dígitos.
  - Persona y egresado: cédula `[VE]` de 6 a 9 dígitos, o RIF personal `[VEP]` más 9 dígitos.
- La identificación expone `Valor` (formato legible, p. ej. `J-12345678-9`) y `Normalizada` (`J123456789`, sin guiones ni espacios, en mayúsculas). La unicidad usa `Normalizada`.
- La unicidad no la ve el agregado (no conoce a los demás donantes). La verifica la aplicación con `IDonanteRepository.ObtenerPorIdentificacionAsync` y la garantiza el índice único `Donantes(IdentificacionNormalizada)`. Si dos altas compiten, la segunda falla al guardar y la unidad de trabajo traduce el error de unicidad en `Donante.IdentificacionDuplicada` (decisión 7).

### 2. Aportes completos en `ProgramaDeBeca`

```csharp
public sealed record NuevoAporte(Guid DonanteId, Dinero Monto, Guid? PeriodoAcademicoId = null,
    DateTimeOffset? FechaDelAporte = null, string? ReferenciaDelAcuerdo = null);

public Result RegistrarAporte(NuevoAporte aporte, Guid registradoPor, DateTimeOffset ahora); // → AporteRegistrado
```

- Al crear un `Aporte` se exige:
  - monto > 0 (`Aporte.MontoInvalido`, ya no `Programa.SinAportes`);
  - fecha del aporte ≤ `ahora` (`Aporte.FechaFutura`);
  - referencia de 1 a 200 caracteres (`Aporte.ReferenciaInvalida`).
- **Aportes iniciales de la HU-26:** `Registrar` completa los datos que no trae: periodo = `PeriodoInicioId`, fecha = `ahora` y referencia = "Aporte inicial al registrar el programa". Así la HU-26 no cambia su comando y todos los aportes quedan con los mismos datos.
- `AgregarAporte` (HU-26) pasa a delegar en `RegistrarAporte`, así que ahora también registra `AporteRegistrado`.
- Que el donante esté activo y que el periodo exista lo verifica la aplicación con puertos antes de llamar al agregado (INV-DON-03).

### 3. Ajustes y disponible

```csharp
public sealed class AjusteDeAporte  // entidad hija inmutable
{ Guid Id; Guid ProgramaId; Guid AporteOriginalId; MontoDeAjuste Monto; Justificacion Justificacion; DateTimeOffset RegistradoEn; Guid RegistradoPor; }

public Result RegistrarAjuste(Guid aporteOriginalId, MontoDeAjuste monto, Justificacion justificacion, Guid registradoPor, DateTimeOffset ahora); // → AporteAjustado
public Dinero PresupuestoTotal => Σ aportes + Σ ajustes;   // RD-09
public Dinero Disponible => PresupuestoTotal;              // HU-33 le restará comprometido y desembolsado
```

Al registrar un ajuste se verifica, en orden:
1. el aporte original pertenece al programa (`Aporte.Inexistente`);
2. `Disponible + monto ≥ 0` (`Programa.DisponibleInsuficiente`, CA-29.5, INV-PRG-04);
3. el neto del aporte (su monto más sus ajustes) más el monto nuevo ≥ 0 (`Aporte.NetoNegativo`).

La tercera es una **regla implícita** que documentamos nosotros: no se puede corregir un aporte por más de lo que se aportó; sin ella, un ajuste mal referenciado podría "descontar" de otro donante.

- `MontoDeAjuste`: decimal distinto de 0 con 2 decimales como máximo (`Ajuste.MontoCero`).
- `Justificacion`: de 5 a 1.000 caracteres, recortada (`Ajuste.JustificacionInvalida`).
- El ajuste sube `VersionDeRevision`: aportes y ajustes simultáneos sobre el mismo programa los resuelve el token de la HU-28.

### 4. Inmutabilidad en tres niveles (RD-10, CA-29.4)

| Nivel | Cómo |
|---|---|
| Dominio | `Aporte` y `AjusteDeAporte` sin setters públicos ni métodos de cambio o borrado; las colecciones se exponen de solo lectura. Prueba por reflexión. |
| API | No existe ningún `PUT`, `PATCH` ni `DELETE` sobre aportes o ajustes. Una prueba recorre OpenAPI y lo verifica. |
| Persistencia | `InmutabilidadDeAportesInterceptor` (`SaveChangesInterceptor`) lanza `InvalidOperationException` si el `ChangeTracker` tiene un `Aporte` o un `AjusteDeAporte` en estado `Modified` o `Deleted`. |

### 5. Lector de donantes real

- **`DonanteRepository`** implementa `IDonanteRepository` (`AgregarAsync`, `ObtenerPorIdAsync`, `ObtenerPorIdentificacionAsync`, `BuscarAsync(texto)`) y también `IDonanteReader`.
- **Contrato de `IDonanteReader.ObtenerActivosAsync(ids)`:** devuelve solo los ids registrados y Activos.
- **`RegistrarProgramaHandler` (HU-26):** deja de preguntar "¿cuáles conozco como inactivos?". Ahora compara los donantes de sus aportes con los activos y rechaza con:
  - `Programa.DonanteNoRegistrado` si alguno no existe;
  - `Programa.DonanteInactivo` si alguno está Inactivo.
- **Se retira el `DonanteReader` simulado.** Las pruebas de API de la HU-26, HU-27 y HU-28 registran primero los donantes con el endpoint nuevo, mediante un ayudante en `ApiDePrueba`.

### 6. Casos de uso (MediatR, CQRS)

| Comando / consulta | Autorización | Flujo |
|---|---|---|
| `RegistrarDonante` | Finanzas o Dirección + 2FA | VO → ¿identificación ya registrada? (`Donante.IdentificacionDuplicada` con el `DonanteExistenteId` en `Detalles`) → `Donante.Registrar` → publicar eventos |
| `ActualizarContactoDelDonante` | igual | Cargar → `ActualizarContacto` → publicar |
| `DesactivarDonante` | igual | Cargar → `Desactivar` → publicar |
| `RegistrarAporte` (`IOperacionDelPrograma`) | igual | Programa existe (alcance) → periodo existe (`IPeriodoAcademicoReader`) → donante activo (`IDonanteRepository`) → `programa.RegistrarAporte` → publicar |
| `RegistrarAjusteDeAporte` (`IOperacionDelPrograma`) | igual | VO → `programa.RegistrarAjuste` → publicar |
| `BuscarDonantes(texto)`, `ObtenerDonante(id)` | igual | DTO sin entidades; la identificación completa solo en el detalle |
| `ObtenerAportes(donanteId?, programaId?, periodoId?)` | igual | `IAportesReader` (lectura CQRS sobre aportes y ajustes) → `AporteConAjustesDto` con ajustes y neto; exige al menos un criterio |

- Los manejadores de bitácora identifican al donante por su id y su tipo, nunca por su identificación, correo o teléfono.
- No hay manejadores de notificación.
- Los validadores FluentValidation acumulan todos los errores de formato.

### 7. Errores y códigos HTTP

| Código | HTTP |
|---|---|
| `Validacion.Error`, errores de formato de VO (`Donante.*Invalid*`, `Aporte.MontoInvalido`, `Aporte.FechaFutura`, `Aporte.ReferenciaInvalida`, `Ajuste.*`) | 400 |
| `Programa.AccesoDenegado` | 403 |
| `Programa.NoEncontrado`, `Donante.NoEncontrado` | 404 |
| `Donante.IdentificacionDuplicada` (con `donanteExistenteId`), `Concurrencia.Conflicto` | 409 |
| `Donante.Inactivo`, `Programa.DonanteNoRegistrado`, `Programa.PeriodoInexistente`, `Programa.DisponibleInsuficiente`, `Aporte.Inexistente`, `Aporte.NetoNegativo` | 422 |

- `Programa.PeriodoInexistente` se mantiene en 422, como en la HU-26: el periodo viene en el cuerpo de la solicitud, no en la ruta, así que no es un recurso no encontrado. Cambiarlo a 404 alteraría el contrato de la HU-26.

- La violación del índice único (`DbUpdateException` de SQLite o PostgreSQL) la traduce `UnitOfWork` en `IdentificacionDuplicadaException`.
- `TransaccionBehavior` la convierte en `Donante.IdentificacionDuplicada`, igual que hace con el conflicto de concurrencia.

### 8. API

| Método y ruta | Política | Respuestas |
|---|---|---|
| `POST /api/donantes` | `RequiereFinanzasODireccion2FA` | 201, 400, 403, 409 |
| `GET /api/donantes?buscar=` | igual | 200, 403 |
| `GET /api/donantes/{id}` | igual | 200, 403, 404 |
| `PUT /api/donantes/{id}/contacto` | igual | 204, 400, 403, 404 |
| `POST /api/donantes/{id}/desactivacion` | igual | 204, 403, 404 |
| `POST /api/programas/{id}/aportes` | igual | 201, 400, 403, 404, 409, 422 |
| `POST /api/programas/{id}/aportes/{aporteId}/ajustes` | igual | 201, 400, 403, 404, 409, 422 |
| `GET /api/aportes?donanteId=&programaId=&periodoId=` | igual | 200, 400 (sin criterio), 403 |

### 9. La deuda técnica de infraestructura va aparte

El DDD (`19-decisiones-y-supuestos.md`) asignó a la HU-29 la migración a PostgreSQL con migraciones, el outbox y mover el código a `src/Programas/Ascenso.Programas.*`. Se propone **un cambio técnico propio** (`chore/programas-postgresql-y-estructura`) por tres motivos:
1. Cambia la base y la estructura de **todas** las HU del área, no solo esta.
2. Mezclarlo haría que el commit de la HU-29 no se pudiera revisar contra su spec.
3. Las tres HU ya integradas comparten esa deuda.

En esta HU se actualiza la tabla de deuda del DDD para reflejarlo.

## Risks / Trade-offs

- **[El lector real de donantes cambia la HU-26]** → Registrar un programa ahora exige donantes registrados. Es lo que dice su spec ("donante registrado y activo"), pero rompe a quien usaba la API con donantes inventados. Se ajustan las pruebas, y el PR lo avisa al equipo.
- **[`Disponible = PresupuestoTotal`]** → Correcto mientras no haya reservas. La HU-33 debe restar el comprometido en el mismo método; las pruebas de CA-29.5 seguirán valiendo.
- **[Datos personales del donante]** → Identificación, correo y teléfono se guardan en claro en SQLite. Cifrarlos o enmascararlos en reposo se evalúa en el cambio técnico de PostgreSQL. Las respuestas de búsqueda enmascaran la identificación y la bitácora no la guarda.
- **[Unicidad bajo concurrencia en SQLite]** → El índice único funciona igual; la prueba de integración usa dos contextos.

## Migration Plan

- `EnsureCreated` crea la tabla `Donantes`, la de ajustes y las columnas nuevas solo en bases vacías: hay que borrar el `becas.db` local. Las pruebas usan `ApiDePrueba`.
- Los aportes existentes son solo de desarrollo; no hay datos que migrar.
- Rollback: revertir el commit de la HU.

## Open Questions

- ¿Hay que poder reactivar un donante Inactivo? El Avance no lo define; queda fuera.
- ¿Validar el dígito verificador del RIF? Se valida solo el formato; el dígito verificador queda como mejora.
- ¿Moneda única? Se mantiene D-A3-11 (sin código de moneda).
