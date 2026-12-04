using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using MediatR;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class ObtenerHistorialDeDatosDePagoHandler
    : IRequestHandler<ObtenerHistorialDeDatosDePago, Result<HistorialDatosDePagoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDatosDePagoQueries _queries;

    public ObtenerHistorialDeDatosDePagoHandler(IUsuarioActual usuario, IDatosDePagoQueries queries)
    {
        _usuario = usuario;
        _queries = queries;
    }

    public async Task<Result<HistorialDatosDePagoDto>> Handle(
        ObtenerHistorialDeDatosDePago consulta, CancellationToken ct)
    {
        var actor = DatosDePagoMapeo.ResolverActor(
            _usuario, consulta.ComoFinanzas, consulta.BecarioIdObjetivo);
        if (actor.EsFallo)
            return Result.Fallo<HistorialDatosDePagoDto>(actor.Error);

        var dto = await _queries.ObtenerHistorialAsync(actor.Valor.BecarioId, ct);
        return dto is null
            ? Result.Fallo<HistorialDatosDePagoDto>(DatosDePagoErrors.NoEncontrado())
            : Result.Exito(dto);
    }
}
