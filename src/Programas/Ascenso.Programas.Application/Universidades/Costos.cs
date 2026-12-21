using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Domain.Universidades.Events;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Universidades;

/// <summary>
/// HU-31 (CA-31.4, RD-10): ¿el costo de esa carrera y periodo ya se usó en una oferta, renovación o desembolso?
/// Lo responden las ofertas emitidas con matrícula y las constancias de otros cálculos.
/// </summary>
public interface IUsoDeCostosDeMatricula
{
    Task<bool> SeUsoAsync(Guid universidadId, Guid carreraId, Guid periodoAcademicoId, CancellationToken ct = default);
}

public sealed record CostoDeCarreraDto(Guid CarreraId, decimal Monto);

public sealed record CorreccionDeCostoDto(decimal MontoAnterior, decimal MontoNuevo, string Justificacion, Guid RegistradoPor, DateTimeOffset RegistradoEn);
public sealed record CostoDelPeriodoDto(Guid PeriodoAcademicoId, decimal Monto, DateTimeOffset RegistradoEn, IReadOnlyList<CorreccionDeCostoDto> Correcciones);
public sealed record HistorialDeCostosDeCarreraDto(Guid CarreraId, string Nombre, bool Activa, IReadOnlyList<CostoDelPeriodoDto> Costos);

// ── Registrar costos de un periodo (HU-31 pasos 1–5, CA-31.1, FA-2) ─────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record RegistrarCostosDeMatriculaCommand(Guid UniversidadId, Guid PeriodoAcademicoId, IReadOnlyList<CostoDeCarreraDto> Costos)
    : IRequest<Result>, ICommand;

public sealed class RegistrarCostosDeMatriculaHandler : IRequestHandler<RegistrarCostosDeMatriculaCommand, Result>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IPeriodoAcademicoReader _periodos;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RegistrarCostosDeMatriculaHandler(IUniversidadAliadaRepository universidades, IPeriodoAcademicoReader periodos,
        IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _periodos = periodos;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(RegistrarCostosDeMatriculaCommand cmd, CancellationToken ct)
    {
        if (cmd.Costos is not { Count: > 0 }) return Result.Failure(CostoErrors.SinCostos);

        var costos = new List<CostoNuevo>();
        foreach (var dto in cmd.Costos)
        {
            var monto = Dinero.Crear(dto.Monto);
            if (monto.EsFallo) return Result.Failure(CostoErrors.MontoInvalidoEn(dto.CarreraId));
            costos.Add(new CostoNuevo(dto.CarreraId, monto.Valor));
        }

        var universidad = await _universidades.ObtenerPorIdAsync(cmd.UniversidadId, ct);
        if (universidad is null) return Result.Failure(UniversidadErrors.NoEncontrada);
        if (cmd.PeriodoAcademicoId != Guid.Empty && !await _periodos.ExisteAsync(cmd.PeriodoAcademicoId, ct))
            return Result.Failure(ProgramaErrors.PeriodoInexistente);                                          // paso 1

        var registrados = universidad.RegistrarCostos(cmd.PeriodoAcademicoId, costos, _actual.UsuarioId, _reloj.Ahora);
        if (registrados.EsFallo) return registrados;

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, universidad,
            "Registro de costos de matrícula del periodo (HU-31).", ct);
        return Result.Success();
    }
}

public sealed class RegistrarCostosDeMatriculaValidator : AbstractValidator<RegistrarCostosDeMatriculaCommand>
{
    public RegistrarCostosDeMatriculaValidator()
    {
        RuleFor(c => c.PeriodoAcademicoId).NotEmpty().WithMessage("El periodo académico es obligatorio.");
        RuleFor(c => c.Costos).NotEmpty().WithMessage("Indique al menos un costo de matrícula.");
    }
}

// ── Corregir un costo no usado (HU-31 FA-1, CA-31.4) ────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios)]
public sealed record CorregirCostoDeMatriculaCommand(Guid UniversidadId, Guid CarreraId, Guid PeriodoAcademicoId, decimal Monto, string Justificacion)
    : IRequest<Result>, ICommand;

public sealed class CorregirCostoDeMatriculaHandler : IRequestHandler<CorregirCostoDeMatriculaCommand, Result>
{
    private readonly IUniversidadAliadaRepository _universidades;
    private readonly IUsoDeCostosDeMatricula _usos;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public CorregirCostoDeMatriculaHandler(IUniversidadAliadaRepository universidades, IUsoDeCostosDeMatricula usos,
        IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _universidades = universidades;
        _usos = usos;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(CorregirCostoDeMatriculaCommand cmd, CancellationToken ct)
    {
        var justificacion = Justificacion.Crear(cmd.Justificacion);
        if (justificacion.EsFallo) return Result.Failure(CostoErrors.JustificacionInvalida);
        var monto = Dinero.Crear(cmd.Monto);
        if (monto.EsFallo) return Result.Failure(CostoErrors.MontoInvalidoEn(cmd.CarreraId));

        var universidad = await _universidades.ObtenerParaCostoAsync(cmd.UniversidadId, ct);
        if (universidad is null) return Result.Failure(UniversidadErrors.NoEncontrada);

        var yaSeUso = await _usos.SeUsoAsync(cmd.UniversidadId, cmd.CarreraId, cmd.PeriodoAcademicoId, ct);   // CA-31.4
        var corregido = universidad.CorregirCosto(cmd.CarreraId, cmd.PeriodoAcademicoId, monto.Valor, justificacion.Valor,
            yaSeUso, _actual.UsuarioId, _reloj.Ahora);
        if (corregido.EsFallo) return corregido;

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, universidad, justificacion.Valor.Valor, ct);
        return Result.Success();
    }
}

public sealed class CorregirCostoDeMatriculaValidator : AbstractValidator<CorregirCostoDeMatriculaCommand>
{
    public CorregirCostoDeMatriculaValidator()
    {
        RuleFor(c => c.Justificacion).NotEmpty().WithMessage("La corrección de un costo exige una justificación.");
    }
}

// ── Historial de costos (HU-31 CA-31.2: cada periodo con su valor y sus correcciones) ──

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion, TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.RegistrarConvenios, PermisosDeProgramas.ConfigurarProgramas)]
public sealed record HistorialDeCostosQuery(Guid UniversidadId) : IRequest<Result<IReadOnlyList<HistorialDeCostosDeCarreraDto>>>;

public sealed class HistorialDeCostosHandler : IRequestHandler<HistorialDeCostosQuery, Result<IReadOnlyList<HistorialDeCostosDeCarreraDto>>>
{
    private readonly IUniversidadAliadaRepository _universidades;

    public HistorialDeCostosHandler(IUniversidadAliadaRepository universidades) => _universidades = universidades;

    public async Task<Result<IReadOnlyList<HistorialDeCostosDeCarreraDto>>> Handle(HistorialDeCostosQuery query, CancellationToken ct)
    {
        var universidad = await _universidades.ObtenerPorIdAsync(query.UniversidadId, ct);
        if (universidad is null) return Result.Failure<IReadOnlyList<HistorialDeCostosDeCarreraDto>>(UniversidadErrors.NoEncontrada);

        var historial = universidad.Carreras
            .OrderBy(c => c.Nombre.Valor)
            .Select(carrera => new HistorialDeCostosDeCarreraDto(carrera.Id, carrera.Nombre.Valor, carrera.EstaActiva,
                universidad.Costos.Where(c => c.CarreraId == carrera.Id).OrderBy(c => c.RegistradoEn)
                    .Select(c => new CostoDelPeriodoDto(c.PeriodoAcademicoId, c.Monto.Valor, c.RegistradoEn,
                        c.Correcciones.OrderBy(k => k.RegistradoEn)
                            .Select(k => new CorreccionDeCostoDto(k.MontoAnterior.Valor, k.MontoNuevo.Valor, k.Justificacion.Valor, k.RegistradoPor, k.RegistradoEn))
                            .ToList()))
                    .ToList()))
            .ToList();
        return Result.Success<IReadOnlyList<HistorialDeCostosDeCarreraDto>>(historial);
    }
}

// ── Bitácora (RN-03) ────────────────────────────────────────────────────────────

public sealed class CostoDeMatriculaRegistradoBitacoraHandler(IBitacora bitacora) : BitacoraDeUniversidad<CostoDeMatriculaRegistrado>(bitacora)
{
    protected override Guid UniversidadDe(CostoDeMatriculaRegistrado e) => e.UniversidadId;
    protected override object Datos(CostoDeMatriculaRegistrado e) => new { e.PeriodoAcademicoId, e.Costos };
}

public sealed class CostoDeMatriculaCorregidoBitacoraHandler(IBitacora bitacora) : BitacoraDeUniversidad<CostoDeMatriculaCorregido>(bitacora)
{
    protected override Guid UniversidadDe(CostoDeMatriculaCorregido e) => e.UniversidadId;
    protected override object Datos(CostoDeMatriculaCorregido e) => new { e.CarreraId, e.PeriodoAcademicoId, e.MontoAnterior, e.MontoNuevo };
    protected override string? JustificacionDe(CostoDeMatriculaCorregido e, string? deLaOperacion) => e.Justificacion;
}
