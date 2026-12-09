using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Otorgamiento;

/// <summary>
/// Comando de integración originado por <c>OfertaAceptada</c> de Programas (Área 3, design.md §3 y §4).
/// </summary>
public sealed record ProcesarOfertaAceptada(
    Guid EventoId,
    Guid BecaId,
    Guid OfertaId,
    Guid BecarioId,
    Guid? PersonaId,
    Guid? PostulanteId,
    Guid ProgramaId,
    Guid UniversidadId,
    Guid PeriodoAcademicoId,
    string? Periodo,
    decimal MontoPorPeriodo,
    string? Moneda,
    int DuracionEnPeriodos,
    bool ExigeCompromiso,
    Guid? ActorId = null,
    string? ActorRol = null,
    DateTimeOffset? OcurridoEn = null) : IComando
{
    public Guid ResolverPersonaId() =>
        PersonaId is { } p && p != Guid.Empty ? p
        : PostulanteId is { } post && post != Guid.Empty ? post
        : Guid.Empty;
}

public sealed class ProcesarOfertaAceptadaValidator : AbstractValidator<ProcesarOfertaAceptada>
{
    public ProcesarOfertaAceptadaValidator()
    {
        RuleFor(x => x.EventoId).NotEmpty().WithMessage("El eventoId es obligatorio.");
        RuleFor(x => x.BecaId).NotEmpty().WithMessage("El becaId es obligatorio.");
        RuleFor(x => x.OfertaId).NotEmpty().WithMessage("El ofertaId es obligatorio.");
        RuleFor(x => x.BecarioId).NotEmpty().WithMessage("El becarioId es obligatorio.");
        RuleFor(x => x.ResolverPersonaId()).NotEmpty().WithMessage("Debe informarse personaId o postulanteId.");
        RuleFor(x => x.ProgramaId).NotEmpty().WithMessage("El programaId es obligatorio.");
        RuleFor(x => x.UniversidadId).NotEmpty().WithMessage("El universidadId es obligatorio.");
        RuleFor(x => x.PeriodoAcademicoId).NotEmpty().WithMessage("El periodoAcademicoId es obligatorio.");
        RuleFor(x => x.MontoPorPeriodo).GreaterThan(0m).WithMessage("El monto por periodo debe ser mayor a cero.");
        RuleFor(x => x.DuracionEnPeriodos).GreaterThan(0).WithMessage("La duración en periodos debe ser mayor a cero.");
    }
}

public sealed class ProcesarOfertaAceptadaHandler(
    IBecaRepository becas,
    IRegistroDeEventosProcesados eventosProcesados,
    IConsultaDePeriodos consultaDePeriodos,
    IReloj reloj,
    OpcionesDeGestionDeBecas opciones)
    : IRequestHandler<ProcesarOfertaAceptada, Result>
{
    public const string NombreManejador = "ProcesarOfertaAceptada";

    public async Task<Result> Handle(ProcesarOfertaAceptada request, CancellationToken cancellationToken)
    {
        if (request.EventoId == Guid.Empty)
            return Error.Validacion("El eventoId es obligatorio.");

        if (await eventosProcesados.YaFueProcesadoAsync(request.EventoId, NombreManejador, cancellationToken))
            return Result.Exito();

        var personaGuid = request.ResolverPersonaId();
        if (request.BecaId == Guid.Empty
            || request.OfertaId == Guid.Empty
            || request.BecarioId == Guid.Empty
            || personaGuid == Guid.Empty
            || request.ProgramaId == Guid.Empty
            || request.UniversidadId == Guid.Empty
            || request.PeriodoAcademicoId == Guid.Empty)
        {
            return Error.Validacion("Faltan identificadores obligatorios en OfertaAceptada.");
        }

        var codigoMoneda = string.IsNullOrWhiteSpace(request.Moneda) ? opciones.MonedaPorDefecto : request.Moneda;
        var montoResult = Dinero.Crear(request.MontoPorPeriodo, codigoMoneda);
        if (montoResult.EsFallo)
            return montoResult.Error;

        var ofertaId = new OfertaId(request.OfertaId);
        var becaId = new BecaId(request.BecaId);

        // Idempotencia por OfertaId (INV-BEC-13): una sola beca por oferta aceptada.
        var existentePorOferta = await becas.ObtenerPorOfertaIdAsync(ofertaId, cancellationToken);
        if (existentePorOferta is not null)
        {
            await eventosProcesados.MarcarProcesadoAsync(request.EventoId, NombreManejador, reloj.Ahora, cancellationToken);
            return Result.Exito();
        }

        var existentePorId = await becas.ObtenerPorIdAsync(becaId, cancellationToken);
        if (existentePorId is not null)
        {
            if (existentePorId.OfertaId == ofertaId)
            {
                await eventosProcesados.MarcarProcesadoAsync(request.EventoId, NombreManejador, reloj.Ahora, cancellationToken);
                return Result.Exito();
            }

            return Error.Conflicto($"Ya existe una beca con id '{request.BecaId}' asociada a otra oferta.");
        }

        var periodoResult = !string.IsNullOrWhiteSpace(request.Periodo)
            ? PeriodoAcademico.Crear(request.Periodo)
            : await consultaDePeriodos.ObtenerPorIdAsync(request.PeriodoAcademicoId, cancellationToken);
        if (periodoResult.EsFallo)
            return periodoResult.Error;

        var actorId = request.ActorId is { } a && a != Guid.Empty ? a : personaGuid;
        var actorRol = string.IsNullOrWhiteSpace(request.ActorRol) ? "Integracion" : request.ActorRol;
        var instante = request.OcurridoEn is { } t && t != default ? t : reloj.Ahora;

        var decisionResult = ContextoDeDecision.Crear(
            actorId,
            actorRol,
            instante,
            $"Oferta {request.OfertaId} aceptada");
        if (decisionResult.EsFallo)
            return decisionResult.Error;

        var datos = new DatosDeOtorgamiento(
            becaId,
            ofertaId,
            new BecarioId(request.BecarioId),
            new PersonaId(personaGuid),
            new ProgramaId(request.ProgramaId),
            new UniversidadId(request.UniversidadId),
            periodoResult.Valor,
            request.PeriodoAcademicoId,
            montoResult.Valor,
            request.DuracionEnPeriodos,
            request.ExigeCompromiso);

        var otorgamiento = Beca.Otorgar(datos, decisionResult.Valor);
        if (otorgamiento.EsFallo)
            return otorgamiento.Error;

        await becas.GuardarAsync(otorgamiento.Valor, cancellationToken);
        await eventosProcesados.MarcarProcesadoAsync(request.EventoId, NombreManejador, reloj.Ahora, cancellationToken);
        return Result.Exito();
    }
}
