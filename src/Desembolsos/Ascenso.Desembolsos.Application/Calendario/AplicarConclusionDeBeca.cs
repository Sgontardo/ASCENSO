using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed record AplicarConclusionDeBeca(FinDeBeca Datos) : IComando;

public sealed class BecaConcluidaHandler(CancelarDesembolsosDeBecaTerminada servicio)
    : IRequestHandler<AplicarConclusionDeBeca, Result>
{
    public Task<Result> Handle(AplicarConclusionDeBeca comando, CancellationToken ct) =>
        servicio.AplicarAsync(comando.Datos, CausaDeCancelacion.Conclusion, ct);
}
