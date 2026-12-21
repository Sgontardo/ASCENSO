using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Rankings.Discrepancias;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Consulta la discrepancia de una postulación con sus evaluaciones Enviadas, el consolidado, la diferencia y el
/// umbral, la adicional vigente, los miembros elegibles y las acciones disponibles (HU-22 paso 1, FA-3).
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.EmitirRanking)]
public sealed record ObtenerDiscrepancia(Guid ProgramaId, Guid CicloId, Guid PostulacionId)
    : IRequest<Result<DiscrepanciaDto>>, IConsulta, IRequiereProgramaACargo;

public sealed class ObtenerDiscrepanciaValidator : AbstractValidator<ObtenerDiscrepancia>
{
    public ObtenerDiscrepanciaValidator()
    {
        RuleFor(q => q.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(q => q.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(q => q.PostulacionId).NotEmpty().WithMessage("Debe indicar la postulación.");
    }
}

public sealed class ObtenerDiscrepanciaHandler
    : IRequestHandler<ObtenerDiscrepancia, Result<DiscrepanciaDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IRankingRepository _rankings;
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IDirectorioDeEvaluadores _directorio;
    private readonly IConflictosDelCoordinador _conflictos;
    private readonly ServicioDeAsignacion _servicioDeAsignacion;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public ObtenerDiscrepanciaHandler(
        ICatalogoDeCiclos catalogoDeCiclos,
        ICicloDeEvaluacionRepository ciclos,
        IRankingRepository rankings,
        IEvaluacionRepository evaluaciones,
        IComiteEvaluadorRepository comites,
        IDirectorioDeEvaluadores directorio,
        IConflictosDelCoordinador conflictos,
        ServicioDeAsignacion servicioDeAsignacion,
        IUsuarioActual usuario,
        IReloj reloj)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _ciclos = ciclos;
        _rankings = rankings;
        _evaluaciones = evaluaciones;
        _comites = comites;
        _directorio = directorio;
        _conflictos = conflictos;
        _servicioDeAsignacion = servicioDeAsignacion;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<DiscrepanciaDto>> Handle(ObtenerDiscrepancia q, CancellationToken ct)
    {
        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(q.CicloId, q.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        var cicloId = cicloDePostulacion.Valor.CicloId;
        var ranking = await _rankings.ObtenerDelCiclo(cicloId, ct);
        if (ranking is null || ranking.Estado is not (EstadoRanking.Preliminar or EstadoRanking.Emitido))
            return RankingErrors.NoEncontrado;

        var postulacionId = new PostulacionId(q.PostulacionId);
        var posicion = ranking.Posiciones.SingleOrDefault(p => p.PostulacionId == postulacionId);
        if (posicion is null)
            return RankingErrors.PostulacionNoEncontrada;

        // El conflicto se verifica antes de exponer evaluaciones o elegibles: sin conflicto no hay datos.
        var conflictos = await _conflictos.Obtener(_usuario.Id, posicion.PostulanteId, ct);
        if (conflictos.EsFallo)
            return conflictos.Error;
        if (conflictos.Valor.TieneConflictoCon(posicion.PostulanteId))
            return Error.AccesoDenegado;

        var ciclo = await _ciclos.Obtener(cicloId, ct);
        var evaluacionesDeLaPostulacion = await _evaluaciones.ObtenerDeLasPostulaciones([postulacionId], ct);
        var enviadas = evaluacionesDeLaPostulacion
            .Where(e => e.Estado == EstadoEvaluacion.Enviada)
            .OrderBy(e => e.EvaluadorId.Valor)
            .ToList();

        var nombres = await NombresDeEvaluadores(enviadas, ct);
        var evaluacionesDto = enviadas
            .Where(e => e.Puntaje is not null)
            .Select(e => new EvaluacionDeLaDiscrepanciaDto(
                e.Id.Valor,
                e.EvaluadorId.Valor,
                nombres.GetValueOrDefault(e.EvaluadorId, string.Empty),
                e.Puntaje!.Valor,
                e.Notas.Select(n => new NotaDeLaDiscrepanciaDto(
                    n.CriterioId.Valor, n.Puntuacion, n.Comentario?.Texto)).ToList()))
            .ToList();

        var adicional = new EvaluacionAdicionalVigente().VigenteEn(evaluacionesDeLaPostulacion, _reloj.Ahora);
        var elegibles = await Elegibles(q.ProgramaId, cicloId, posicion.PostulanteId, evaluacionesDeLaPostulacion, ct);

        var puedeResolver = ranking.Estado == EstadoRanking.Preliminar && posicion.TieneDiscrepanciaSinResolver;
        var sinAdicionalVigente = adicional is null;
        var acciones = new AccionesDeResolucionDto(
            PedirEvaluacionAdicional: puedeResolver && sinAdicionalVigente && elegibles.Count > 0,
            ConfirmarPuntaje: puedeResolver && sinAdicionalVigente,
            IncorporarMiembro: puedeResolver && elegibles.Count == 0);

        return new DiscrepanciaDto(
            q.ProgramaId,
            cicloId.Valor,
            postulacionId.Valor,
            posicion.NombreDelPostulante,
            ranking.Estado.ToString(),
            posicion.PuntajeConsolidado.Valor,
            posicion.Discrepancia?.Diferencia,
            ciclo?.Rubrica.Umbral?.Puntos,
            posicion.TieneDiscrepanciaSinResolver,
            posicion.Discrepancia?.FormaDeResolucion,
            evaluacionesDto,
            adicional?.Id.Valor,
            adicional?.FechaLimiteAdicional?.Valor,
            elegibles,
            acciones);
    }

    private async Task<IReadOnlyDictionary<UsuarioId, string>> NombresDeEvaluadores(
        IReadOnlyCollection<Evaluacion> evaluaciones, CancellationToken ct)
    {
        var nombres = new Dictionary<UsuarioId, string>();
        foreach (var evaluadorId in evaluaciones.Select(e => e.EvaluadorId).Distinct())
        {
            var miembro = await _directorio.Obtener(evaluadorId, ct);
            nombres[evaluadorId] = miembro?.Nombre ?? string.Empty;
        }
        return nombres;
    }

    private async Task<IReadOnlyList<MiembroElegibleDto>> Elegibles(
        Guid programaId,
        CicloId cicloId,
        PostulanteId postulanteId,
        IReadOnlyCollection<Evaluacion> evaluacionesDeLaPostulacion,
        CancellationToken ct)
    {
        var comite = await _comites.ObtenerDelPrograma(new ProgramaId(programaId), ct)
                     ?? ComiteEvaluador.Conformar(new ProgramaId(programaId));
        var conflictos = await _evaluaciones.MiembrosConConflictoCon(postulanteId, cicloId, ct);
        return _servicioDeAsignacion.EvaluadoresDisponibles(comite, evaluacionesDeLaPostulacion, conflictos)
            .Select(m => new MiembroElegibleDto(m.UsuarioId.Valor, m.Nombre))
            .OrderBy(m => m.Nombre, StringComparer.Ordinal)
            .ToList();
    }
}
