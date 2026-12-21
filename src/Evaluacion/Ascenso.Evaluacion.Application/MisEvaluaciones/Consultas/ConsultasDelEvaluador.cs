using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.MisEvaluaciones.Consultas;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

// Consultas del Miembro del comité sobre sus propias evaluaciones (HU-17). El alcance no es un programa sino el
// dueño de la evaluación: la lectura filtra por el usuario del token y lo ajeno no existe (RD-56).

// ── Bandeja del evaluador (HU-17 paso 1, RD-60) ─────────────────────────────────────────────────

/// <summary>Evaluaciones no Anuladas del evaluador en todos sus programas, con el postulante identificado.</summary>
[RequierePermiso(PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record ObtenerMiBandeja : IRequest<Result<IReadOnlyList<MiEvaluacionDto>>>, IConsulta;

public sealed class ObtenerMiBandejaHandler : IRequestHandler<ObtenerMiBandeja, Result<IReadOnlyList<MiEvaluacionDto>>>
{
    private readonly ILecturaDeEvaluaciones _lectura;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public ObtenerMiBandejaHandler(
        ILecturaDeEvaluaciones lectura, ICatalogoDePostulaciones postulaciones, IUsuarioActual usuario, IReloj reloj)
    {
        _lectura = lectura;
        _postulaciones = postulaciones;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<IReadOnlyList<MiEvaluacionDto>>> Handle(ObtenerMiBandeja q, CancellationToken ct)
    {
        var filas = await _lectura.DelEvaluador(_usuario.Id, ct);
        var postulaciones = await PostulantesDeLasEvaluaciones.De(_postulaciones, filas, ct);
        return Result.Exito<IReadOnlyList<MiEvaluacionDto>>(
            filas.Select(f => PostulantesDeLasEvaluaciones.Dto(f, postulaciones, _reloj.Ahora)).ToList());
    }
}

// ── Una evaluación del evaluador (HU-17 paso 2) ─────────────────────────────────────────────────

[RequierePermiso(PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record ObtenerMiEvaluacion(Guid EvaluacionId) : IRequest<Result<MiEvaluacionDto>>, IConsulta;

public sealed class ObtenerMiEvaluacionValidator : AbstractValidator<ObtenerMiEvaluacion>
{
    public ObtenerMiEvaluacionValidator() =>
        RuleFor(q => q.EvaluacionId).NotEmpty().WithMessage("Debe indicar la evaluación.");
}

public sealed class ObtenerMiEvaluacionHandler : IRequestHandler<ObtenerMiEvaluacion, Result<MiEvaluacionDto>>
{
    private readonly ILecturaDeEvaluaciones _lectura;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public ObtenerMiEvaluacionHandler(
        ILecturaDeEvaluaciones lectura, ICatalogoDePostulaciones postulaciones, IUsuarioActual usuario, IReloj reloj)
    {
        _lectura = lectura;
        _postulaciones = postulaciones;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<MiEvaluacionDto>> Handle(ObtenerMiEvaluacion q, CancellationToken ct)
    {
        var fila = await _lectura.UnaDelEvaluador(_usuario.Id, new EvaluacionId(q.EvaluacionId), ct);
        if (fila is null)
            return EvaluacionErrors.NoEncontrado;

        var postulaciones = await PostulantesDeLasEvaluaciones.De(_postulaciones, new[] { fila }, ct);
        return PostulantesDeLasEvaluaciones.Dto(fila, postulaciones, _reloj.Ahora);
    }
}

// ── Expediente y rúbrica, solo tras declarar sin conflicto (HU-17 paso 5, CA-17.1, CA-17.2) ─────

[RequierePermiso(PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record ObtenerExpedienteDeMiEvaluacion(Guid EvaluacionId)
    : IRequest<Result<ExpedienteParaEvaluarDto>>, IConsulta;

public sealed class ObtenerExpedienteDeMiEvaluacionValidator : AbstractValidator<ObtenerExpedienteDeMiEvaluacion>
{
    public ObtenerExpedienteDeMiEvaluacionValidator() =>
        RuleFor(q => q.EvaluacionId).NotEmpty().WithMessage("Debe indicar la evaluación.");
}

public sealed class ObtenerExpedienteDeMiEvaluacionHandler
    : IRequestHandler<ObtenerExpedienteDeMiEvaluacion, Result<ExpedienteParaEvaluarDto>>
{
    private readonly ILecturaDeEvaluaciones _lectura;
    private readonly IConsultaDeExpediente _expedientes;
    private readonly ILecturaDeRubricas _rubricas;
    private readonly IUsuarioActual _usuario;

    public ObtenerExpedienteDeMiEvaluacionHandler(
        ILecturaDeEvaluaciones lectura, IConsultaDeExpediente expedientes, ILecturaDeRubricas rubricas,
        IUsuarioActual usuario)
    {
        _lectura = lectura;
        _expedientes = expedientes;
        _rubricas = rubricas;
        _usuario = usuario;
    }

    public async Task<Result<ExpedienteParaEvaluarDto>> Handle(ObtenerExpedienteDeMiEvaluacion q, CancellationToken ct)
    {
        var fila = await _lectura.UnaDelEvaluador(_usuario.Id, new EvaluacionId(q.EvaluacionId), ct);
        if (fila is null)
            return EvaluacionErrors.NoEncontrado;
        if (fila.Estado == EstadoEvaluacion.Anulada)
            return EvaluacionErrors.Anulada;
        if (!Evaluacion.PuedeVerExpedienteCon(fila.Estado, fila.TieneConflicto))
            return EvaluacionErrors.DeclaracionPendiente; // CA-17.1: ni siquiera se consulta al Área 1

        var expediente = await _expedientes.Obtener(fila.PostulacionId, ct);
        if (expediente is null)
            return EvaluacionErrors.ExpedienteNoEncontrado;

        var rubrica = await _rubricas.ObtenerRubrica(fila.CicloId, ct);
        // HU-18: solo las notas propias (RD-69); la lectura filtra por el evaluador del token.
        var misNotas = await _lectura.NotasDe(_usuario.Id, fila.EvaluacionId, ct);
        return new ExpedienteParaEvaluarDto(
            fila.EvaluacionId.Valor,
            new ExpedienteDto(expediente.PostulacionId.Valor, expediente.Datos, expediente.Documentos),
            rubrica,
            misNotas);
    }
}

/// <summary>Completa las filas de lectura con el postulante del catálogo del Área 1, una consulta por ciclo.</summary>
internal static class PostulantesDeLasEvaluaciones
{
    public static async Task<IReadOnlyDictionary<PostulacionId, PostulacionEnEvaluacion>> De(
        ICatalogoDePostulaciones catalogo, IReadOnlyCollection<EvaluacionDelEvaluador> filas, CancellationToken ct)
    {
        var porPostulacion = new Dictionary<PostulacionId, PostulacionEnEvaluacion>();
        foreach (var ciclo in filas.Select(f => f.CicloId).Distinct())
            foreach (var postulacion in await catalogo.ObtenerEnEvaluacion(ciclo, ct))
                porPostulacion[postulacion.PostulacionId] = postulacion;
        return porPostulacion;
    }

    public static MiEvaluacionDto Dto(
        EvaluacionDelEvaluador fila, IReadOnlyDictionary<PostulacionId, PostulacionEnEvaluacion> postulaciones,
        DateTimeOffset ahora)
    {
        var postulacion = postulaciones.GetValueOrDefault(fila.PostulacionId);
        return new MiEvaluacionDto(
            fila.EvaluacionId.Valor, fila.ProgramaId.Valor, fila.CicloId.Valor, fila.PostulacionId.Valor,
            postulacion?.NombreDelPostulante ?? string.Empty,
            postulacion?.Universidad ?? string.Empty,
            postulacion?.Carrera ?? string.Empty,
            fila.Estado.ToString(),
            EstadoDeLaDeclaracion.Desde(fila.TieneConflicto),
            fila.DeclaradaEn,
            fila.FechaLimiteAplicable,
            fila.RevisionCerrada,
            Evaluacion.PuedeVerExpedienteCon(fila.Estado, fila.TieneConflicto),
            fila.EsAdicional,
            fila.FechaLimiteAdicional,
            fila.PuedeActuar(ahora));
    }
}
