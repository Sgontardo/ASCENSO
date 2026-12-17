using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulantes.Consultas;

public sealed record NombreDePersonaDto(string Nombre);
public sealed record ObtenerNombreInterno(Guid PersonaId) : IConsulta<NombreDePersonaDto>;

public interface INombreDeCuentaPort
{
    Task<Result<NombreDePersonaDto>> Obtener(Guid cuentaId, CancellationToken ct);
}

public sealed class ObtenerNombreInternoHandler(IRepositorioDePostulantes postulantes, INombreDeCuentaPort nombres)
    : IRequestHandler<ObtenerNombreInterno, Result<NombreDePersonaDto>>
{
    public async Task<Result<NombreDePersonaDto>> Handle(ObtenerNombreInterno consulta, CancellationToken ct)
    {
        if (consulta.PersonaId == Guid.Empty)
            return PostulanteErrors.NoEncontrado;
        var postulante = await postulantes.ObtenerPorIdAsync(PostulanteId.Desde(consulta.PersonaId), ct);
        if (postulante is null || !Guid.TryParse(postulante.CuentaId.Valor, out var cuentaId) || cuentaId == Guid.Empty)
            return PostulanteErrors.NoEncontrado;
        return await nombres.Obtener(cuentaId, ct);
    }
}
