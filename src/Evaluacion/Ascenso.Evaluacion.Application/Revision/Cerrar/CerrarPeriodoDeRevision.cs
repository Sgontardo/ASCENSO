using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Revision.Cerrar;

/// <summary>
/// El Coordinador cierra definitivamente el periodo de revisión del ciclo (HU-19, CA-19.1, FA-1, FA-2, RD-71 a RD-74, RD-77).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.CerrarRevision)]
public sealed record CerrarPeriodoDeRevision(Guid ProgramaId, Guid CicloId)
    : IRequest<Result<PeriodoCerradoDto>>, IComando, IRequiereProgramaACargo;

public sealed class CerrarPeriodoDeRevisionValidator : AbstractValidator<CerrarPeriodoDeRevision>
{
    public CerrarPeriodoDeRevisionValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
    }
}

public sealed class CerrarPeriodoDeRevisionHandler : IRequestHandler<CerrarPeriodoDeRevision, Result<PeriodoCerradoDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly IComiteEvaluadorRepository _comites;
    private readonly ILecturaDeRevision _lectura;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public CerrarPeriodoDeRevisionHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICicloDeEvaluacionRepository ciclos,
        ICatalogoDePostulaciones postulaciones,
        IComiteEvaluadorRepository comites,
        ILecturaDeRevision lectura,
        IUsuarioActual usuario,
        IReloj reloj)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _ciclos = ciclos;
        _postulaciones = postulaciones;
        _comites = comites;
        _lectura = lectura;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<PeriodoCerradoDto>> Handle(CerrarPeriodoDeRevision c, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(c.CicloId, c.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var cicloId = cicloDePostulacion.Valor.CicloId;

        // RD-77: se consulta el catálogo del Área 1 ANTES de tomar el bloqueo exclusivo del ciclo.
        var enEvaluacion = (await _postulaciones.ObtenerEnEvaluacion(cicloId, ct))
            .Where(p => p.CicloId == cicloId)
            .ToList();

        var ciclo = await _ciclos.ObtenerParaModificar(cicloId, ct);
        if (ciclo is null)
            return CicloErrors.RevisionNoIniciada;

        var evaluaciones = await _lectura.EvaluacionesDelCiclo(ciclo.Id, ct);
        var comite = await _comites.ObtenerDelPrograma(ciclo.ProgramaId, ct);
        var avance = ArmadorDeAvance.Construir(enEvaluacion, evaluaciones, comite);

        var cierre = ciclo.CerrarPeriodoDeRevision(avance, _usuario.Id, _reloj.Ahora);
        if (cierre.EsFallo)
            return cierre.Error;

        var evento = ciclo.EventosPendientes.OfType<PeriodoDeRevisionCerrado>().Last();
        return new PeriodoCerradoDto(ciclo.Id.Valor, ciclo.Periodo.FechaDeCierre!.Value, evento.Evaluadores.Count);
    }
}
