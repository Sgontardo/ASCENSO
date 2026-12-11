using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.CicloDeVida;

public sealed record SuspenderBeca(Guid BecaId, Guid CoordinadorId, string? Motivo, string? AccionEsperada,
    DateOnly? FechaDeRevision, bool RevisionIndefinida) : IComando;

public interface IAutorizacionDeSuspension
{
    Task<Result> VerificarAsync(Guid coordinador, Guid programa, Guid persona, CancellationToken ct);
}

public sealed class SuspenderBecaHandler(IBecaRepository becas, IAutorizacionDeSuspension autorizacion,
    IReloj reloj, TimeZoneInfo zona) : IRequestHandler<SuspenderBeca, Result>
{
    public async Task<Result> Handle(SuspenderBeca comando, CancellationToken ct)
    {
        if (comando.CoordinadorId == Guid.Empty)
            return Error.AccesoDenegado;
        if (comando.BecaId == Guid.Empty)
            return Error.Validacion("El identificador de la beca es obligatorio.");
        var lectura = await becas.ObtenerParaSuspensionAsync(new BecaId(comando.BecaId), ct);
        if (lectura.EsFallo)
            return lectura.Error;
        var beca = lectura.Valor;
        var permiso = await autorizacion.VerificarAsync(comando.CoordinadorId, beca.ProgramaId.Valor, beca.PersonaId.Valor, ct);
        if (permiso.EsFallo)
            return permiso;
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
