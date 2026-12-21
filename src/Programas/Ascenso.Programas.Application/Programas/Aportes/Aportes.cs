using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Aportes;

// ── Puerto de lectura (CQRS) ────────────────────────────────────────────────────

public sealed record CriterioDeAportes(Guid? DonanteId, Guid? ProgramaId, Guid? PeriodoAcademicoId);

public sealed record AjusteDto(Guid AjusteId, decimal Monto, string Justificacion, DateTimeOffset RegistradoEn);

/// <summary>Aporte con sus ajustes y su neto (CA-29.3). Sin entidades de dominio.</summary>
public sealed record AporteConAjustesDto(
    Guid AporteId,
    Guid ProgramaId,
    string NombrePrograma,
    Guid DonanteId,
    string? NombreDonante,
    Guid PeriodoAcademicoId,
    decimal Monto,
    DateTimeOffset FechaDelAporte,
    string ReferenciaDelAcuerdo,
    IReadOnlyList<AjusteDto> Ajustes,
    decimal Neto);

/// <summary>HU-29 (CA-29.3): lectura de aportes por donante, por programa y por periodo, con sus ajustes.</summary>
public interface IAportesReader
{
    Task<IReadOnlyList<AporteConAjustesDto>> ObtenerAsync(CriterioDeAportes criterio, CancellationToken ct = default);
}

// ── Registrar aporte (CA-29.2, FA-2, FA-3, FA-5) ────────────────────────────────

public sealed record AporteNuevoDto(Guid AporteId, Guid ProgramaId, decimal PresupuestoTotal);

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record RegistrarAporteCommand(
    Guid ProgramaId,
    Guid DonanteId,
    Guid PeriodoAcademicoId,
    decimal Monto,
    DateTimeOffset? FechaDelAporte,
    string? ReferenciaDelAcuerdo) : IRequest<Result<AporteNuevoDto>>, ICommand, IOperacionDelPrograma;

public sealed class RegistrarAporteHandler : IRequestHandler<RegistrarAporteCommand, Result<AporteNuevoDto>>
{
    private readonly IProgramaRepository _programas;
    private readonly IDonanteRepository _donantes;
    private readonly IPeriodoAcademicoReader _periodos;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RegistrarAporteHandler(IProgramaRepository programas, IDonanteRepository donantes, IPeriodoAcademicoReader periodos,
        IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _programas = programas;
        _donantes = donantes;
        _periodos = periodos;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<AporteNuevoDto>> Handle(RegistrarAporteCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa is null) return Result.Failure<AporteNuevoDto>(ProgramaErrors.NoEncontrado);

        if (!await _periodos.ExisteAsync(cmd.PeriodoAcademicoId, ct))
            return Result.Failure<AporteNuevoDto>(ProgramaErrors.PeriodoInexistente);

        // INV-DON-03: solo un donante registrado y Activo aporta (FA-5).
        var donante = await _donantes.ObtenerPorIdAsync(cmd.DonanteId, ct);
        if (donante is null) return Result.Failure<AporteNuevoDto>(ProgramaErrors.DonanteNoRegistrado);
        if (!donante.PuedeAportar) return Result.Failure<AporteNuevoDto>(DonanteErrors.Inactivo);

        var monto = Dinero.Crear(cmd.Monto);
        if (monto.EsFallo) return Result.Failure<AporteNuevoDto>(monto.Error);

        var registrado = programa.RegistrarAporte(
            new NuevoAporte(cmd.DonanteId, monto.Valor, cmd.PeriodoAcademicoId, cmd.FechaDelAporte, cmd.ReferenciaDelAcuerdo),
            _actual.UsuarioId, _reloj.Ahora);
        if (registrado.EsFallo) return Result.Failure<AporteNuevoDto>(registrado.Error);

        var aporte = programa.Aportes.Last();
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa,
            $"Aporte del donante según el acuerdo {aporte.ReferenciaDelAcuerdo} (HU-29).", ct);
        return Result.Success(new AporteNuevoDto(aporte.Id, programa.Id, programa.PresupuestoTotal.Valor));
    }
}

public sealed class RegistrarAporteValidator : AbstractValidator<RegistrarAporteCommand>
{
    public RegistrarAporteValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("El programa es obligatorio.");
        RuleFor(c => c.DonanteId).NotEmpty().WithMessage("El donante es obligatorio.");
        RuleFor(c => c.PeriodoAcademicoId).NotEmpty().WithMessage("El periodo académico es obligatorio.");
        RuleFor(c => c.Monto).GreaterThan(0).WithMessage("El monto debe ser mayor que cero.")
            .LessThanOrEqualTo(999_999_999.99m).WithMessage("El monto supera el máximo permitido.");
        RuleFor(c => c.FechaDelAporte).NotNull().WithMessage("La fecha del aporte es obligatoria.");
        RuleFor(c => c.ReferenciaDelAcuerdo).NotEmpty().WithMessage("La referencia del acuerdo es obligatoria.")
            .MaximumLength(Aporte.LargoMaximoDeReferencia).WithMessage("La referencia no puede superar 200 caracteres.");
    }
}

// ── Registrar ajuste (FA-4, CA-29.5) ────────────────────────────────────────────

public sealed record AjusteRegistradoDto(Guid AjusteId, Guid ProgramaId, decimal PresupuestoTotal);

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record RegistrarAjusteDeAporteCommand(Guid ProgramaId, Guid AporteId, decimal Monto, string? Justificacion)
    : IRequest<Result<AjusteRegistradoDto>>, ICommand, IOperacionDelPrograma;

public sealed class RegistrarAjusteDeAporteHandler : IRequestHandler<RegistrarAjusteDeAporteCommand, Result<AjusteRegistradoDto>>
{
    private readonly IProgramaRepository _programas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public RegistrarAjusteDeAporteHandler(IProgramaRepository programas, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _programas = programas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<AjusteRegistradoDto>> Handle(RegistrarAjusteDeAporteCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa is null) return Result.Failure<AjusteRegistradoDto>(ProgramaErrors.NoEncontrado);

        var monto = MontoDeAjuste.Crear(cmd.Monto);
        if (monto.EsFallo) return Result.Failure<AjusteRegistradoDto>(monto.Error);

        var justificacion = Justificacion.Crear(cmd.Justificacion);
        if (justificacion.EsFallo) return Result.Failure<AjusteRegistradoDto>(justificacion.Error);

        var ajustado = programa.RegistrarAjuste(cmd.AporteId, monto.Valor, justificacion.Valor, _actual.UsuarioId, _reloj.Ahora);
        if (ajustado.EsFallo) return Result.Failure<AjusteRegistradoDto>(ajustado.Error);

        var ajuste = programa.Ajustes.Last();
        // RN-03: la justificación de la bitácora es la del ajuste.
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa, justificacion.Valor.Valor, ct);
        return Result.Success(new AjusteRegistradoDto(ajuste.Id, programa.Id, programa.PresupuestoTotal.Valor));
    }
}

public sealed class RegistrarAjusteDeAporteValidator : AbstractValidator<RegistrarAjusteDeAporteCommand>
{
    public RegistrarAjusteDeAporteValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("El programa es obligatorio.");
        RuleFor(c => c.AporteId).NotEmpty().WithMessage("El aporte que se corrige es obligatorio.");
        RuleFor(c => c.Monto).NotEqual(0m).WithMessage("El monto del ajuste debe ser distinto de cero.");
        RuleFor(c => c.Justificacion).NotEmpty().WithMessage("La justificación es obligatoria.");
    }
}

// ── Consulta (CA-29.3) ──────────────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record ObtenerAportesQuery(Guid? DonanteId, Guid? ProgramaId, Guid? PeriodoAcademicoId)
    : IRequest<Result<IReadOnlyList<AporteConAjustesDto>>>;

public sealed class ObtenerAportesHandler : IRequestHandler<ObtenerAportesQuery, Result<IReadOnlyList<AporteConAjustesDto>>>
{
    private readonly IAportesReader _aportes;

    public ObtenerAportesHandler(IAportesReader aportes) => _aportes = aportes;

    public async Task<Result<IReadOnlyList<AporteConAjustesDto>>> Handle(ObtenerAportesQuery query, CancellationToken ct)
        => Result.Success(await _aportes.ObtenerAsync(
            new CriterioDeAportes(query.DonanteId, query.ProgramaId, query.PeriodoAcademicoId), ct));
}

public sealed class ObtenerAportesValidator : AbstractValidator<ObtenerAportesQuery>
{
    public ObtenerAportesValidator()
    {
        RuleFor(q => q).Must(q => q.DonanteId is not null || q.ProgramaId is not null || q.PeriodoAcademicoId is not null)
            .WithName("Criterio")
            .WithMessage("Indique al menos un criterio: donante, programa o periodo académico.");
    }
}
