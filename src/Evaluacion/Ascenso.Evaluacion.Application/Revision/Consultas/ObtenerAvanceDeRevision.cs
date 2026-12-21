using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Visibilidad;
using MediatR;

namespace Ascenso.Evaluacion.Application.Revision.Consultas;

/// <summary>
/// Avance de revisión del ciclo para el Coordinador (HU-19, CA-19.6, FA-2, RD-73, RD-76).
/// Con el periodo abierto no devuelve puntuaciones, comentarios ni puntajes.
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.CerrarRevision)]
public sealed record ObtenerAvanceDeRevision(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<AvanceDeRevisionDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerAvanceDeRevisionHandler : IRequestHandler<ObtenerAvanceDeRevision, Result<AvanceDeRevisionDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly IComiteEvaluadorRepository _comites;
    private readonly ILecturaDeRevision _lectura;
    private readonly PoliticaDeVisibilidad _visibilidad;

    public ObtenerAvanceDeRevisionHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICicloDeEvaluacionRepository ciclos,
        ICatalogoDePostulaciones postulaciones,
        IComiteEvaluadorRepository comites,
        ILecturaDeRevision lectura,
        PoliticaDeVisibilidad visibilidad)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _ciclos = ciclos;
        _postulaciones = postulaciones;
        _comites = comites;
        _lectura = lectura;
        _visibilidad = visibilidad;
    }

    public async Task<Result<AvanceDeRevisionDto>> Handle(ObtenerAvanceDeRevision q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var cicloId = cicloDePostulacion.Valor.CicloId;
        var programaId = cicloDePostulacion.Valor.ProgramaId;

        var ciclo = await _ciclos.Obtener(cicloId, ct);
        var periodo = ciclo?.Periodo ?? PeriodoDeRevision.NoIniciado();
        var enEvaluacion = (await _postulaciones.ObtenerEnEvaluacion(cicloId, ct))
            .Where(p => p.CicloId == cicloId)
            .ToList();
        var evaluaciones = await _lectura.EvaluacionesDelCiclo(cicloId, ct);
        var comite = await _comites.ObtenerDelPrograma(programaId, ct);

        var avance = ArmadorDeAvance.Construir(enEvaluacion, evaluaciones, comite);
        var mostrarPuntuaciones = _visibilidad.CoordinadorPuedeVerPuntuaciones(periodo);
        var nombresEvaluadores = ArmadorDeAvance.NombresDeEvaluadores(comite);
        var nombresCriterios = ArmadorDeAvance.NombresDeCriterios(ciclo);
        var porPostulacion = evaluaciones.ToLookup(e => e.PostulacionId);

        var postulacionesDto = avance.Postulaciones.Select(p =>
        {
            var minimo = ciclo?.MinimoDeEvaluacionesPara(p.PostulacionId) ?? CicloDeEvaluacion.MinimoDeEvaluaciones;
            var requiereReasignacion = p.Anuladas > 0 && p.Validas < minimo;

            IReadOnlyList<EvaluacionDelComiteDto>? evalsDto = mostrarPuntuaciones
                ? porPostulacion[p.PostulacionId]
                    .Where(e => e.Estado == EstadoEvaluacion.Enviada)
                    .Select(e => ArmadorDeAvance.MapearEvaluacion(e, nombresEvaluadores, nombresCriterios))
                    .ToList()
                : null;

            return new AvanceDePostulacionDto(
                p.PostulacionId.Valor,
                p.Nombre,
                p.Asignadas,
                p.EnBorrador,
                p.Enviadas,
                p.Anuladas,
                minimo,
                requiereReasignacion,
                p.SinEvaluaciones,
                p.EvaluadoresPendientes,
                evalsDto);
        }).ToList();

        var puedeCerrarse = ciclo is not null && ciclo.PuedeCerrarse(avance);

        return new AvanceDeRevisionDto(
            cicloId.Valor,
            periodo.Estado.ToString(),
            periodo.FechaLimite?.Valor,
            periodo.EstaCerrado,
            avance.Pendientes,
            puedeCerrarse,
            postulacionesDto);
    }
}
