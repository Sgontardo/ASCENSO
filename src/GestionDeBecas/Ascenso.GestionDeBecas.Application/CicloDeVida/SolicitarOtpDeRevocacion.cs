using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.CicloDeVida;

public interface IAutorizacionDeRevocacion : IConflictoDeInteresPort { }

public sealed record SolicitarOtpDeRevocacion(Guid BecaId, Guid ActorId, string? Causa, string? Motivo)
    : IRequest<Result<EmisionDeOtp>>;

internal sealed record IntencionDeRevocacion(BecaId BecaId, Guid ActorId, CausaDeRevocacion Causa,
    string Motivo, string Huella)
{
    public static string CalcularHuella(Beca beca, Guid actor, CausaDeRevocacion causa, string motivo) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            operacion = Operacion.RevocarBeca, actor, beca = beca.Id.Valor, beca.VersionDeEstado,
            programa = beca.ProgramaId.Valor, persona = beca.PersonaId.Valor, causa = causa.ToString(), motivo
        })));

    public static async Task<Result<IntencionDeRevocacion>> PrepararAsync(SolicitarOtpDeRevocacion datos,
        IBecaRepository repo, IAutorizacionDeRevocacion permiso, CancellationToken ct)
    {
        if (datos.ActorId == Guid.Empty) return Error.AccesoDenegado;
        if (!Enum.TryParse<CausaDeRevocacion>(datos.Causa, true, out var causa) || !Enum.IsDefined(causa)
            || !string.Equals(causa.ToString(), datos.Causa, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(datos.Motivo)) return BecaErrors.RevocacionInvalida;
        var b = await repo.ObtenerPorIdAsync(new BecaId(datos.BecaId), ct);
        if (b is null) return Error.NoEncontrado("No se encontró la beca.");
        if (b.PersonaId.Valor == Guid.Empty || b.ProgramaId.Valor == Guid.Empty) return Error.AccesoDenegado;
        var autorizado = await permiso.VerificarAsync(datos.ActorId, b.ProgramaId.Valor, b.PersonaId.Valor, ct);
        if (autorizado.EsFallo) return autorizado.Error;
        if (!b.Estado.PuedePasarA(EstadoBeca.Revocada))
            return BecaErrors.TransicionNoPermitida(b.Estado, EstadoBeca.Revocada);
        var motivo = datos.Motivo.Trim();
        return new IntencionDeRevocacion(b.Id, datos.ActorId, causa, motivo, CalcularHuella(b, datos.ActorId, causa, motivo));
    }
}

public sealed class SolicitarOtpDeRevocacionHandler(IBecaRepository repo, IAutorizacionDeRevocacion permiso,
    IServicioOtp otp) : IRequestHandler<SolicitarOtpDeRevocacion, Result<EmisionDeOtp>>
{
    public async Task<Result<EmisionDeOtp>> Handle(SolicitarOtpDeRevocacion datos, CancellationToken ct)
    {
        var intencion = await IntencionDeRevocacion.PrepararAsync(datos, repo, permiso, ct);
        if (intencion.EsFallo) return intencion.Error;
        return await otp.EmitirAsync(datos.ActorId, Operacion.RevocarBeca, intencion.Valor.Huella, ct);
    }
}
