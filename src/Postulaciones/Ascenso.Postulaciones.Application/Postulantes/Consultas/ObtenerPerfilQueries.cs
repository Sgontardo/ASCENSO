using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulantes.Consultas;

public sealed record ObtenerMiPerfilQuery : IConsulta<PerfilDto>;

public sealed class ObtenerMiPerfilQueryHandler(
    IContextoDeUsuario usuario,
    IRepositorioDePostulantes repositorio)
    : IRequestHandler<ObtenerMiPerfilQuery, Result<PerfilDto>>
{
    public async Task<Result<PerfilDto>> Handle(ObtenerMiPerfilQuery request, CancellationToken cancellationToken)
    {
        var cuentaResult = CuentaId.Crear(usuario.CuentaId);
        if (cuentaResult.EsFallido)
            return Result.Fallo<PerfilDto>(cuentaResult.Error);

        var postulante = await repositorio.ObtenerPorCuentaAsync(cuentaResult.Valor, cancellationToken);
        if (postulante is null)
            return PostulanteErrors.NoEncontrado;

        return PerfilDto.Desde(postulante, incluirSocioeconomicos: true);
    }
}

public sealed record ObtenerPerfilPostulanteQuery(Guid PostulanteId) : IConsulta<PerfilDto>;

public sealed class ObtenerPerfilPostulanteQueryHandler(
    IContextoDeUsuario usuario,
    IRepositorioDePostulantes repositorio,
    IAutorizacion? autorizacion = null)
    : IRequestHandler<ObtenerPerfilPostulanteQuery, Result<PerfilDto>>
{
    public async Task<Result<PerfilDto>> Handle(ObtenerPerfilPostulanteQuery request, CancellationToken cancellationToken)
    {
        var id = PostulanteId.Desde(request.PostulanteId);
        var postulante = await repositorio.ObtenerPorIdAsync(id, cancellationToken);
        if (postulante is null)
            return PostulanteErrors.NoEncontrado;

        var esDueno = string.Equals(usuario.CuentaId, postulante.CuentaId.Valor, StringComparison.Ordinal);
        if (esDueno)
            return PerfilDto.Desde(postulante, incluirSocioeconomicos: true);

        if (autorizacion is null)
        {
            var esCoordinadorResponsable = usuario.EsCoordinador &&
                usuario.ProgramasAutorizados.Count > 0 &&
                await repositorio.TienePostulacionEnviadaEnProgramasAsync(
                    postulante.Id, usuario.ProgramasAutorizados, cancellationToken);
            return PerfilDto.Desde(postulante, incluirSocioeconomicos: esCoordinadorResponsable);
        }

        if (string.IsNullOrWhiteSpace(usuario.CuentaId))
            return AutorizacionErrors.SinPermiso;
        _ = Guid.TryParse(usuario.CuentaId, out var usuarioId);

        Result<ContextoDeAutorizacion> accesoResultado;
        try
        {
            accesoResultado = await autorizacion.ObtenerAsync(
                usuarioId, usuario.RolParaAutorizacion(), cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
            && ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return AutorizacionErrors.NoDisponible;
        }
        if (accesoResultado.EsFallido)
            return accesoResultado.Error;

        var acceso = accesoResultado.Valor;
        if (!acceso.Activo)
            return AutorizacionErrors.SinPermiso;

        // El comité consulta estos datos exclusivamente en el expediente de evaluación.
        // Un alcance global por sí solo no acredita una postulación enviada a cargo del usuario.
        var incluirSocioeconomicos = !string.Equals(acceso.Tipo, "MiembroDelComite", StringComparison.Ordinal) &&
            !string.Equals(usuario.RolParaAutorizacion(), "MiembroDelComite", StringComparison.Ordinal) &&
            acceso.Tiene(PermisosDePostulaciones.VerDatosSocioeconomicos) &&
            acceso.Programas.Count > 0 &&
            await repositorio.TienePostulacionEnviadaEnProgramasAsync(
                postulante.Id, acceso.Programas.ToArray(), cancellationToken);

        return PerfilDto.Desde(postulante, incluirSocioeconomicos);
    }
}
