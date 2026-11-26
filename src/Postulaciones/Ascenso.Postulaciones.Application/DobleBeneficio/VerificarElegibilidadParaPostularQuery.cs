using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using MediatR;

namespace Ascenso.Postulaciones.Application.DobleBeneficio;

public sealed record VerificarElegibilidadParaPostularQuery(Guid CicloId)
    : IConsulta<VerificacionDobleBeneficioDto>;

public sealed class VerificarElegibilidadParaPostularQueryHandler(
    IContextoDeUsuario usuario,
    IRepositorioDePostulantes postulantes,
    VerificadorDeDobleBeneficio verificador)
    : IRequestHandler<VerificarElegibilidadParaPostularQuery, Result<VerificacionDobleBeneficioDto>>
{
    public async Task<Result<VerificacionDobleBeneficioDto>> Handle(
        VerificarElegibilidadParaPostularQuery request,
        CancellationToken cancellationToken)
    {
        var cuentaResult = CuentaId.Crear(usuario.CuentaId);
        if (cuentaResult.EsFallido)
            return Result.Fallo<VerificacionDobleBeneficioDto>(cuentaResult.Error);

        var postulante = await postulantes.ObtenerPorCuentaAsync(cuentaResult.Valor, cancellationToken);
        if (postulante is null)
            return PostulanteErrors.NoEncontrado;

        return await verificador.VerificarAsync(
            postulante.Id,
            request.CicloId,
            registrarBloqueo: false,
            cancellationToken);
    }
}
