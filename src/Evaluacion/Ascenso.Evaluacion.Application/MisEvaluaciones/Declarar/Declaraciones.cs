using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

// ── Declarar sin conflicto (HU-17 pasos 3 y 4, CA-17.2) ─────────────────────────────────────────

/// <summary>El evaluador declara que no tiene conflicto de interés con el postulante; luego puede ver el expediente.</summary>
public sealed record DeclararSinConflicto(Guid EvaluacionId) : IRequest<Result<DeclaracionRegistradaDto>>, IComando;

public sealed class DeclararSinConflictoValidator : AbstractValidator<DeclararSinConflicto>
{
    public DeclararSinConflictoValidator() =>
        RuleFor(c => c.EvaluacionId).NotEmpty().WithMessage("Debe indicar la evaluación.");
}

public sealed class DeclararSinConflictoHandler : IRequestHandler<DeclararSinConflicto, Result<DeclaracionRegistradaDto>>
{
    private readonly EvaluacionDelUsuario _evaluaciones;
    private readonly IReloj _reloj;

    public DeclararSinConflictoHandler(
        IEvaluacionRepository evaluaciones, ICicloDeEvaluacionRepository ciclos, IUsuarioActual usuario, IReloj reloj)
    {
        _evaluaciones = new EvaluacionDelUsuario(evaluaciones, ciclos, usuario);
        _reloj = reloj;
    }

    public async Task<Result<DeclaracionRegistradaDto>> Handle(DeclararSinConflicto c, CancellationToken ct)
    {
        var propia = await _evaluaciones.Obtener(c.EvaluacionId, ct);
        if (propia.EsFallo)
            return propia.Error;
        var (evaluacion, periodo) = propia.Valor;

        var resultado = evaluacion.DeclararSinConflicto(periodo, _reloj.Ahora);
        return resultado.EsFallo ? resultado.Error : EvaluacionDelUsuario.Dto(evaluacion);
    }
}

// ── Declarar conflicto de interés (HU-17 FA-1, FA-2, FA-3, CA-17.3, CA-17.4) ───────────────────

/// <summary>
/// El evaluador declara conflicto de interés con su causa y una explicación (obligatoria para cualquier causa, RD-59).
/// La evaluación queda Anulada y el Coordinador recibe la alerta de reasignación (RD-61). No se puede deshacer (RD-58).
/// </summary>
public sealed record DeclararConflictoDeInteres(Guid EvaluacionId, string? Causa, string? Explicacion)
    : IRequest<Result<DeclaracionRegistradaDto>>, IComando;

/// <summary>Forma de la solicitud (400). La explicación vacía la decide el negocio (422, FA-3).</summary>
public sealed class DeclararConflictoDeInteresValidator : AbstractValidator<DeclararConflictoDeInteres>
{
    public const int LargoMaximoDeLaExplicacion = 1000;

    public DeclararConflictoDeInteresValidator()
    {
        RuleFor(c => c.EvaluacionId).NotEmpty().WithMessage("Debe indicar la evaluación.");
        RuleFor(c => c.Causa).Must(causa => Causas.Interpretar(causa) is not null)
            .WithMessage($"La causa debe ser una de: {string.Join(", ", Enum.GetNames<CausaDeConflicto>())}.");
        RuleFor(c => c.Explicacion).MaximumLength(LargoMaximoDeLaExplicacion)
            .WithMessage($"La explicación admite hasta {LargoMaximoDeLaExplicacion} caracteres.");
    }
}

public sealed class DeclararConflictoDeInteresHandler
    : IRequestHandler<DeclararConflictoDeInteres, Result<DeclaracionRegistradaDto>>
{
    private readonly EvaluacionDelUsuario _evaluaciones;
    private readonly IReloj _reloj;

    public DeclararConflictoDeInteresHandler(
        IEvaluacionRepository evaluaciones, ICicloDeEvaluacionRepository ciclos, IUsuarioActual usuario, IReloj reloj)
    {
        _evaluaciones = new EvaluacionDelUsuario(evaluaciones, ciclos, usuario);
        _reloj = reloj;
    }

    public async Task<Result<DeclaracionRegistradaDto>> Handle(DeclararConflictoDeInteres c, CancellationToken ct)
    {
        var propia = await _evaluaciones.Obtener(c.EvaluacionId, ct);
        if (propia.EsFallo)
            return propia.Error;
        var (evaluacion, periodo) = propia.Valor;

        var explicacion = Justificacion.Crear(c.Explicacion);
        if (explicacion.EsFallo)
            return EvaluacionErrors.ExplicacionRequerida;

        var resultado = evaluacion.DeclararConflicto(
            Causas.Interpretar(c.Causa)!.Value, explicacion.Valor, periodo, _reloj.Ahora);
        return resultado.EsFallo ? resultado.Error : EvaluacionDelUsuario.Dto(evaluacion);
    }
}

/// <summary>Causa de la solicitud por su nombre, sin distinguir mayúsculas; no acepta números.</summary>
internal static class Causas
{
    public static CausaDeConflicto? Interpretar(string? causa) =>
        !string.IsNullOrWhiteSpace(causa) && !int.TryParse(causa, out _) &&
        Enum.TryParse<CausaDeConflicto>(causa.Trim(), ignoreCase: true, out var valor) && Enum.IsDefined(valor)
            ? valor
            : null;
}

/// <summary>
/// Carga la evaluación solo si es del usuario actual (RD-56): si no existe o es de otro evaluador responde
/// <see cref="EvaluacionErrors.NoEncontrado"/>, sin distinguir los casos. Junto con ella, el periodo de revisión de su ciclo.
/// </summary>
internal sealed class EvaluacionDelUsuario
{
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IUsuarioActual _usuario;

    public EvaluacionDelUsuario(
        IEvaluacionRepository evaluaciones, ICicloDeEvaluacionRepository ciclos, IUsuarioActual usuario)
    {
        _evaluaciones = evaluaciones;
        _ciclos = ciclos;
        _usuario = usuario;
    }

    public async Task<Result<(Evaluacion Evaluacion, PeriodoDeRevision Periodo)>> Obtener(
        Guid evaluacionId, CancellationToken ct)
    {
        var evaluacion = await _evaluaciones.ObtenerPorId(new EvaluacionId(evaluacionId), ct);
        if (evaluacion is null || evaluacion.EvaluadorId != _usuario.Id)
            return EvaluacionErrors.NoEncontrado;

        // La HU-19 leerá el ciclo con FOR SHARE para no cruzarse con el cierre (decisión 48 de 18).
        var ciclo = await _ciclos.Obtener(evaluacion.CicloId, ct);
        return (evaluacion, ciclo?.Periodo ?? PeriodoDeRevision.NoIniciado());
    }

    public static DeclaracionRegistradaDto Dto(Evaluacion evaluacion) => new(
        evaluacion.Id.Valor,
        evaluacion.Estado.ToString(),
        EstadoDeLaDeclaracion.Desde(evaluacion.Declaracion?.TieneConflicto),
        evaluacion.Declaracion?.DeclaradaEn,
        evaluacion.PuedeVerExpediente);
}
