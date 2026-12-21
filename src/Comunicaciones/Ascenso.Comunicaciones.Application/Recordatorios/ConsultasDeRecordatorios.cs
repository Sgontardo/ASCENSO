using Ascenso.Comunicaciones.Application.Abstracciones;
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
    private readonly IUsuarioActual _usuario;
    private readonly IAutorizacion _autorizacion;

    public ManejadorDeConsultaDePolitica(IPoliticasDeComunicacionRepository politicas, IHorarioDeLaFundacion horario,
        IUsuarioActual usuario, IAutorizacion autorizacion)
    {
        _politicas = politicas;
        _horario = horario;
        _usuario = usuario;
        _autorizacion = autorizacion;
    }

    public async Task<Result<PoliticaDeComunicacionDto>> Handle(ObtenerPoliticaDeComunicacion consulta, CancellationToken ct)
    {
        var contexto = await _autorizacion.ObtenerAsync(_usuario.Id, _usuario.Rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        if (!contexto.Valor.Tiene(PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma)
            || !contexto.Valor.CubrePrograma(consulta.ProgramaId))
            return Error.AccesoDenegado;

        var politica = await _politicas.ObtenerAsync(consulta.ProgramaId, ct)
                       ?? PoliticaDeComunicacion.PorDefecto(consulta.ProgramaId, DateTimeOffset.MinValue);
        return ManejadoresDeRecordatorios.Dto(politica, _horario.Hoy);
    }
}
