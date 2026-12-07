using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using MediatR;

namespace Ascenso.Comunicaciones.Application.Recordatorios;

/// <summary>Antelaciones del programa: las de hoy y, si hay un cambio programado, las que rigen desde mañana.</summary>
public sealed record ObtenerPoliticaDeComunicacion(Guid ProgramaId) : IRequest<Result<PoliticaDeComunicacionDto>>;

internal sealed class ManejadorDeConsultaDePolitica : IRequestHandler<ObtenerPoliticaDeComunicacion, Result<PoliticaDeComunicacionDto>>
{
    private readonly IPoliticasDeComunicacionRepository _politicas;
    private readonly IHorarioDeLaFundacion _horario;

    public ManejadorDeConsultaDePolitica(IPoliticasDeComunicacionRepository politicas, IHorarioDeLaFundacion horario)
    {
        _politicas = politicas;
        _horario = horario;
    }

    public async Task<Result<PoliticaDeComunicacionDto>> Handle(ObtenerPoliticaDeComunicacion consulta, CancellationToken ct)
    {
        var politica = await _politicas.ObtenerAsync(consulta.ProgramaId, ct)
                       ?? PoliticaDeComunicacion.PorDefecto(consulta.ProgramaId, DateTimeOffset.MinValue);
        return ManejadoresDeRecordatorios.Dto(politica, _horario.Hoy);
    }
}
