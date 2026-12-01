using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using MediatR;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class SolicitarModificacionDeDatosDePagoHandler
    : IRequestHandler<SolicitarModificacionDeDatosDePago, Result<EmisionDeOtp>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IDatosDePagoRepository _repositorio;
    private readonly IReglasDeCuentaPorBanco _reglas;
    private readonly IServicioOtp _otp;
    private readonly IRegistroDeSeguridad _registroSeguridad;

    public SolicitarModificacionDeDatosDePagoHandler(
        IUsuarioActual usuario,
        IDatosDePagoRepository repositorio,
        IReglasDeCuentaPorBanco reglas,
        IServicioOtp otp,
        IRegistroDeSeguridad registroSeguridad)
    {
        _usuario = usuario;
        _repositorio = repositorio;
        _reglas = reglas;
        _otp = otp;
        _registroSeguridad = registroSeguridad;
    }

    public async Task<Result<EmisionDeOtp>> Handle(
        SolicitarModificacionDeDatosDePago cmd, CancellationToken ct)
    {
        var actor = DatosDePagoMapeo.ResolverActor(_usuario, cmd.ComoFinanzas, cmd.BecarioIdObjetivo);
        if (actor.EsFallo)
            return Result.Fallo<EmisionDeOtp>(actor.Error);

        var ctx = actor.Valor;
        var agregado = await _repositorio.ObtenerPorBecarioAsync(ctx.BecarioId, ct);
        if (agregado is null)
            return Result.Fallo<EmisionDeOtp>(DatosDePagoErrors.NoEncontrado());

        var datos = await DatosDePagoMapeo.ConstruirDatosBancariosAsync(
            cmd.Banco, cmd.TipoDeCuenta, cmd.NumeroDeCuenta, cmd.Titular, _reglas, ct);
        if (datos.EsFallo)
            return Result.Fallo<EmisionDeOtp>(datos.Error);

        var previa = agregado.ValidarModificacion(
            datos.Valor, cmd.ConfirmaTitularTercero, ctx.IdentificacionDelBecario);
        if (previa.EsFallo)
            return Result.Fallo<EmisionDeOtp>(previa.Error);

        var huella = HuellaDeModificacion.Calcular(ctx.BecarioId, datos.Valor, cmd.ConfirmaTitularTercero);
        var emision = await _otp.EmitirAsync(
            _usuario.UsuarioId.Valor, OperacionesSensibles.ModificarDatosDePago, huella, ct);
        if (emision.EsFallo)
            return emision;

        await _registroSeguridad.RegistrarCodigoEnviadoAsync(
            ctx.BecarioId, _usuario.UsuarioId, ctx.ActorRol, OperacionesSensibles.ModificarDatosDePago, ct);

        return emision;
    }
}
