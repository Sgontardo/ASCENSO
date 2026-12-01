using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulantes.ActualizarPerfil;

public sealed class ActualizarPerfilCommandHandler(
    IContextoDeUsuario usuario,
    IRepositorioDePostulantes repositorio,
    IConvenios convenios,
    ICalendarioAcademico calendario,
    IReloj reloj)
    : IRequestHandler<ActualizarPerfilCommand, Result<PerfilDto>>
{
    public async Task<Result<PerfilDto>> Handle(ActualizarPerfilCommand request, CancellationToken cancellationToken)
    {
        if (!usuario.CorreoVerificado)
            return Error.Prohibido("Cuenta.CorreoNoVerificado", "Debe verificar su correo electrónico antes de actualizar su perfil.");

        var cuentaResult = CuentaId.Crear(usuario.CuentaId);
        if (cuentaResult.EsFallido)
            return Result.Fallo<PerfilDto>(cuentaResult.Error);

        var postulante = await repositorio.ObtenerPorCuentaAsync(cuentaResult.Valor, cancellationToken);
        if (postulante is null)
            return PostulanteErrors.NoEncontrado;

        var idResult = Identificacion.Crear(request.TipoIdentificacion, request.NumeroIdentificacion);
        if (idResult.EsFallido)
            return Result.Fallo<PerfilDto>(idResult.Error);

        if (await repositorio.ExisteIdentificacionAsync(idResult.Valor, postulante.Id, cancellationToken))
            return PostulanteErrors.IdentificacionDuplicada;

        var contactoResult = DatosDeContacto.Crear(request.Correo, request.Telefono, request.Direccion);
        if (contactoResult.EsFallido)
            return Result.Fallo<PerfilDto>(contactoResult.Error);

        var socioResult = DatosSocioeconomicos.Crear(request.IngresoFamiliar!.Value, request.Integrantes!.Value);
        if (socioResult.EsFallido)
            return Result.Fallo<PerfilDto>(socioResult.Error);

        var elegibilidad = await ValidadorDeElegibilidadAcademica.ValidarAsync(
            convenios, request.UniversidadId, request.CarreraId, cancellationToken);
        if (elegibilidad.EsFallido)
            return Result.Fallo<PerfilDto>(elegibilidad.Error);

        if (!Enum.TryParse<CondicionAcademica>(request.CondicionAcademica, ignoreCase: true, out var condicion) ||
            !Enum.IsDefined(condicion))
        {
            return PostulanteErrors.CondicionAcademicaInvalida;
        }

        var periodoActual = await PeriodoAcademicoDelPerfil.ConsultarAsync(calendario, cancellationToken);
        if (periodoActual.EsFallido)
            return Result.Fallo<PerfilDto>(periodoActual.Error);

        var academicosResult = DatosAcademicos.Crear(
            new UniversidadId(request.UniversidadId),
            new CarreraId(request.CarreraId),
            periodoActual.Valor,
            condicion);
        if (academicosResult.EsFallido)
            return Result.Fallo<PerfilDto>(academicosResult.Error);

        var datos = new DatosPerfilPostulante(
            idResult.Valor,
            contactoResult.Valor,
            academicosResult.Valor,
            socioResult.Valor);

        postulante.Actualizar(datos, reloj.AhoraUtc);
        await repositorio.ActualizarAsync(postulante, cancellationToken);

        return PerfilDto.Desde(postulante, incluirSocioeconomicos: true);
    }
}
