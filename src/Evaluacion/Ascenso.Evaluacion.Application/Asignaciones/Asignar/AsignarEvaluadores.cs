using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.Asignaciones.Asignar;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>Una postulación del lote con los evaluadores elegidos y, si hace falta, la justificación (FA-1).</summary>
public sealed record AsignacionSolicitada(Guid PostulacionId, IReadOnlyList<Guid>? EvaluadorIds, string? Justificacion);

/// <summary>
/// El Coordinador asigna una o varias postulaciones En evaluación del ciclo a miembros del comité (HU-16 pasos 4
/// a 8). La fecha límite de revisión solo se usa en la primera asignación del ciclo (RD-47). El lote es atómico
/// (RD-49): si una postulación falla, el handler devuelve su error y <c>TransaccionBehavior</c> no confirma nada.
/// </summary>
[RequierePermiso(PermisosDeEvaluacion.AsignarEvaluadores)]
public sealed record AsignarEvaluadores(
    Guid ProgramaId,
    Guid CicloId,
    DateTimeOffset? FechaLimiteDeRevision,
    IReadOnlyList<AsignacionSolicitada>? Asignaciones)
    : IRequest<Result<AsignacionRealizadaDto>>, IComando, IRequiereProgramaACargo;

/// <summary>Solo la forma de la solicitud (400); las reglas del negocio las validan el ciclo y el servicio (422).</summary>
public sealed class AsignarEvaluadoresValidator : AbstractValidator<AsignarEvaluadores>
{
    public const int LargoMaximoDeLaJustificacion = 1000;

    public AsignarEvaluadoresValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("Debe indicar el programa.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.Asignaciones)
            .NotEmpty().WithMessage("Debe seleccionar al menos una postulación.")
            .Must(a => a is null || a.Select(x => x.PostulacionId).Distinct().Count() == a.Count)
            .WithMessage("Cada postulación puede aparecer una sola vez en la asignación.");
        RuleForEach(c => c.Asignaciones).ChildRules(asignacion =>
        {
            asignacion.RuleFor(a => a.PostulacionId).NotEmpty().WithMessage("Debe indicar la postulación.");
            asignacion.RuleFor(a => a.EvaluadorIds).NotNull().WithMessage("Debe enviar la lista de evaluadores.");
            asignacion.RuleForEach(a => a.EvaluadorIds).NotEmpty().WithMessage("Hay un evaluador sin identificador.");
            asignacion.RuleFor(a => a.Justificacion).MaximumLength(LargoMaximoDeLaJustificacion)
                .WithMessage($"La justificación admite hasta {LargoMaximoDeLaJustificacion} caracteres.");
        });
    }
}

public sealed class AsignarEvaluadoresHandler : IRequestHandler<AsignarEvaluadores, Result<AsignacionRealizadaDto>>
{
    private readonly ICatalogoDeCiclos _catalogoDeCiclos;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ICatalogoDePostulaciones _postulaciones;
    private readonly IComiteEvaluadorRepository _comites;
    private readonly IEvaluacionRepository _evaluaciones;
    private readonly ServicioDeAsignacion _servicio;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public AsignarEvaluadoresHandler(
        ICatalogoDeCiclos catalogoDeCiclos, ICicloDeEvaluacionRepository ciclos, ICatalogoDePostulaciones postulaciones,
        IComiteEvaluadorRepository comites, IEvaluacionRepository evaluaciones, ServicioDeAsignacion servicio,
        IUsuarioActual usuario, IReloj reloj)
    {
        _catalogoDeCiclos = catalogoDeCiclos;
        _ciclos = ciclos;
        _postulaciones = postulaciones;
        _comites = comites;
        _evaluaciones = evaluaciones;
        _servicio = servicio;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<AsignacionRealizadaDto>> Handle(AsignarEvaluadores c, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;

        var cicloDePostulacion = await _catalogoDeCiclos.ObtenerDelPrograma(c.CicloId, c.ProgramaId, ct); // RD-46
        if (cicloDePostulacion.EsFallo)
            return cicloDePostulacion.Error;

        // Sin ciclo de evaluación, la rúbrica nunca se guardó: sigue en Borrador (FA-5, RD-41).
        // RD-77: toma el ciclo con FOR UPDATE para serializar con el cierre de revisión y otras asignaciones.
        var ciclo = await _ciclos.ObtenerParaModificar(cicloDePostulacion.Valor.CicloId, ct);
        if (ciclo is null)
            return CicloErrors.RubricaNoVigente;

        var fechaLimite = FechaParaLaPrimera(ciclo, c.FechaLimiteDeRevision, ahora);
        if (fechaLimite.EsFallo)
            return fechaLimite.Error;

        var registrada = ciclo.RegistrarAsignacion(fechaLimite.Valor, ahora);
        if (registrada.EsFallo)
            return registrada.Error;

        var solicitudes = await SolicitudesDelLote(c, ciclo.Id, ct);
        if (solicitudes.EsFallo)
            return solicitudes.Error;

        var comite = await _comites.ObtenerDelPrograma(ciclo.ProgramaId, ct)
                     ?? ComiteEvaluador.Conformar(ciclo.ProgramaId); // sin comité, nadie está disponible
        var existentes = (await _evaluaciones.ObtenerDeLasPostulaciones(
                solicitudes.Valor.Select(s => s.PostulacionId).ToList(), ct))
            .ToLookup(e => e.PostulacionId);

        var nuevas = new List<Evaluacion>();
        var loteId = Guid.NewGuid();
        foreach (var solicitud in solicitudes.Valor)
        {
            var conflictos = await _evaluaciones.MiembrosConConflictoCon(solicitud.PostulanteId, ciclo.Id, ct); // RD-52
            var asignadas = _servicio.Asignar(solicitud, comite, ciclo, existentes[solicitud.PostulacionId].ToList(),
                conflictos, _usuario.Id, ahora, loteId);
            if (asignadas.EsFallo)
                return AsignacionErrors.EnPostulacion(solicitud.PostulacionId, asignadas.Error); // RD-49

            nuevas.AddRange(asignadas.Valor);
        }

        foreach (var evaluacion in nuevas)
            _evaluaciones.Agregar(evaluacion);

        return new AsignacionRealizadaDto(
            ciclo.Periodo.FechaLimite!.Valor,
            nuevas.Select(e => new EvaluacionAsignadaDto(e.Id.Valor, e.PostulacionId.Valor, e.EvaluadorId.Valor))
                .ToList());
    }

    /// <summary>La fecha límite solo se valida en la primera asignación; después se ignora (RD-47).</summary>
    private static Result<FechaLimite?> FechaParaLaPrimera(
        CicloDeEvaluacion ciclo, DateTimeOffset? solicitada, DateTimeOffset ahora)
    {
        if (!ciclo.EsPrimeraAsignacion || solicitada is null)
            return Result.Exito<FechaLimite?>(null);

        var fecha = FechaLimite.Crear(solicitada.Value, ahora);
        return fecha.EsFallo ? Result.Fallo<FechaLimite?>(fecha.Error) : Result.Exito<FechaLimite?>(fecha.Valor);
    }

    /// <summary>Cada postulación del lote debe estar En evaluación en el ciclo (RD-48).</summary>
    private async Task<Result<IReadOnlyList<SolicitudDeAsignacion>>> SolicitudesDelLote(
        AsignarEvaluadores c, CicloId cicloId, CancellationToken ct)
    {
        var enEvaluacion = (await _postulaciones.ObtenerEnEvaluacion(cicloId, ct))
            .Where(p => p.CicloId == cicloId)
            .ToDictionary(p => p.PostulacionId);

        var solicitudes = new List<SolicitudDeAsignacion>();
        foreach (var asignacion in c.Asignaciones ?? Array.Empty<AsignacionSolicitada>())
        {
            var postulacionId = new PostulacionId(asignacion.PostulacionId);
            if (!enEvaluacion.TryGetValue(postulacionId, out var postulacion))
                return AsignacionErrors.PostulacionNoEnEvaluacion(postulacionId);

            solicitudes.Add(new SolicitudDeAsignacion(
                postulacionId, postulacion.PostulanteId,
                (asignacion.EvaluadorIds ?? Array.Empty<Guid>()).Select(id => new UsuarioId(id)).ToList(),
                asignacion.Justificacion));
        }

        return solicitudes;
    }
}
