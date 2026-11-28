using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Infrastructure.Seguimiento;

/// <summary>SOLO Development y pruebas. En producción el arranque lo rechaza.</summary>
public sealed class ConsultaEstadoBecaSimulada : IConsultaEstadoBeca
{
    private readonly IUsuarioActual _usuario;

    public ConsultaEstadoBecaSimulada(IUsuarioActual usuario) => _usuario = usuario;

    public Task<InformacionDeBeca?> ObtenerAsync(BecaId becaId, CancellationToken ct) =>
        Task.FromResult<InformacionDeBeca?>(
            _usuario.BecarioId is { } becarioId
                ? new InformacionDeBeca(becarioId, EstadoDeLaBeca.Activa)
                : null);
}
