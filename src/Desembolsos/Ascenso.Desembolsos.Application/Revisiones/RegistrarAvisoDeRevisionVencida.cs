using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using MediatR;

namespace Ascenso.Desembolsos.Application.Revisiones;

public sealed record RegistrarAvisoDeRevisionVencida(Guid SuspensionId) : IComando
{
    public ContextoPrevio? Contexto { get; init; }
}

public sealed record ContextoPrevio(Guid BecaId, Guid ProgramaId, ContextoDeBeca Datos);

public sealed class RegistrarAvisoDeRevisionVencidaHandler(IRevisionDeSuspensionRepository revisiones,
    IBecasParaPagosRepository becas, IContextoDeBecaPort contexto, IAlertasDeRevisionRepository alertas,
    IReloj reloj, PoliticaDeAvisos politica, TimeZoneInfo zona, string enlacePlantilla)
    : IRequestHandler<RegistrarAvisoDeRevisionVencida, Result>
{
    public async Task<Result> Handle(RegistrarAvisoDeRevisionVencida comando, CancellationToken ct)
    {
        if (comando.Contexto is { } previo)
            await revisiones.BloquearBecaAsync(previo.BecaId, ct);
        var revision = await revisiones.ObtenerAsync(comando.SuspensionId, ct);
        if (revision is null)
            return Result.Exito();

        var ahora = reloj.Ahora;
        var hoy = FechaLocal(ahora);
        if (!revision.PuedeAvisar(hoy, politica))
            return Result.Exito();

        if (comando.Contexto is null)
        {
            await revisiones.BloquearBecaAsync(revision.BecaId, ct);
            revision = await revisiones.ObtenerAsync(comando.SuspensionId, ct);
            if (revision is null || !revision.PuedeAvisar(hoy, politica))
                return Result.Exito();
        }
        else if (comando.Contexto.BecaId != revision.BecaId || comando.Contexto.ProgramaId != revision.ProgramaId)
            return Result.Exito();
        var replica = await becas.ObtenerAsync(new BecaId(revision.BecaId), ct);
        if (replica?.Estado != EstadoDeLaBeca.Suspendida ||
            replica.Suspension?.SuspensionId != revision.SuspensionId || replica.ProgramaId != revision.ProgramaId)
            return Result.Exito();

        var resultado = comando.Contexto is { } precargado
            ? Result.Exito(precargado.Datos)
            : await contexto.Obtener(revision.BecaId, revision.ProgramaId, ct);
        if (resultado.EsFallo)
            return resultado.Error;

        var datos = resultado.Valor;
        if (datos.CoordinadorId == Guid.Empty || string.IsNullOrWhiteSpace(datos.NombreDelBecario) ||
            string.IsNullOrWhiteSpace(datos.NombreDelPrograma))
            return new Error("RevisionDeSuspension.ContextoIncompleto", "Faltan datos para avisar al coordinador responsable.");

        revision.RegistrarAvisoSiCorresponde(hoy, politica, ahora, FechaLocal(revision.SuspendidaDesde));
        var aviso = (RevisionDeSuspensionVencida)revision.EventosPendientes.Last();
        var accion = aviso.Tipo == "PausaSolicitada"
            ? "Verifique el estatus académico del becario para reactivar la beca."
            : null;
        alertas.Agregar(new(revision.SuspensionId, revision.BecaId, revision.ProgramaId, datos.CoordinadorId,
            datos.NombreDelBecario, datos.NombreDelPrograma, revision.Motivo, aviso.DiasSuspendida, aviso.NumeroDeAviso,
            aviso.FechaDeRevision, enlacePlantilla.Replace("{becaId}", revision.BecaId.ToString()), accion, ahora));
        return Result.Exito();
    }

    private DateOnly FechaLocal(DateTimeOffset instante) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, zona).DateTime);
}
