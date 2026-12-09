using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Otorgamiento;

public static class OtorgamientoErrors
{
    public const string PrefijoTransitorio = "Transitorio.";
    public const string CodigoBecaAunNoExiste = "Transitorio.BecaAunNoExiste";
    public const string CodigoCalendarioNoDisponible = "Transitorio.CalendarioNoDisponible";
    public const string CodigoPeriodoAunNoDisponible = "Transitorio.PeriodoAunNoDisponible";

    /// <summary>
    /// Indica que <c>CompromisoAprobado</c> llegó antes que <c>OfertaAceptada</c>. No se marca el evento
    /// como procesado y la capa HTTP responde <c>503 Service Unavailable</c> para reintento del outbox (design.md §4).
    /// </summary>
    public static Error BecaAunNoExiste(Guid becaId) =>
        new(CodigoBecaAunNoExiste, $"La beca '{becaId}' aún no está registrada; reintentar tras procesar OfertaAceptada.");

    public static Error CalendarioNoDisponible(string detalle) =>
        new(CodigoCalendarioNoDisponible, $"No fue posible consultar el Calendario Académico: {detalle}");

    public static Error PeriodoAunNoDisponible(Guid periodoAcademicoId) =>
        new(CodigoPeriodoAunNoDisponible, $"El periodo académico '{periodoAcademicoId}' aún no existe en Calendario.");

    public static bool EsFalloTransitorio(Error error) =>
        error.Codigo.StartsWith(PrefijoTransitorio, StringComparison.Ordinal);
}

/// <summary>
/// Comando de integración originado por <c>CompromisoAprobado</c> de Programas (Área 3, design.md §3 y §4).
/// </summary>
public sealed record ProcesarCompromisoAprobado(
    Guid EventoId,
    Guid CompromisoId,
    Guid BecaId,
    Guid BecarioId,
    Guid ProgramaId,
    Guid CoordinadorId,
    string? ActorRol = null,
    DateTimeOffset? OcurridoEn = null) : IComando;

public sealed class ProcesarCompromisoAprobadoValidator : AbstractValidator<ProcesarCompromisoAprobado>
{
    public ProcesarCompromisoAprobadoValidator()
    {
        RuleFor(x => x.EventoId).NotEmpty().WithMessage("El eventoId es obligatorio.");
        RuleFor(x => x.CompromisoId).NotEmpty().WithMessage("El compromisoId es obligatorio.");
        RuleFor(x => x.BecaId).NotEmpty().WithMessage("El becaId es obligatorio.");
        RuleFor(x => x.BecarioId).NotEmpty().WithMessage("El becarioId es obligatorio.");
        RuleFor(x => x.ProgramaId).NotEmpty().WithMessage("El programaId es obligatorio.");
        RuleFor(x => x.CoordinadorId).NotEmpty().WithMessage("El coordinadorId es obligatorio.");
    }
}

public sealed class ProcesarCompromisoAprobadoHandler(
    IBecaRepository becas,
    IRegistroDeEventosProcesados eventosProcesados,
    IReloj reloj)
    : IRequestHandler<ProcesarCompromisoAprobado, Result>
{
    public const string NombreManejador = "ProcesarCompromisoAprobado";

    public async Task<Result> Handle(ProcesarCompromisoAprobado request, CancellationToken cancellationToken)
    {
        if (request.EventoId == Guid.Empty
            || request.CompromisoId == Guid.Empty
            || request.BecaId == Guid.Empty
            || request.BecarioId == Guid.Empty
            || request.ProgramaId == Guid.Empty
            || request.CoordinadorId == Guid.Empty)
        {
            return Error.Validacion("Faltan identificadores obligatorios en CompromisoAprobado.");
        }

        if (await eventosProcesados.YaFueProcesadoAsync(request.EventoId, NombreManejador, cancellationToken))
            return Result.Exito();

        var beca = await becas.ObtenerPorIdConBloqueoAsync(new BecaId(request.BecaId), cancellationToken);
        if (beca is null)
            return OtorgamientoErrors.BecaAunNoExiste(request.BecaId);

        if (beca.BecarioId.Valor != request.BecarioId || beca.ProgramaId.Valor != request.ProgramaId)
            return Error.Conflicto("Los identificadores becarioId o programaId no coinciden con la beca registrada.");

        var actorRol = string.IsNullOrWhiteSpace(request.ActorRol) ? "Coordinador" : request.ActorRol;
        var instante = request.OcurridoEn is { } t && t != default ? t : reloj.Ahora;

        var decisionResult = ContextoDeDecision.Crear(
            request.CoordinadorId,
            actorRol,
            instante,
            $"Compromiso {request.CompromisoId} aprobado");
        if (decisionResult.EsFallo)
            return decisionResult.Error;

        var estabaOtorgada = beca.Estado != Domain.CicloDeVida.Becas.EstadoBeca.Activa;
        var activacion = beca.Activar(decisionResult.Valor);
        if (activacion.EsFallo)
            return activacion.Error;

        if (estabaOtorgada)
            await becas.GuardarAsync(beca, cancellationToken);

        await eventosProcesados.MarcarProcesadoAsync(request.EventoId, NombreManejador, reloj.Ahora, cancellationToken);
        return Result.Exito();
    }
}
