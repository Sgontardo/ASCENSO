using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Infrastructure.Seguimiento;

/// <summary>SOLO Development y pruebas. En producción el arranque lo rechaza.</summary>
public sealed class ConsultaEstadoBecaSimulada : IConsultaEstadoBeca
{
    private readonly IUsuarioActual _usuario;
    private readonly IBecasParaPagosRepository? _replica;

    public ConsultaEstadoBecaSimulada(IUsuarioActual usuario, IBecasParaPagosRepository? replica = null)
    {
        _usuario = usuario;
        _replica = replica;
    }

    public Task<InformacionDeBeca?> ObtenerAsync(BecaId becaId, CancellationToken ct) =>
        Task.FromResult<InformacionDeBeca?>(
            _usuario.BecarioId is { } becarioId
                ? new InformacionDeBeca(becarioId, EstadoDeLaBeca.Activa)
                : null);

    public async Task<Result<EstadoBecaParaPagos>> EstadoParaPagosAsync(BecaId becaId, CancellationToken ct)
    {
        if (_replica is not null && await _replica.ObtenerAsync(becaId, ct) is { } beca)
        {
            var estado = Enum.Parse<EstadoDeBecaParaCalendario>(beca.Estado.ToString());
            return Result.Exito(new EstadoBecaParaPagos(becaId, estado));
        }

        return Result.Exito(new EstadoBecaParaPagos(becaId, EstadoDeBecaParaCalendario.Activa));
    }
}
