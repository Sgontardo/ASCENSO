using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed record AplicarRevocacionDeBeca(FinDeBeca Datos) : IComando;

public sealed class BecaRevocadaHandler(CancelarDesembolsosDeBecaTerminada servicio)
    : IRequestHandler<AplicarRevocacionDeBeca, Result>
{
    public Task<Result> Handle(AplicarRevocacionDeBeca comando, CancellationToken ct) =>
        servicio.AplicarAsync(comando.Datos, CausaDeCancelacion.Revocacion, ct);
}
