using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Revision;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Visibilidad;
using MediatR;

namespace Ascenso.Evaluacion.Application.MisEvaluaciones.Consultas;

/// <summary>
/// Puntuaciones del comité de una postulación evaluada por el evaluador autenticado, visibles solo tras cerrar
/// el periodo de revisión (RN-08, HU-19 CA-19.3, CA-19.4, RD-56, RD-75).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record ObtenerPuntuacionesDelComite(Guid EvaluacionId)
    : IRequest<Result<PuntuacionesDelComiteDto>>, IConsulta;

public sealed class ObtenerPuntuacionesDelComiteHandler
    : IRequestHandler<ObtenerPuntuacionesDelComite, Result<PuntuacionesDelComiteDto>>
{
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ILecturaDeRevision _lectura;
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IUsuarioActual _usuario;
    private readonly PoliticaDeVisibilidad _visibilidad;

    public ObtenerPuntuacionesDelComiteHandler(
        IEvaluacionRepository evaluaciones,
        ICicloDeEvaluacionRepository ciclos,
        ILecturaDeRevision lectura,
        IComiteEvaluadorRepository comites,
        IUsuarioActual usuario,
        PoliticaDeVisibilidad visibilidad)
    {
        _evaluaciones = evaluaciones;
        _ciclos = ciclos;
        _lectura = lectura;
        _comites = comites;
        _usuario = usuario;
        _visibilidad = visibilidad;
    }

    public async Task<Result<PuntuacionesDelComiteDto>> Handle(ObtenerPuntuacionesDelComite q, CancellationToken ct)
    {
        var propia = await _evaluaciones.ObtenerPorId(new EvaluacionId(q.EvaluacionId), ct);
        if (propia is null || propia.EvaluadorId != _usuario.Id)
            return EvaluacionErrors.NoEncontrado; // CA-19.4, RD-56

        var ciclo = await _ciclos.Obtener(propia.CicloId, ct);
        var periodo = ciclo?.Periodo ?? PeriodoDeRevision.NoIniciado();

        var permiso = _visibilidad.PuedeVerPuntuacionesCruzadas(periodo, propia);
        if (permiso.EsFallo)
            return permiso.Error;

        var evaluaciones = await _lectura.EvaluacionesDelCiclo(propia.CicloId, ct);
        var comite = await _comites.ObtenerDelPrograma(propia.ProgramaId, ct);
        var nombresEvaluadores = ArmadorDeAvance.NombresDeEvaluadores(comite);
        var nombresCriterios = ArmadorDeAvance.NombresDeCriterios(ciclo);

        var visibles = evaluaciones
            .Where(e => e.PostulacionId == propia.PostulacionId && e.Estado == EstadoEvaluacion.Enviada)
            .Select(e => ArmadorDeAvance.MapearEvaluacion(
                e, nombresEvaluadores, nombresCriterios, esPropia: e.EvaluacionId == propia.Id))
            .ToList();

        return new PuntuacionesDelComiteDto(propia.Id.Valor, propia.PostulacionId.Valor, visibles);
    }
}
