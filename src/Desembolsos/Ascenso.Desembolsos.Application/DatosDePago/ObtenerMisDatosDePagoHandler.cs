using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class ObtenerMisDatosDePagoHandler : IRequestHandler<ObtenerMisDatosDePago, Result<DatosDePagoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDatosDePagoQueries _queries;

    public ObtenerMisDatosDePagoHandler(IUsuarioActual usuario, IDatosDePagoQueries queries)
    {
        _usuario = usuario;
        _queries = queries;
    }

    public async Task<Result<DatosDePagoDto>> Handle(ObtenerMisDatosDePago consulta, CancellationToken ct)
    {
        if (_usuario.BecarioId is not { } becarioId)
            return Result.Fallo<DatosDePagoDto>(Error.AccesoDenegado);

        var dto = await _queries.ObtenerMisDatosAsync(becarioId, ct);

        return dto is null
            ? Result.Fallo<DatosDePagoDto>(Error.NoEncontrado("Aún no ha registrado sus datos de pago."))
            : Result.Exito(dto);
    }
}
