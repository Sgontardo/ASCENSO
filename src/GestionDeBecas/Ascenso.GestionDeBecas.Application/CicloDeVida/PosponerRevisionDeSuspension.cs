using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.CicloDeVida;

public sealed record PosponerRevisionDeSuspension(Guid BecaId, Guid CoordinadorId, DateOnly NuevaFecha,
    string? Justificacion) : IComando;

public sealed class PosponerRevisionDeSuspensionHandler(IBecaRepository becas, IAutorizacionDeSuspension autorizacion,
    IReloj reloj, TimeZoneInfo zona) : IRequestHandler<PosponerRevisionDeSuspension, Result>
{
    public async Task<Result> Handle(PosponerRevisionDeSuspension comando, CancellationToken ct)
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

        var decision = ContextoDeDecision.Crear(comando.CoordinadorId, "Coordinador",
            TimeZoneInfo.ConvertTime(reloj.Ahora, zona), comando.Justificacion);
        if (decision.EsFallo)
            return decision.Error;
        var resultado = beca.PosponerRevisionDeSuspension(comando.NuevaFecha, decision.Valor);
        if (resultado.EsExito)
            await becas.GuardarAsync(beca, ct);
        return resultado;
    }
}
