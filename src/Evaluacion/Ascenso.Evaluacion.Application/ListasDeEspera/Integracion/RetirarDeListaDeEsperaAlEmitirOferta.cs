using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.ListasDeEspera.Integracion;

/// <summary>
/// Consume <c>OfertaEmitida</c> desde Área 3: retira la postulación de las pendientes pasándola a <c>Llamada</c>,
/// conservando el orden relativo y las posiciones de las demás (HU-24 paso 7, RD-104, RD-106).
/// </summary>
public sealed record RetirarDeListaDeEsperaAlEmitirOferta(
    Guid EventoId,
    Guid CicloId,
    Guid PostulacionId,
    Guid? OfertaId = null)
    : IRequest<Result<ResultadoDeRetiroDto>>, IComando;

public sealed class RetirarDeListaDeEsperaAlEmitirOfertaValidator
    : AbstractValidator<RetirarDeListaDeEsperaAlEmitirOferta>
{
    public RetirarDeListaDeEsperaAlEmitirOfertaValidator()
    {
        RuleFor(c => c.EventoId).NotEmpty().WithMessage("Debe indicar el evento de oferta emitida.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.PostulacionId).NotEmpty().WithMessage("Debe indicar la postulación.");
    }
}

public sealed class RetirarDeListaDeEsperaAlEmitirOfertaHandler
    : IRequestHandler<RetirarDeListaDeEsperaAlEmitirOferta, Result<ResultadoDeRetiroDto>>
{
    public const string Nombre = nameof(RetirarDeListaDeEsperaAlEmitirOferta);

    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IListaDeEsperaRepository _listas;
    private readonly IRegistroDeEventosProcesados _procesados;
    private readonly IReloj _reloj;

    public RetirarDeListaDeEsperaAlEmitirOfertaHandler(
        ICicloDeEvaluacionRepository ciclos,
        IListaDeEsperaRepository listas,
        IRegistroDeEventosProcesados procesados,
        IReloj reloj)
    {
        _ciclos = ciclos;
        _listas = listas;
        _procesados = procesados;
        _reloj = reloj;
    }

    public async Task<Result<ResultadoDeRetiroDto>> Handle(
        RetirarDeListaDeEsperaAlEmitirOferta c, CancellationToken ct)
    {
        // RD-106: entrega repetida del mismo evento: no-op exitoso sin volver a cargar ni mutar la lista.
        if (await _procesados.YaFueProcesado(c.EventoId, Nombre, ct))
            return new ResultadoDeRetiroDto(Procesado: true, Retirada: false);

        var ciclo = await _ciclos.ObtenerParaModificar(new CicloId(c.CicloId), ct);
        if (ciclo is null)
            return CicloErrors.NoEncontrado;

        // RD-106: revalidación bajo el lock para que dos entregas concurrentes del mismo EventoId terminen
        // idempotentes en vez de chocar contra la PK de eventos_procesados.
        if (await _procesados.YaFueProcesado(c.EventoId, Nombre, ct))
            return new ResultadoDeRetiroDto(Procesado: true, Retirada: false);

        var lista = await _listas.ObtenerDelCiclo(ciclo.Id, ct);
        if (lista is null)
            return ListaDeEsperaErrors.NoEncontrado;

        var retirada = lista.RegistrarOfertaEmitida(new PostulacionId(c.PostulacionId), _reloj.Ahora, c.OfertaId);

        await _procesados.MarcarProcesado(c.EventoId, Nombre, ct);
        return new ResultadoDeRetiroDto(Procesado: true, Retirada: retirada);
    }
}
