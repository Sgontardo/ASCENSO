using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Revisar;

// ── Aprobar (CA-28.1) ─────────────────────────────────────────────────────────

/// <summary>
/// HU-28: la Dirección aprueba un programa Pendiente de aprobación sobre la versión que revisó.
/// El cuerpo no incluye el estado destino: lo decide el agregado.
/// </summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.AprobarProgramas)]
public sealed record AprobarProgramaCommand(Guid ProgramaId, int VersionRevisada, string? Comentario)
    : IRequest<Result>, ICommand, IOperacionDelPrograma;

public sealed class AprobarProgramaHandler : IRequestHandler<AprobarProgramaCommand, Result>
{
    private const string JustificacionEstandar = "Aprobación de la configuración del programa por la Dirección (HU-28).";

    private readonly IProgramaRepository _programas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public AprobarProgramaHandler(IProgramaRepository programas, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _programas = programas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(AprobarProgramaCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa is null)
            return Result.Failure(ProgramaErrors.NoEncontrado);

        var aprobado = programa.Aprobar(_actual.UsuarioId, cmd.VersionRevisada, cmd.Comentario, _reloj.Ahora);
        if (aprobado.EsFallo)
            return aprobado;

        // RN-03: ProgramaDeBecaAprobado → bitácora (misma transacción) y aviso al Coordinador (fuera de la decisión).
        var justificacion = string.IsNullOrWhiteSpace(cmd.Comentario) ? JustificacionEstandar : cmd.Comentario.Trim();
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa, justificacion, ct);
        return Result.Success();
    }
}

public sealed class AprobarProgramaValidator : AbstractValidator<AprobarProgramaCommand>
{
    public AprobarProgramaValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("El programa es obligatorio.");
        RuleFor(c => c.VersionRevisada).GreaterThan(0).WithMessage("Hay que indicar la versión revisada del programa.");
        RuleFor(c => c.Comentario).MaximumLength(Observaciones.LargoMaximo)
            .WithMessage("El comentario no puede superar 2.000 caracteres.");
    }
}

// ── Devolver (CA-28.2, CA-28.3) ───────────────────────────────────────────────

/// <summary>HU-28 FA-1: la Dirección devuelve el programa con observaciones obligatorias.</summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.AprobarProgramas)]
public sealed record DevolverProgramaCommand(Guid ProgramaId, int VersionRevisada, string? Observaciones)
    : IRequest<Result>, ICommand, IOperacionDelPrograma;

public sealed class DevolverProgramaHandler : IRequestHandler<DevolverProgramaCommand, Result>
{
    private readonly IProgramaRepository _programas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public DevolverProgramaHandler(IProgramaRepository programas, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _programas = programas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(DevolverProgramaCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa is null)
            return Result.Failure(ProgramaErrors.NoEncontrado);

        // CA-28.3 / FA-2: el VO rechaza observaciones vacías o largas con su propio código.
        var observaciones = Observaciones.Crear(cmd.Observaciones);
        if (observaciones.EsFallo)
            return Result.Failure(observaciones.Error);

        var devuelto = programa.Devolver(_actual.UsuarioId, cmd.VersionRevisada, observaciones.Valor, _reloj.Ahora);
        if (devuelto.EsFallo)
            return devuelto;

        // RN-03: en la devolución, la justificación de la bitácora son las observaciones (spec §5).
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa, observaciones.Valor.Valor, ct);
        return Result.Success();
    }
}

/// <summary>
/// Formato del comando. Las observaciones las valida el VO <see cref="Observaciones"/> para que el error
/// llegue con su código (<c>Revision.ObservacionesRequeridas</c>), como exige CA-28.3.
/// </summary>
public sealed class DevolverProgramaValidator : AbstractValidator<DevolverProgramaCommand>
{
    public DevolverProgramaValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("El programa es obligatorio.");
        RuleFor(c => c.VersionRevisada).GreaterThan(0).WithMessage("Hay que indicar la versión revisada del programa.");
    }
}
