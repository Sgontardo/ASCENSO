# Design: HU-26 Registrar un programa de becas

## Context

- **Stack:** C# / .NET 8, EF Core, MediatR (Mediator), FluentValidation, NetArchTest
- **Estilo:** Clean Architecture + DDD (agregado `ProgramaDeBeca`)
- **Reglas:** RN-12, RD-09, RN-03 (y RD-10 para los aportes)
- **Modelo de dominio completo del área:** `docs/ddd/area-3/` (en especial `06-agregado-programa-de-beca.md` y `12-value-objects.md`).

Esta es la primera HU implementada del Área 3 y la plantilla técnica del repositorio (4 proyectos + pruebas de dominio, aplicación, arquitectura e integración).

## Goals / Non-Goals

**Goals:** registrar, modificar y cambiar el Coordinador de un programa con presupuesto derivado de aportes; acceso solo para Dirección con 2FA; bitácora atómica.

**Non-Goals:** configuración de elegibilidad, permanencia y plazos (HU-27), aprobación (HU-28), alta de donantes y aportes posteriores (HU-29), publicación de ciclos (HU-03).

## Decisions

### 1. Estructura de Capas

La dependencia apunta siempre hacia adentro: **Infraestructura → Aplicación → Dominio**. El Dominio no referencia ningún paquete de infraestructura.

```
src/
├── Becas.Domain/
│   └── Programas/
│       ├── ProgramaDeBeca.cs            (Agregado raíz)
│       ├── Aporte.cs                    (Entidad hija, inmutable)
│       ├── EstadoPrograma.cs
│       ├── Cobertura.cs                 (Value Object abstracto + variantes)
│       ├── Dinero.cs                    (Value Object)
│       ├── NombrePrograma.cs            (Value Object)
│       ├── Cupo.cs
│       ├── DuracionEnPeriodos.cs
│       ├── Events/
│       │   ├── ProgramaDeBecaRegistrado.cs
│       │   ├── ProgramaDeBecaModificado.cs
│       │   └── CoordinadorDeProgramaAsignado.cs
│       └── Errors/ProgramaErrors.cs
├── Becas.Application/
│   └── Programas/
│       ├── Registrar/
│       │   ├── RegistrarProgramaCommand.cs
│       │   ├── RegistrarProgramaHandler.cs
│       │   ├── RegistrarProgramaValidator.cs
│       │   └── RegistrarProgramaDto.cs
│       ├── Modificar/
│       ├── CambiarCoordinador/
│       ├── Abstractions/                (Puertos)
│       └── Behaviors/                   (Decoradores de pipeline)
├── Becas.Infrastructure/
│   ├── Persistence/
│   │   ├── BecasDbContext.cs
│   │   ├── Configurations/
│   │   └── Repositories/
│   ├── Auditing/BitacoraWriter.cs
│   └── Notifications/
└── Becas.Api/
    └── Endpoints/ProgramasEndpoints.cs
```

#### 1.1 Capa de Dominio

**Responsabilidad:** reglas de negocio puras e invariantes.

- **Agregado raíz `ProgramaDeBeca`:** custodia el nombre, la cobertura, el cupo, la duración, el estado, el Coordinador responsable y la colección de `Aporte`. Es el único punto de entrada para modificar esos datos. Se perfila como el agregado que más adelante custodiará la reserva de presupuesto (HU-33).
- **Entidad `Aporte`:** inmutable tras su creación (RD-10). No expone setters ni operaciones de borrado.
- **Value Objects:** `Cobertura` (Total, Parcial con porcentaje 1–99, MontoFijo > 0), `Dinero`, `NombrePrograma`, `Cupo`, `DuracionEnPeriodos`.
- **Invariantes que protege el agregado:**
  1. Un programa tiene al menos un aporte con monto > 0.
  2. `PresupuestoTotal` es una propiedad **calculada** (suma de aportes); no tiene setter (RD-09).
  3. Cupo y duración son mayores que cero.
  4. Un programa Vigente solo admite agregar aportes y aumentar el cupo.
  5. El programa nace en estado `EnConfiguracion`.
- **Eventos de dominio:** `ProgramaDeBecaRegistrado`, `ProgramaDeBecaModificado`, `CoordinadorDeProgramaAsignado`.

#### 1.2 Capa de Aplicación

**Responsabilidad:** orquestar casos de uso, sin lógica de negocio propia.

- **Commands/Handlers:** `RegistrarProgramaCommand`, `ModificarProgramaCommand`, `CambiarCoordinadorCommand`.
- **Validación de entrada:** formato y campos obligatorios (FluentValidation). Las reglas de negocio viven en el dominio, no aquí.
- **Reglas que requieren datos externos** (unicidad de nombre, existencia del periodo, donante activo, rol del coordinador) se verifican mediante **puertos**.
- **Puertos (interfaces):**
  - `IProgramaRepository`
  - `IPeriodoAcademicoReader`
  - `IDonanteReader`
  - `IUsuarioReader`
  - `IBitacora`
  - `INotificador`
  - `IUnitOfWork`
  - `IReloj` (para fecha/hora en bitácora)
  - `IUsuarioActual` (actor y verificación en dos pasos)

#### 1.3 Capa de Infraestructura

**Responsabilidad:** detalles técnicos que implementan los puertos.

- **EF Core:** `BecasDbContext`, configuraciones por entidad, mapeo de Value Objects con `OwnsOne` / `HasConversion`.
- **Unicidad:** índice único compuesto `(PeriodoInicioId, NombreNormalizado)`. La base de datos es la última defensa ante concurrencia.
- **Repositorio:** `ProgramaRepository`.
- **Bitácora:** `BitacoraWriter` escribe en la misma transacción que el agregado.
- **Notificaciones:** adaptador de correo / bandeja interna con reintento en segundo plano.
- **Autorización:** política `RequiereDireccion2FA` en la API (RN-12).

#### 1.4 Capa API

Un endpoint `POST /api/programas` y `PUT /api/programas/{id}` y `PUT /api/programas/{id}/coordinador`. Los endpoints solo mapean HTTP ↔ Mediator; no contienen lógica.

---

### 2. Principios SOLID

| Principio | Aplicación en HU-26 |
|---|---|
| **S** – Responsabilidad única | El handler orquesta; el agregado decide; el validador valida formato; el repositorio persiste; la bitácora audita. |
| **O** – Abierto/cerrado | Un nuevo tipo de cobertura se añade con una nueva subclase de `Cobertura` sin tocar el agregado ni el cálculo existente. |
| **L** – Sustitución de Liskov | Todas las variantes de `Cobertura` cumplen el mismo contrato (`EsValida`, `Describir`) sin comportamientos sorpresa. |
| **I** – Segregación de interfaces | Puertos pequeños y específicos (`IDonanteReader` solo lee, `IBitacora` solo registra) en lugar de un repositorio genérico enorme. |
| **D** – Inversión de dependencias | La Aplicación define los puertos; la Infraestructura los implementa. Los handlers reciben interfaces por constructor y nunca instancian EF Core. |

#### 2.1 Inversión de Dependencias (DIP)

- El proyecto `Becas.Domain` **no** referencia EF Core, MediatR ni ASP.NET.
- El proyecto `Becas.Application` solo referencia `Becas.Domain`.
- `Becas.Infrastructure` referencia a Aplicación y Dominio, y se registra en el contenedor de DI en `Becas.Api`.
- Una prueba de arquitectura (NetArchTest o ArchUnitNET) **MUST** fallar si se viola esta dirección.

#### 2.2 Invariantes de Dominio

Las invariantes se protegen con **constructores privados + fábricas estáticas** que devuelven `Result<T>`, de modo que no pueda existir un `ProgramaDeBeca` en estado inválido. Los setters son privados y toda mutación pasa por métodos con nombre de negocio (`AgregarAporte`, `AumentarCupo`, `AsignarCoordinador`).

---

### 3. Patrones de Diseño

#### 3.1 Mediator (MediatR)

Desacopla el endpoint del caso de uso.

```csharp
public sealed record RegistrarProgramaCommand(
    string Nombre,
    string? Descripcion,
    Guid PeriodoInicioId,
    CoberturaDto Cobertura,
    int Cupo,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool ExigeCompromiso,
    Guid CoordinadorId,
    IReadOnlyList<AporteDto> Aportes) : IRequest<Result<ProgramaRegistradoDto>>;

app.MapPost("/api/programas", async (
    RegistrarProgramaCommand command, ISender sender) =>
{
    var result = await sender.Send(command);
    return result.IsSuccess
        ? Results.Created($"/api/programas/{result.Value.Id}", result.Value)
        : result.ToProblem();
}).RequireAuthorization("RequiereDireccion2FA");
```

#### 3.2 Strategy (tipos de cobertura)

Cada tipo de cobertura encapsula su validación y su cálculo de monto por periodo. El cálculo se usará en HU-34.

```csharp
public abstract record Cobertura
{
    public abstract Result Validar();
    public abstract Dinero CalcularMonto(Dinero costoMatricula);

    public static Cobertura Total() => new CoberturaTotal();
    public static Result<Cobertura> Parcial(int porcentaje) => /* 1..99 */;
    public static Result<Cobertura> MontoFijo(Dinero monto) => /* > 0 */;
}

public sealed record CoberturaTotal : Cobertura
{
    public override Result Validar() => Result.Success();
    public override Dinero CalcularMonto(Dinero costo) => costo;
}

public sealed record CoberturaParcial(int Porcentaje) : Cobertura
{
    public override Result Validar() =>
        Porcentaje is >= 1 and <= 99
            ? Result.Success()
            : Result.Failure(ProgramaErrors.PorcentajeInvalido);

    public override Dinero CalcularMonto(Dinero costo) =>
        costo.Multiplicar(Porcentaje / 100m);
}

public sealed record CoberturaMontoFijo(Dinero Monto) : Cobertura
{
    public override Result Validar() =>
        Monto.Valor > 0
            ? Result.Success()
            : Result.Failure(ProgramaErrors.MontoFijoInvalido);

    public override Dinero CalcularMonto(Dinero _) => Monto;
}
```

#### 3.3 Factory (Factory Method en el agregado)

Garantiza que el programa solo se crea válido y emite el evento de dominio.

```csharp
public sealed class ProgramaDeBeca : AggregateRoot
{
    private readonly List<Aporte> _aportes = new();

    public Guid Id { get; private set; }
    public NombrePrograma Nombre { get; private set; }
    public Guid PeriodoInicioId { get; private set; }
    public Cobertura Cobertura { get; private set; }
    public Cupo Cupo { get; private set; }
    public DuracionEnPeriodos Duracion { get; private set; }
    public Guid CoordinadorId { get; private set; }
    public EstadoPrograma Estado { get; private set; }
    public IReadOnlyCollection<Aporte> Aportes => _aportes;

    // RD-09: derivado, sin setter
    public Dinero PresupuestoTotal =>
        Dinero.Sumar(_aportes.Select(a => a.Monto));

    private ProgramaDeBeca() { }

    public static Result<ProgramaDeBeca> Registrar(
        NombrePrograma nombre,
        Guid periodoInicioId,
        Cobertura cobertura,
        Cupo cupo,
        DuracionEnPeriodos duracion,
        Guid coordinadorId,
        IEnumerable<NuevoAporte> aportes,
        DateTimeOffset ahora)
    {
        var lista = aportes.ToList();
        if (lista.Count == 0 || lista.All(a => a.Monto.Valor <= 0))
            return Result.Failure<ProgramaDeBeca>(ProgramaErrors.SinAportes);

        var validacion = cobertura.Validar();
        if (validacion.IsFailure)
            return Result.Failure<ProgramaDeBeca>(validacion.Error);

        var programa = new ProgramaDeBeca
        {
            Id = Guid.NewGuid(),
            Nombre = nombre,
            PeriodoInicioId = periodoInicioId,
            Cobertura = cobertura,
            Cupo = cupo,
            Duracion = duracion,
            CoordinadorId = coordinadorId,
            Estado = EstadoPrograma.EnConfiguracion
        };

        foreach (var a in lista)
            programa._aportes.Add(Aporte.Crear(programa.Id, a.DonanteId, a.Monto, ahora));

        programa.Raise(new ProgramaDeBecaRegistrado(programa.Id, coordinadorId, ahora));
        return programa;
    }

    public Result AumentarCupo(Cupo nuevo)
    {
        if (nuevo.Valor <= Cupo.Valor)
            return Result.Failure(ProgramaErrors.CupoNoAumenta);
        Cupo = nuevo;
        return Result.Success();
    }

    public Result AsignarCoordinador(Guid nuevoCoordinadorId, DateTimeOffset ahora)
    {
        if (nuevoCoordinadorId == CoordinadorId)
            return Result.Success();
        var anterior = CoordinadorId;
        CoordinadorId = nuevoCoordinadorId;
        Raise(new CoordinadorDeProgramaAsignado(Id, anterior, nuevoCoordinadorId, ahora));
        return Result.Success();
    }
}
```

#### 3.4 Decorator (Pipeline Behaviors de MediatR)

Las preocupaciones transversales envuelven el caso de uso sin ensuciarlo: validación, autorización, transacción y bitácora.

```csharp
public sealed class TransaccionBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand
{
    private readonly IUnitOfWork _uow;
    public TransaccionBehavior(IUnitOfWork uow) => _uow = uow;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        await using var tx = await _uow.BeginAsync(ct);
        var response = await next();
        await tx.CommitAsync(ct);          // todo o nada (RN-03)
        return response;
    }
}
```

Orden del pipeline: `Autorizacion → Validacion → Transaccion → Handler`.

#### 3.5 Handler del caso de uso (sin lógica de negocio)

```csharp
internal sealed class RegistrarProgramaHandler
    : IRequestHandler<RegistrarProgramaCommand, Result<ProgramaRegistradoDto>>
{
    private readonly IProgramaRepository _programas;
    private readonly IPeriodoAcademicoReader _periodos;
    private readonly IDonanteReader _donantes;
    private readonly IUsuarioReader _usuarios;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;

    // constructor omitido

    public async Task<Result<ProgramaRegistradoDto>> Handle(
        RegistrarProgramaCommand cmd, CancellationToken ct)
    {
        if (!await _periodos.ExisteAsync(cmd.PeriodoInicioId, ct))
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.PeriodoInexistente);

        if (!await _usuarios.EsCoordinadorAsync(cmd.CoordinadorId, ct))
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.CoordinadorInvalido);

        if (await _programas.ExisteNombreAsync(cmd.PeriodoInicioId, cmd.Nombre, ct))
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.NombreRepetido);

        var inactivos = await _donantes.ObtenerInactivosAsync(
            cmd.Aportes.Select(a => a.DonanteId), ct);
        if (inactivos.Any())
            return Result.Failure<ProgramaRegistradoDto>(ProgramaErrors.DonanteInactivo);

        // construcción de value objects y llamada a la fábrica del dominio
        var programa = ProgramaFactoryMapper.Crear(cmd, _reloj.Ahora);
        if (programa.IsFailure)
            return Result.Failure<ProgramaRegistradoDto>(programa.Error);

        await _programas.AgregarAsync(programa.Value, ct);
        return ProgramaRegistradoDto.Desde(programa.Value);
    }
}
```

Los eventos de dominio se despachan tras el commit: un manejador escribe `BitacoraEntry` (actor, fecha, hora, justificación) y otro notifica al Coordinador. La bitácora se persiste en la misma transacción.

---

## Risks / Trade-offs

| Decisión | Motivo |
|---|---|
| Unicidad verificada en la aplicación **y** con índice único | La verificación da un mensaje claro; el índice garantiza consistencia bajo concurrencia. |
| `PresupuestoTotal` calculado, no persistido como columna editable | Cumple RD-09. Si se requiere para consultas, se mapea como columna calculada de solo lectura. |
| Eventos de dominio + bitácora en la misma transacción | Cumple RN-03 sin riesgo de registrar una decisión que no ocurrió. |
| Notificación fuera de la transacción con reintento | Una falla de correo no debe deshacer un registro válido. |
| `Cobertura` como jerarquía Strategy | HU-34 reutilizará `CalcularMonto` para la oferta. |
| Aportes iniciales creados por el agregado | Una sola operación atómica; HU-29 amplía el flujo con aportes posteriores. |

**Riesgos abiertos para confirmar con el equipo:**

1. Comparación de nombres: se propone ignorar mayúsculas y espacios sobrantes.
2. Moneda: el documento no define moneda; se asume una moneda única de la Fundación.
3. Si el programa Vigente puede reducir el cupo: el documento solo permite aumentarlo.


## Estado real de la implementación (al archivar, 2026-11-22)

Diferencias entre este diseño y el código entregado, registradas como deuda técnica en `docs/ddd/area-3/19-decisiones-y-supuestos.md` y corregidas en la HU-29:

| Diseño | Implementado |
|---|---|
| Minimal API `ProgramasEndpoints.cs` | `ProgramasDeBecaController` (MVC) con las mismas rutas y la política `RequiereDireccion2FA` |
| PostgreSQL con migración revisada (tarea 3.1.4) | SQLite con `EnsureCreated`; **no hay migraciones** |
| Eventos despachados tras el commit a manejadores de bitácora | Cada handler escribe la bitácora con `IBitacora` dentro de la transacción; los manejadores de eventos existen pero no se publican |
| Notificación con reintento en segundo plano | Reintento en proceso (3 intentos) en `NotificadorAdapter`, sin outbox |
| Umbral de cobertura como puerta de CI (tarea 3.4.2) | Cobertura medida localmente con coverlet; el repositorio no tiene CI |
