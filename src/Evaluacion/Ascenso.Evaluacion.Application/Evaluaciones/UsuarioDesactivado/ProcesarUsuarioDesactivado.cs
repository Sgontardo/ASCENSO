using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Evaluaciones.UsuarioDesactivado;

/// <summary>
/// Consume <c>UsuarioDesactivado</c> desde Administración (CA-75.5): desactiva al usuario en todos sus comités
/// activos, libera la jefatura si corresponde, anula sus evaluaciones pendientes y conserva las Enviadas.
/// </summary>
public sealed record ProcesarUsuarioDesactivado(
    Guid EventoId,
    Guid UsuarioId,
    string? Motivo,
    DateTimeOffset? OcurridoEn)
    : IRequest<Result<UsuarioDesactivadoProcesadoDto>>, IComando;

public sealed record UsuarioDesactivadoProcesadoDto(
    bool YaProcesado,
    int ComitesDesactivados,
    int EvaluacionesAnuladas);

public sealed class ProcesarUsuarioDesactivadoValidator : AbstractValidator<ProcesarUsuarioDesactivado>
{
    public ProcesarUsuarioDesactivadoValidator()
    {
        RuleFor(c => c.EventoId).NotEmpty().WithMessage("Debe indicar el identificador del evento.");
        RuleFor(c => c.UsuarioId).NotEmpty().WithMessage("Debe indicar el usuario desactivado.");
    }
}

public sealed class ProcesarUsuarioDesactivadoHandler
    : IRequestHandler<ProcesarUsuarioDesactivado, Result<UsuarioDesactivadoProcesadoDto>>
{
    public const string Nombre = nameof(ProcesarUsuarioDesactivadoHandler);

    private readonly IComiteEvaluadorRepository _comites;
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly IRegistroDeEventosProcesados _procesados;
    private readonly IReloj _reloj;

    public ProcesarUsuarioDesactivadoHandler(
        IComiteEvaluadorRepository comites,
        IEvaluacionRepository evaluaciones,
        IRegistroDeEventosProcesados procesados,
        IReloj reloj)
    {
        _comites = comites;
        _evaluaciones = evaluaciones;
        _procesados = procesados;
        _reloj = reloj;
    }

    public async Task<Result<UsuarioDesactivadoProcesadoDto>> Handle(
        ProcesarUsuarioDesactivado c, CancellationToken ct)
    {
        if (await _procesados.YaFueProcesado(c.EventoId, Nombre, ct))
            return new UsuarioDesactivadoProcesadoDto(YaProcesado: true, ComitesDesactivados: 0, EvaluacionesAnuladas: 0);

        var usuarioId = new UsuarioId(c.UsuarioId);
        var ahora = c.OcurridoEn ?? _reloj.Ahora;
        var comites = await _comites.ObtenerActivosDelMiembro(usuarioId, ct);
        var pendientes = await _evaluaciones.ObtenerPendientesDelEvaluador(usuarioId, ct);

        var comitesDesactivados = 0;
        foreach (var comite in comites)
            if (comite.DesactivarMiembro(usuarioId, ahora).EsExito)
                comitesDesactivados++;

        var evaluacionesAnuladas = 0;
        foreach (var evaluacion in pendientes)
            if (evaluacion.AnularPorDesactivacionDelMiembro(ahora).EsExito)
                evaluacionesAnuladas++;

        await _procesados.MarcarProcesado(c.EventoId, Nombre, ct);
        return new UsuarioDesactivadoProcesadoDto(
            YaProcesado: false, comitesDesactivados, evaluacionesAnuladas);
    }
}
