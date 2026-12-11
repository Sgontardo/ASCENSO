using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using MediatR;

namespace Ascenso.Evaluacion.Application.ListasDeEspera.Integracion;

public sealed record ReintegrarTrasReversionDeOferta(Guid EventoId, Guid CicloId, Guid PostulacionId, Guid OfertaId)
    : IRequest<Result<ResultadoDeRetiroDto>>, IComando;

public sealed class ReintegrarTrasReversionDeOfertaHandler(ICicloDeEvaluacionRepository ciclos,
    IListaDeEsperaRepository listas, IRegistroDeEventosProcesados procesados)
    : IRequestHandler<ReintegrarTrasReversionDeOferta, Result<ResultadoDeRetiroDto>>
{
    private const string Nombre = nameof(ReintegrarTrasReversionDeOferta);

    public async Task<Result<ResultadoDeRetiroDto>> Handle(ReintegrarTrasReversionDeOferta comando, CancellationToken ct)
    {
        var ciclo = await ciclos.ObtenerParaModificar(new CicloId(comando.CicloId), ct);
        if (ciclo is null) return CicloErrors.NoEncontrado;
        if (await procesados.YaFueProcesado(comando.EventoId, Nombre, ct))
            return new ResultadoDeRetiroDto(Procesado: true, Retirada: false);

        var lista = await listas.ObtenerDelCiclo(ciclo.Id, ct);
        if (lista is null) return ListaDeEsperaErrors.NoEncontrado;
        var reintegrada = lista.RevertirOfertaEmitida(new PostulacionId(comando.PostulacionId), comando.OfertaId);
        if (reintegrada.EsFallo) return reintegrada.Error;

        // El identificador del evento original de Gestión es la oferta. Una entrega tardía ya no puede llamarla.
        var retiro = RetirarDeListaDeEsperaAlEmitirOfertaHandler.Nombre;
        if (!await procesados.YaFueProcesado(comando.OfertaId, retiro, ct))
            await procesados.MarcarProcesado(comando.OfertaId, retiro, ct);
        await procesados.MarcarProcesado(comando.EventoId, Nombre, ct);
        return new ResultadoDeRetiroDto(Procesado: true, Retirada: reintegrada.Valor);
    }
}
