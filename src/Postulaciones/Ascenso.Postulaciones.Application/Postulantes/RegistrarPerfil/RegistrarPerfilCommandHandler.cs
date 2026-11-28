using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulantes.RegistrarPerfil;

public sealed class RegistrarPerfilCommandHandler(
    IContextoDeUsuario usuario,
    IRepositorioDePostulantes repositorio,
    IConvenios convenios,
    ICalendarioAcademico calendario,
    IReloj reloj)
    : IRequestHandler<RegistrarPerfilCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RegistrarPerfilCommand request, CancellationToken cancellationToken)
    {
        if (!usuario.CorreoVerificado)
            return Error.Prohibido("Cuenta.CorreoNoVerificado", "Debe verificar su correo electrónico antes de registrar su perfil.");

        var cuentaResult = CuentaId.Crear(usuario.CuentaId);
        if (cuentaResult.EsFallido)
            return Result.Fallo<Guid>(cuentaResult.Error);

        var existentePorCuenta = await repositorio.ObtenerPorCuentaAsync(cuentaResult.Valor, cancellationToken);
        if (existentePorCuenta is not null)
            return PostulanteErrors.CuentaYaTienePerfil;

        var idResult = Identificacion.Crear(request.TipoIdentificacion, request.NumeroIdentificacion);
        if (idResult.EsFallido)
            return Result.Fallo<Guid>(idResult.Error);

        if (await repositorio.ExisteIdentificacionAsync(idResult.Valor, null, cancellationToken))
            return PostulanteErrors.IdentificacionDuplicada;

        var contactoResult = DatosDeContacto.Crear(request.Correo, request.Telefono, request.Direccion);
        if (contactoResult.EsFallido)
            return Result.Fallo<Guid>(contactoResult.Error);

        var socioResult = DatosSocioeconomicos.Crear(request.IngresoFamiliar!.Value, request.Integrantes!.Value);
        if (socioResult.EsFallido)
            return Result.Fallo<Guid>(socioResult.Error);

        var elegibilidad = await ValidadorDeElegibilidadAcademica.ValidarAsync(
            convenios, request.UniversidadId, request.CarreraId, cancellationToken);
        if (elegibilidad.EsFallido)
            return Result.Fallo<Guid>(elegibilidad.Error);

        string periodoActual;
        try
        {
            periodoActual = await calendario.PeriodoActualAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return Error.ServicioNoDisponible(
                "Area7.NoDisponible",
                "El servicio de calendario académico no está disponible en este momento.");
        }

        if (!Enum.TryParse<CondicionAcademica>(request.CondicionAcademica, ignoreCase: true, out var condicion) ||
            !Enum.IsDefined(condicion))
        {
            return PostulanteErrors.CondicionAcademicaInvalida;
        }

        var academicosResult = DatosAcademicos.Crear(
            new UniversidadId(request.UniversidadId),
            new CarreraId(request.CarreraId),
            periodoActual,
            condicion);
        if (academicosResult.EsFallido)
            return Result.Fallo<Guid>(academicosResult.Error);

        var datos = new DatosPerfilPostulante(
            idResult.Valor,
            contactoResult.Valor,
            academicosResult.Valor,
            socioResult.Valor);

        var postulanteResult = Postulante.Registrar(cuentaResult.Valor, datos, reloj.AhoraUtc);
        if (postulanteResult.EsFallido)
            return Result.Fallo<Guid>(postulanteResult.Error);

        await repositorio.AgregarAsync(postulanteResult.Valor, cancellationToken);
        return postulanteResult.Valor.Id.Valor;
    }
}
