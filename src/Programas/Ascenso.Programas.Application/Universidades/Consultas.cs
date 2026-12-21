using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using MediatR;

namespace Ascenso.Programas.Application.Universidades;

// ── Consultas de la Dirección ───────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios, PermisosDeProgramas.ConfigurarProgramas)]
public sealed record BuscarUniversidadesAliadasQuery(string? Texto) : IRequest<Result<IReadOnlyList<UniversidadResumenDto>>>;

public sealed class BuscarUniversidadesAliadasHandler : IRequestHandler<BuscarUniversidadesAliadasQuery, Result<IReadOnlyList<UniversidadResumenDto>>>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IReloj _reloj;

    public BuscarUniversidadesAliadasHandler(IUniversidadAliadaRepository universidades, IReloj reloj)
    {
        _universidades = universidades;
        _reloj = reloj;
    }

    public async Task<Result<IReadOnlyList<UniversidadResumenDto>>> Handle(BuscarUniversidadesAliadasQuery query, CancellationToken ct)
    {
        var hoy = FechaDeCaracas.De(_reloj.Ahora);
        var encontradas = await _universidades.BuscarAsync(query.Texto, ct);
        return Result.Success<IReadOnlyList<UniversidadResumenDto>>(encontradas
            .Select(u => new UniversidadResumenDto(u.Id, u.Nombre.Valor, u.Identificacion.Valor,
                u.ConvenioVigente?.Estado.ToString() ?? EstadoConvenio.Vencido.ToString(), u.EstaDisponibleEn(hoy)))
            .ToList());
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion, TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios, PermisosDeProgramas.ConfigurarProgramas)]
public sealed record ObtenerUniversidadAliadaQuery(Guid UniversidadId) : IRequest<Result<UniversidadDetalleDto>>;

public sealed class ObtenerUniversidadAliadaHandler : IRequestHandler<ObtenerUniversidadAliadaQuery, Result<UniversidadDetalleDto>>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IReloj _reloj;

    public ObtenerUniversidadAliadaHandler(IUniversidadAliadaRepository universidades, IReloj reloj)
    {
        _universidades = universidades;
        _reloj = reloj;
    }

    public async Task<Result<UniversidadDetalleDto>> Handle(ObtenerUniversidadAliadaQuery query, CancellationToken ct)
    {
        var universidad = await _universidades.ObtenerPorIdAsync(query.UniversidadId, ct);
        return universidad is null
            ? Result.Failure<UniversidadDetalleDto>(UniversidadErrors.NoEncontrada)
            : Result.Success(UniversidadDetalleDto.Desde(universidad, FechaDeCaracas.De(_reloj.Ahora)));
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios, PermisosDeProgramas.ConfigurarProgramas)]
public sealed record DocumentoDeConvenioQuery(Guid UniversidadId, Guid ConvenioId) : IRequest<Result<byte[]>>;

public sealed class DocumentoDeConvenioHandler(IUniversidadAliadaRepository universidades, IAlmacenDeDocumentos almacen)
    : IRequestHandler<DocumentoDeConvenioQuery, Result<byte[]>>
{
    private static readonly Error DocumentoNoEncontrado = new("Convenio.DocumentoNoEncontrado", "No se encontró el documento del convenio.");

    public async Task<Result<byte[]>> Handle(DocumentoDeConvenioQuery query, CancellationToken ct)
    {
        var universidad = await universidades.ObtenerPorIdAsync(query.UniversidadId, ct);
        if (universidad is null) return Result.Failure<byte[]>(UniversidadErrors.NoEncontrada);

        var convenio = universidad.Convenios.SingleOrDefault(c => c.Id == query.ConvenioId);
        if (convenio is null) return Result.Failure<byte[]>(DocumentoNoEncontrado);

        var contenido = await almacen.LeerAsync(convenio.Documento.Ruta, ct);
        return contenido is null ? Result.Failure<byte[]>(DocumentoNoEncontrado) : Result.Success(contenido);
    }
}

// ── Consultas para el Área 1 (contrato de su ConveniosHttpAdapter; design decisión 7) ──

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion, TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios, PermisosDeProgramas.ConfigurarProgramas)]
public sealed record UniversidadesConConvenioVigenteQuery : IRequest<Result<IReadOnlyList<UniversidadConConvenioVigenteDto>>>;

public sealed class UniversidadesConConvenioVigenteHandler
    : IRequestHandler<UniversidadesConConvenioVigenteQuery, Result<IReadOnlyList<UniversidadConConvenioVigenteDto>>>
{
    private readonly IUniversidadesElegiblesReader _lector;

    public UniversidadesConConvenioVigenteHandler(IUniversidadesElegiblesReader lector) => _lector = lector;

    public async Task<Result<IReadOnlyList<UniversidadConConvenioVigenteDto>>> Handle(UniversidadesConConvenioVigenteQuery query, CancellationToken ct)
        => Result.Success<IReadOnlyList<UniversidadConConvenioVigenteDto>>((await _lector.ObtenerAsync(ct))
            .Select(u => new UniversidadConConvenioVigenteDto(u.UniversidadId, u.Nombre, EstadoConvenio.Vigente.ToString()))
            .ToList());
}

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion, TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios, PermisosDeProgramas.ConfigurarProgramas)]
public sealed record CarrerasDeUniversidadQuery(Guid UniversidadId) : IRequest<Result<IReadOnlyList<CarreraElegibleDto>>>;

public sealed class CarrerasDeUniversidadHandler : IRequestHandler<CarrerasDeUniversidadQuery, Result<IReadOnlyList<CarreraElegibleDto>>>
{
    private readonly IUniversidadesElegiblesReader _lector;

    public CarrerasDeUniversidadHandler(IUniversidadesElegiblesReader lector) => _lector = lector;

    public async Task<Result<IReadOnlyList<CarreraElegibleDto>>> Handle(CarrerasDeUniversidadQuery query, CancellationToken ct)
    {
        var universidad = (await _lector.ObtenerAsync(ct)).SingleOrDefault(u => u.UniversidadId == query.UniversidadId);
        return universidad is null
            ? Result.Failure<IReadOnlyList<CarreraElegibleDto>>(UniversidadErrors.NoEncontrada)
            : Result.Success<IReadOnlyList<CarreraElegibleDto>>(universidad.Carreras.Select(c => new CarreraElegibleDto(c.CarreraId, c.Nombre)).ToList());
    }
}

// ── Vencimiento diario (paso 8, CA-30.4; actor Sistema) ─────────────────────────

/// <summary>El actor "Sistema" de los procesos programados (S-A3-05): sin persona ni 2FA.</summary>
public sealed class UsuarioSistema : IUsuarioActual
{
    public static readonly UsuarioSistema Instancia = new();
    public const string Rol = "Sistema";
    public Guid UsuarioId => Guid.Empty;
    string IUsuarioActual.Rol => Rol;
    public bool Tiene2FA => false;
}

/// <summary>
/// Vence los convenios cuya fecha de fin pasó (design decisión 6): una transacción por universidad, para que una
/// falla no detenga a las demás; si el proceso se interrumpe, la siguiente corrida retoma las que siguen Vigentes.
/// </summary>
public sealed class VencimientoDeConvenios
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IProgramasQueUsanUniversidad _programas;
    private readonly IUnitOfWork _uow;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public VencimientoDeConvenios(IUniversidadAliadaRepository universidades, IProgramasQueUsanUniversidad programas,
        IUnitOfWork uow, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _programas = programas;
        _uow = uow;
        _reloj = reloj;
        _publisher = publisher;
    }

    /// <summary>Devuelve cuántos convenios vencieron en esta corrida.</summary>
    public async Task<int> VencerCumplidosAsync(CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var vencidas = 0;
        foreach (var id in await _universidades.ObtenerIdsConConvenioVencidoAsync(FechaDeCaracas.De(ahora), ct))
        {
            await using var tx = await _uow.BeginAsync(ct);
            var universidad = await _universidades.ObtenerPorIdAsync(id, ct);
            if (universidad is null) continue;

            var programas = await _programas.ObtenerAsync(id, ct);
            universidad.VencerSiCorresponde(programas, ahora);
            if (universidad.EventosDominio.Count == 0) continue;

            await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, UsuarioSistema.Instancia, universidad,
                "Vencimiento automático del convenio al pasar su fecha de fin (HU-30 paso 8).", ct);
            await _uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            vencidas++;
        }

        return vencidas;
    }
}
