using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Revisiones;

public sealed record RecibirSuspension(AplicarSuspensionDeBeca Datos, RecuperarBaseFinanciera? Base) : IComando;

// Un solo paso por TransaccionBehavior para la suspensión financiera y su revisión.
public sealed class RecibirSuspensionHandler(
    IRequestHandler<AplicarSuspensionDeBeca, Result> suspensiones,
    IRequestHandler<RecuperarBaseFinanciera, Result> recuperacion,
    IRequestHandler<RegistrarRevisionPorSuspension, Result> revisiones)
    : IRequestHandler<RecibirSuspension, Result>
{
    public async Task<Result> Handle(RecibirSuspension comando, CancellationToken ct)
    {
        var datos = comando.Datos;
        var resultado = comando.Base is null
            ? await suspensiones.Handle(datos, ct)
            : await recuperacion.Handle(comando.Base, ct);
        if (resultado.EsFallo)
            return resultado;

        return await revisiones.Handle(new RegistrarRevisionPorSuspension(datos.EventoId, datos.BecaId.Valor,
            datos.Suspension.SuspensionId, datos.ProgramaId, datos.Suspension.Tipo, datos.Suspension.Motivo,
            datos.Suspension.FechaDeRevision, datos.Instante.ToUniversalTime(), datos.VersionDeEstado), ct);
    }
}
