using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using MediatR;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class ConfirmarModificacionDeDatosDePagoHandler
    : IRequestHandler<ConfirmarModificacionDeDatosDePago, Result<DatosDePagoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDatosDePagoRepository _repositorio;
    private readonly IReglasDeCuentaPorBanco _reglas;
    private readonly IServicioOtp _otp;
    private readonly IRegistroDeSeguridad _registroSeguridad;
    private readonly IReloj _reloj;

    public ConfirmarModificacionDeDatosDePagoHandler(
        IUsuarioActual usuario,
        IDatosDePagoRepository repositorio,
        IReglasDeCuentaPorBanco reglas,
        IServicioOtp otp,
        IRegistroDeSeguridad registroSeguridad,
        IReloj reloj)
    {
        _usuario = usuario;
        _repositorio = repositorio;
        _reglas = reglas;
        _otp = otp;
        _registroSeguridad = registroSeguridad;
        _reloj = reloj;
    }

    public async Task<Result<DatosDePagoDto>> Handle(
        ConfirmarModificacionDeDatosDePago cmd, CancellationToken ct)
    {
        var actor = DatosDePagoMapeo.ResolverActor(_usuario, cmd.ComoFinanzas, cmd.BecarioIdObjetivo);
        if (actor.EsFallo)
            return Result.Fallo<DatosDePagoDto>(actor.Error);

        var ctx = actor.Valor;
        var agregado = await _repositorio.ObtenerParaActualizarAsync(ctx.BecarioId, ct);
        if (agregado is null)
            return Result.Fallo<DatosDePagoDto>(DatosDePagoErrors.NoEncontrado());

        var datos = await DatosDePagoMapeo.ConstruirDatosBancariosAsync(
            cmd.Banco, cmd.TipoDeCuenta, cmd.NumeroDeCuenta, cmd.Titular, _reglas, ct);
        if (datos.EsFallo)
            return Result.Fallo<DatosDePagoDto>(datos.Error);

        var previa = agregado.ValidarModificacion(
            datos.Valor, cmd.ConfirmaTitularTercero, ctx.IdentificacionDelBecario);
        if (previa.EsFallo)
            return Result.Fallo<DatosDePagoDto>(previa.Error);

        var huella = HuellaDeModificacion.Calcular(ctx.BecarioId, datos.Valor, cmd.ConfirmaTitularTercero);
        var validacion = await _otp.ValidarAsync(
            _usuario.UsuarioId.Valor, OperacionesSensibles.ModificarDatosDePago, huella, cmd.Codigo.Trim(), ct);
        if (validacion.EsFallo)
        {
            if (validacion.Error.Codigo != OtpErrors.CodigoServicioNoDisponible)
            {
                await _registroSeguridad.RegistrarVerificacionFallidaAsync(
                    ctx.BecarioId, _usuario.UsuarioId, ctx.ActorRol, validacion.Error.Codigo, ct);
            }
            return Result.Fallo<DatosDePagoDto>(validacion.Error);
        }

        var modificacion = agregado.Modificar(
            datos.Valor, cmd.ConfirmaTitularTercero, ctx.IdentificacionDelBecario,
            validacion.Valor, _usuario.UsuarioId, ctx.ActorRol, _reloj.Ahora);
        if (modificacion.EsFallo)
            return Result.Fallo<DatosDePagoDto>(modificacion.Error);

        await _repositorio.ActualizarAsync(agregado, ct);
        return Result.Exito(DatosDePagoMapeo.ADto(agregado));
    }
}
