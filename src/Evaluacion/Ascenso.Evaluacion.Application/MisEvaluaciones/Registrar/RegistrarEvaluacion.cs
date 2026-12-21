using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

// Registro de la evaluación por el evaluador asignado (HU-18, RF-08). La confirmación "una vez enviada no se puede
// modificar" (pasos 6 y 7) la hace la interfaz; la API registra al recibir el comando.

/// <summary>Una solicitud con las notas de la evaluación propia.</summary>
public interface ISolicitudDeNotas
{
    Guid EvaluacionId { get; }
    IReadOnlyList<NotaSolicitada>? Notas { get; }
}

// ── Guardar borrador (HU-18 FA-1, RD-64, RD-65) ─────────────────────────────────────────────────

/// <summary>Guarda lo ingresado sin exigir completitud; reemplaza el borrador anterior.</summary>
[RequierePermiso(PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record GuardarBorradorDeEvaluacion(Guid EvaluacionId, IReadOnlyList<NotaSolicitada>? Notas)
    : IRequest<Result<NotasDeMiEvaluacionDto>>, IComando, ISolicitudDeNotas;

public sealed class GuardarBorradorDeEvaluacionValidator : ValidadorDeNotas<GuardarBorradorDeEvaluacion>;

public sealed class GuardarBorradorDeEvaluacionHandler
    : IRequestHandler<GuardarBorradorDeEvaluacion, Result<NotasDeMiEvaluacionDto>>
{
    private readonly EvaluacionDelUsuario _evaluaciones;
    private readonly IReloj _reloj;

    public GuardarBorradorDeEvaluacionHandler(
        IEvaluacionRepository evaluaciones, ICicloDeEvaluacionRepository ciclos, IUsuarioActual usuario, IReloj reloj)
    {
        _evaluaciones = new EvaluacionDelUsuario(evaluaciones, ciclos, usuario);
        _reloj = reloj;
    }

    public async Task<Result<NotasDeMiEvaluacionDto>> Handle(GuardarBorradorDeEvaluacion c, CancellationToken ct)
    {
        var propia = await NotasDeLaSolicitud.Cargar(_evaluaciones, c, ct);
        if (propia.EsFallo)
            return propia.Error;
        var (evaluacion, ciclo, notas) = propia.Valor;

        var resultado = evaluacion.GuardarBorrador(notas, ciclo.Rubrica, ciclo.Periodo, _reloj.Ahora);
        return resultado.EsFallo ? resultado.Error : EvaluacionDelUsuario.Notas(evaluacion);
    }
}

// ── Enviar (HU-18 pasos 4 a 9, CA-18.1, FA-2 a FA-6) ────────────────────────────────────────────

/// <summary>Envía la evaluación completa; queda Enviada con su puntaje e inmodificable.</summary>
[RequierePermiso(PermisosDeEvaluacion.EvaluarPostulaciones)]
public sealed record EnviarEvaluacion(Guid EvaluacionId, IReadOnlyList<NotaSolicitada>? Notas)
    : IRequest<Result<EvaluacionEnviadaDto>>, IComando, ISolicitudDeNotas;

public sealed class EnviarEvaluacionValidator : ValidadorDeNotas<EnviarEvaluacion>;

public sealed class EnviarEvaluacionHandler : IRequestHandler<EnviarEvaluacion, Result<EvaluacionEnviadaDto>>
{
    private readonly EvaluacionDelUsuario _evaluaciones;
    private readonly IEvaluacionRepository _repositorio;
    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly ILecturaDeEvaluaciones _lectura;
    private readonly ILecturaDeRevision _lecturaDeRevision;
    private readonly IRankingRepository _rankings;
    private readonly PreparacionDeLaConsolidacion _preparacion;
    private readonly ServicioDeConsolidacion _servicioDeConsolidacion;
    private readonly PoliticaDeLineaDeCorte _politicaDeLineaDeCorte;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public EnviarEvaluacionHandler(
        IEvaluacionRepository evaluaciones,
        ICicloDeEvaluacionRepository ciclos,
        ILecturaDeEvaluaciones lectura,
        ILecturaDeRevision lecturaDeRevision,
        IRankingRepository rankings,
        PreparacionDeLaConsolidacion preparacion,
        ServicioDeConsolidacion servicioDeConsolidacion,
        PoliticaDeLineaDeCorte politicaDeLineaDeCorte,
        IUsuarioActual usuario,
        IReloj reloj)
    {
        _repositorio = evaluaciones;
        _evaluaciones = new EvaluacionDelUsuario(evaluaciones, ciclos, usuario);
        _ciclos = ciclos;
        _lectura = lectura;
        _lecturaDeRevision = lecturaDeRevision;
        _rankings = rankings;
        _preparacion = preparacion;
        _servicioDeConsolidacion = servicioDeConsolidacion;
        _politicaDeLineaDeCorte = politicaDeLineaDeCorte;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<EvaluacionEnviadaDto>> Handle(EnviarEvaluacion c, CancellationToken ct)
    {
        // Lectura inicial AsNoTracking: conoce dueño y tipo antes de bloquear sin contaminar el ChangeTracker
        // (HU-22 decisión 5). La evaluación adicional sigue la rama de recálculo y resolución.
        var fila = await _lectura.UnaDelEvaluador(_usuario.Id, new EvaluacionId(c.EvaluacionId), ct);
        if (fila is null)
            return EvaluacionErrors.NoEncontrado;

        return fila.EsAdicional
            ? await EnviarAdicional(c, fila, ct)
            : await EnviarOrdinaria(c, ct);
    }

    /// <summary>Envío ordinario de HU-18: sin cambios de comportamiento ni recálculo del ranking.</summary>
    private async Task<Result<EvaluacionEnviadaDto>> EnviarOrdinaria(EnviarEvaluacion c, CancellationToken ct)
    {
        var propia = await NotasDeLaSolicitud.Cargar(_evaluaciones, c, ct);
        if (propia.EsFallo)
            return propia.Error;
        var (evaluacion, ciclo, notas) = propia.Valor;

        var resultado = evaluacion.Enviar(notas, ciclo.Rubrica, ciclo.Periodo, _reloj.Ahora);
        return resultado.EsFallo ? resultado.Error : Enviada(evaluacion);
    }

    /// <summary>
    /// Envío de la adicional (HU-22 decisión 5, CA-22.1, RD-95): prepara Áreas 1 y 3 antes de bloquear; toma
    /// evaluación → ciclo con FOR UPDATE; envía en memoria; sustituye la proyección de esta adicional por el agregado
    /// ya Enviada; recalcula todo el ranking y resuelve la discrepancia en la misma transacción.
    /// </summary>
    private async Task<Result<EvaluacionEnviadaDto>> EnviarAdicional(
        EnviarEvaluacion c, EvaluacionDelEvaluador fila, CancellationToken ct)
    {
        var datos = await _preparacion.PrepararDatos(fila.ProgramaId.Valor, fila.CicloId.Valor, ct);
        if (datos.EsFallo)
            return datos.Error; // un fallo externo ocurre antes de mutar la evaluación

        var adicional = await _repositorio.ObtenerParaModificar(fila.EvaluacionId, ct);
        if (adicional is null || adicional.EvaluadorId != _usuario.Id || !adicional.EsAdicional)
            return EvaluacionErrors.NoEncontrado;

        var ciclo = await _ciclos.ObtenerParaModificar(fila.CicloId, ct);
        if (ciclo is null)
            return EvaluacionErrors.NoEncontrado;

        var ahora = _reloj.Ahora;
        var envio = adicional.Enviar(
            NotasDeLaSolicitud.Traducir(c.Notas ?? Array.Empty<NotaSolicitada>()),
            ciclo.Rubrica, ciclo.Periodo, ahora);
        if (envio.EsFallo)
            return envio.Error;

        // La lectura AsNoTracking del ciclo aún no ve el envío sin confirmar: se sustituye su fila por el agregado.
        var evaluaciones = (await _lecturaDeRevision.EvaluacionesDelCiclo(ciclo.Id, ct))
            .Where(e => e.EvaluacionId != adicional.Id)
            .Append(EnRevision(adicional))
            .ToList();

        var entradas = _preparacion.ComponerEntradas(datos.Valor, evaluaciones);
        if (entradas.EsFallo)
            return entradas.Error;

        var ranking = await _rankings.ObtenerDelCiclo(ciclo.Id, ct);
        if (ranking is null)
            return RankingErrors.NoEncontrado;

        var recalculado = ranking.RecalcularYResolverPorEvaluacionAdicional(
            ciclo, adicional.PostulacionId, adicional.Id, adicional.EvaluadorId, entradas.Valor,
            PreparacionDeLaConsolidacion.Condiciones(datos.Valor),
            _servicioDeConsolidacion, _politicaDeLineaDeCorte, ahora);
        if (recalculado.EsFallo)
            return recalculado.Error;

        return Enviada(adicional);
    }

    private static EvaluacionEnviadaDto Enviada(Evaluacion evaluacion) =>
        new(evaluacion.Id.Valor, evaluacion.Estado.ToString(), evaluacion.Puntaje!.Valor,
            evaluacion.EnviadaEn!.Value);

    private static EvaluacionEnRevision EnRevision(Evaluacion evaluacion) => new(
        evaluacion.Id,
        evaluacion.PostulacionId,
        evaluacion.EvaluadorId,
        evaluacion.Estado,
        evaluacion.Puntaje?.Valor,
        evaluacion.Notas.Select(n => new NotaEnRevision(n.CriterioId, n.Puntuacion, n.Comentario?.Texto)).ToList());
}

// ── Piezas comunes ──────────────────────────────────────────────────────────────────────────────

/// <summary>
/// Forma de la solicitud (400): evaluación y notas presentes, criterios sin repetir, puntuación no negativa con hasta
/// 2 decimales y comentario de hasta 2000 caracteres (RD-67). El rango y la completitud los decide el negocio (422).
/// </summary>
public abstract class ValidadorDeNotas<T> : AbstractValidator<T> where T : ISolicitudDeNotas
{
    protected ValidadorDeNotas()
    {
        RuleFor(c => c.EvaluacionId).NotEmpty().WithMessage("Debe indicar la evaluación.");
        RuleFor(c => c.Notas).NotNull().WithMessage("Debe enviar las notas de la evaluación.");
        RuleFor(c => c.Notas)
            .Must(notas => notas!.Select(n => n.CriterioId).Distinct().Count() == notas!.Count)
            .When(c => c.Notas is not null)
            .WithMessage("Cada criterio puede aparecer una sola vez.");
        RuleForEach(c => c.Notas).ChildRules(nota =>
        {
            nota.RuleFor(n => n.CriterioId).NotEmpty().WithMessage("Debe indicar el criterio de cada nota.");
            nota.RuleFor(n => n.Puntuacion!.Value)
                .GreaterThanOrEqualTo(0m).WithMessage("La puntuación no puede ser negativa.")
                .Must(p => decimal.Round(p, 2) == p).WithMessage("La puntuación admite hasta 2 decimales.")
                .When(n => n.Puntuacion is not null);
            nota.RuleFor(n => n.Comentario).MaximumLength(Comentario.LargoMaximo)
                .WithMessage($"El comentario admite hasta {Comentario.LargoMaximo} caracteres.");
        });
    }
}

/// <summary>Carga la evaluación propia con su ciclo y traduce las notas de la solicitud al dominio.</summary>
internal static class NotasDeLaSolicitud
{
    public static async Task<Result<(Evaluacion Evaluacion, CicloDeEvaluacion Ciclo, IReadOnlyCollection<NotaDeCriterio> Notas)>>
        Cargar(EvaluacionDelUsuario evaluaciones, ISolicitudDeNotas solicitud, CancellationToken ct)
    {
        var propia = await evaluaciones.Obtener(solicitud.EvaluacionId, ct);
        if (propia.EsFallo)
            return propia.Error;

        // Una evaluación siempre nace con su ciclo de evaluación (HU-16); sin él no hay rúbrica que aplicar.
        var (evaluacion, ciclo) = propia.Valor;
        if (ciclo is null)
            return EvaluacionErrors.NoEncontrado;

        return (evaluacion, ciclo, Traducir(solicitud.Notas ?? Array.Empty<NotaSolicitada>()));
    }

    /// <summary>El comentario en blanco cuenta como ausente; el resto se guarda recortado (RD-67).</summary>
    public static IReadOnlyCollection<NotaDeCriterio> Traducir(IEnumerable<NotaSolicitada> notas) =>
        notas.Select(n => new NotaDeCriterio(
                new CriterioId(n.CriterioId),
                n.Puntuacion,
                Comentario.Crear(n.Comentario) is { EsExito: true } comentario ? comentario.Valor : null))
            .ToList();
}
