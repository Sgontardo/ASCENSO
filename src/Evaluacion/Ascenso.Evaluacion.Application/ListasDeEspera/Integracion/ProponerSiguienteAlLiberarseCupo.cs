using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.ListasDeEspera.Integracion;

/// <summary>
/// Consume la liberación de cupo y presupuesto de Área 3/4 (<c>OfertaRechazada</c>, <c>OfertaExpirada</c> o
/// <c>BecaRevocada</c>) y propone la primera entrada <c>EnEspera</c> cuyo monto cabe, sin emitir la oferta ni
/// autoasignar (HU-24 CA-24.3 a CA-24.5, FA-1 a FA-3, FA-5, D-06, RD-103, RD-105, RD-106).
/// </summary>
public sealed record ProponerSiguienteAlLiberarseCupo(
    Guid EventoId,
    Guid CicloId,
    decimal MontoLiberado,
    MotivoDeLiberacionDeCupo Motivo)
    : IRequest<Result<ResultadoDeLiberacionDto>>, IComando;

public sealed class ProponerSiguienteAlLiberarseCupoValidator : AbstractValidator<ProponerSiguienteAlLiberarseCupo>
{
    public ProponerSiguienteAlLiberarseCupoValidator()
    {
        RuleFor(c => c.EventoId).NotEmpty().WithMessage("Debe indicar el evento de liberación de cupo.");
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
        RuleFor(c => c.MontoLiberado).GreaterThanOrEqualTo(0m)
            .WithMessage("El monto liberado no puede ser negativo.");
        RuleFor(c => c.Motivo).IsInEnum().WithMessage("El motivo de liberación de cupo no es válido.");
    }
}

public sealed class ProponerSiguienteAlLiberarseCupoHandler
    : IRequestHandler<ProponerSiguienteAlLiberarseCupo, Result<ResultadoDeLiberacionDto>>
{
    public const string Nombre = nameof(ProponerSiguienteAlLiberarseCupo);

    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IListaDeEsperaRepository _listas;
    private readonly IRegistroDeEventosProcesados _procesados;
    private readonly IReloj _reloj;

    public ProponerSiguienteAlLiberarseCupoHandler(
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

    public async Task<Result<ResultadoDeLiberacionDto>> Handle(
        ProponerSiguienteAlLiberarseCupo c, CancellationToken ct)
    {
        // RD-106: un evento ya procesado no vuelve a proponer a nadie ni duplica bitácora ni outbox.
        if (await _procesados.YaFueProcesado(c.EventoId, Nombre, ct))
            return new ResultadoDeLiberacionDto("YaProcesado", YaProcesado: true, null, null);

        // RD-106/RD-107: FOR UPDATE sobre el ciclo serializa liberaciones, retiros y cierre del mismo ciclo.
        var ciclo = await _ciclos.ObtenerParaModificar(new CicloId(c.CicloId), ct);
        if (ciclo is null)
            return CicloErrors.NoEncontrado;

        // RD-106: se revalida ya con el ciclo bloqueado. Dos entregas concurrentes del mismo EventoId pueden
        // pasar el chequeo previo antes de que la primera confirme; esta segunda lectura ve su fila y evita
        // proponer dos veces o chocar contra la PK de eventos_procesados.
        if (await _procesados.YaFueProcesado(c.EventoId, Nombre, ct))
            return new ResultadoDeLiberacionDto("YaProcesado", YaProcesado: true, null, null);

        var lista = await _listas.ObtenerDelCiclo(ciclo.Id, ct);
        if (lista is null)
            return ListaDeEsperaErrors.NoEncontrado;

        var monto = Dinero.Crear(c.MontoLiberado);
        if (monto.EsFallo)
            return monto.Error;

        var (resultado, entrada) = lista.ProponerSiguiente(monto.Valor, c.Motivo, _reloj.Ahora);

        await _procesados.MarcarProcesado(c.EventoId, Nombre, ct);

        return new ResultadoDeLiberacionDto(
            resultado.ToString(),
            YaProcesado: false,
            entrada?.PostulacionId.Valor,
            entrada?.Posicion);
    }
}
