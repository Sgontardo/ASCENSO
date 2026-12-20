using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.CicloDeVida;

public sealed record SuspenderBeca(Guid BecaId, Guid CoordinadorId, string? Motivo, string? AccionEsperada,
    DateOnly? FechaDeRevision, bool RevisionIndefinida) : IRequest<Result>;

public interface IAutorizacionDeSuspension
{
    Task<Result> VerificarAsync(Guid coordinador, Guid programa, Guid persona, CancellationToken ct);
}

public sealed class SuspenderBecaHandler(IBecaRepository becas, IAutorizacionDeSuspension autorizacion,
    ISender sender) : IRequestHandler<SuspenderBeca, Result>
{
    public async Task<Result> Handle(SuspenderBeca comando, CancellationToken ct)
    {
        if (comando.CoordinadorId == Guid.Empty)
            return Error.AccesoDenegado;
        if (comando.BecaId == Guid.Empty)
            return Error.Validacion("El identificador de la beca es obligatorio.");
        var previa = await becas.ObtenerParaSuspensionAsync(new BecaId(comando.BecaId),ct,bloquear: false);
        if (previa.EsFallo) return previa.Error;
        var beca = previa.Valor;
        var permiso = await autorizacion.VerificarAsync(comando.CoordinadorId, beca.ProgramaId.Valor, beca.PersonaId.Valor, ct);
        if (permiso.EsFallo)
            return permiso;
        return await sender.Send(new ConfirmarSuspension(comando, beca.VersionDeEstado, beca.ProgramaId, beca.PersonaId), ct);
    }
}

internal record ConfirmarSuspension(SuspenderBeca Datos, long Version, ProgramaId Programa, PersonaId Persona) : IComando;

internal class ConfirmarSuspensionHandler(IBecaRepository becas, IReloj reloj, TimeZoneInfo zona)
    : IRequestHandler<ConfirmarSuspension, Result>
{
    public async Task<Result> Handle(ConfirmarSuspension cmd, CancellationToken ct)
    {
        var comando = cmd.Datos;
        var lectura = await becas.ObtenerParaSuspensionAsync(new BecaId(comando.BecaId), ct);
        if (lectura.EsFallo)
            return lectura.Error;
        var beca = lectura.Valor;
        if (beca.VersionDeEstado != cmd.Version || beca.ProgramaId != cmd.Programa || beca.PersonaId != cmd.Persona)
            return Error.Conflicto("La beca cambió durante la autorización.");
        if (beca.VersionFinanciera is null)
            return BecaErrors.BaseFinancieraAmbigua;
        var decision = ContextoDeDecision.Crear(comando.CoordinadorId, "Coordinador",
            TimeZoneInfo.ConvertTime(reloj.Ahora, zona), comando.Motivo);
        if (decision.EsFallo)
            return decision.Error;
        var resultado = beca.Suspender(TipoDeSuspension.PorIncumplimientoORevision, comando.Motivo,
            comando.AccionEsperada, comando.FechaDeRevision, comando.RevisionIndefinida, decision.Valor);
        if (resultado.EsExito)
            await becas.GuardarAsync(beca, ct);
        return resultado;
    }
}
