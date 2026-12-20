using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.CicloDeVida;

public sealed record RevocarBeca(Guid BecaId, Guid ActorId, string? Causa, string? Motivo, string? CodigoOtp)
    : IRequest<Result>;

public sealed class RevocarBecaHandler(IBecaRepository repo, IAutorizacionDeRevocacion permiso,
    IServicioOtp otp, ISender sender, ILimiteDeValidacionesOtp limite) : IRequestHandler<RevocarBeca, Result>
{
    public async Task<Result> Handle(RevocarBeca cmd, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cmd.CodigoOtp)) return ComprobanteOtpErrors.OtpRequerido;
        var datos = await IntencionDeRevocacion.PrepararAsync(new(cmd.BecaId, cmd.ActorId, cmd.Causa, cmd.Motivo),
            repo, permiso, ct);
        if (datos.EsFallo) return datos.Error;
        if (limite.Excedido(cmd.ActorId)) return OtpErrors.DemasiadasSolicitudes();
        // Identidad consume el intento antes de iniciar la transacción local de la beca.
        var comprobante = await otp.ValidarAsync(cmd.ActorId, Operacion.RevocarBeca, datos.Valor.Huella, cmd.CodigoOtp, ct);
        if (comprobante.EsFallo) return comprobante.Error;
        return await sender.Send(new ConfirmarRevocacionDeBeca(datos.Valor, comprobante.Valor), ct);
    }
}

internal sealed record ConfirmarRevocacionDeBeca(IntencionDeRevocacion Datos, ComprobanteOtp Otp) : IComando;

internal sealed class ConfirmarRevocacionDeBecaHandler(IBecaRepository repo, IReloj reloj)
    : IRequestHandler<ConfirmarRevocacionDeBeca, Result>
{
    public async Task<Result> Handle(ConfirmarRevocacionDeBeca cmd, CancellationToken ct)
    {
        var d = cmd.Datos;
        var beca = await repo.ObtenerPorIdConBloqueoAsync(d.BecaId, ct);
        if (beca is null) return Error.NoEncontrado("No se encontró la beca.");
        var huella = IntencionDeRevocacion.CalcularHuella(beca, d.ActorId, d.Causa, d.Motivo);
        if (huella != d.Huella) return Error.Conflicto("La beca cambió. Solicite un nuevo código.");
        var decision = ContextoDeDecision.Crear(d.ActorId, "Coordinador", reloj.Ahora, d.Motivo);
        if (decision.EsFallo) return decision.Error;
        var resultado = beca.Revocar(d.Causa, d.Motivo, cmd.Otp, huella, decision.Valor);
        if (resultado.EsExito) await repo.GuardarAsync(beca, ct);
        return resultado;
    }
}
