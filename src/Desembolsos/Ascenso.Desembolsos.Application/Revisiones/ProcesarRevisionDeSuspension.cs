using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using MediatR;

namespace Ascenso.Desembolsos.Application.Revisiones;

public sealed record RegistrarRevisionPorSuspension(Guid EventoId, Guid BecaId, Guid SuspensionId,
    Guid ProgramaId, string Tipo, string Motivo, DateOnly? FechaDeRevision, DateTimeOffset Instante,
    long VersionDeEstado) : IComando;

public sealed record AplicarFechaDeRevisionModificada(Guid EventoId, Guid BecaId, Guid SuspensionId,
    Guid ProgramaId, DateOnly NuevaFecha, long VersionDeEstado) : IComando;

public sealed record ResolverRevisionesPorEstadoDeBeca(Guid EventoId, Guid BecaId, string Tipo,
    long VersionDeEstado) : IComando;

public sealed class ProcesarRevisionDeSuspensionHandler(IRevisionDeSuspensionRepository revisiones,
    IEventosProcesados procesados, IBecasParaPagosRepository? becas = null) : IRequestHandler<RegistrarRevisionPorSuspension, Result>,
    IRequestHandler<AplicarFechaDeRevisionModificada, Result>, IRequestHandler<ResolverRevisionesPorEstadoDeBeca, Result>
{
    private const string Manejador = "revision-por-beca-suspendida";

    public async Task<Result> Handle(RegistrarRevisionPorSuspension evento, CancellationToken ct)
    {
        await revisiones.BloquearBecaAsync(evento.BecaId, ct);
        if (await procesados.YaProcesadoAsync(Manejador, evento.EventoId, ct) ||
            await revisiones.BecaFinalizadaAsync(evento.BecaId, ct))
            return Result.Exito();

        if (await revisiones.ObtenerAsync(evento.SuspensionId, ct) is null)
        {
            var revision = RevisionDeSuspension.Registrar(evento.SuspensionId, evento.BecaId, evento.ProgramaId,
                evento.Tipo, evento.Motivo, evento.FechaDeRevision, evento.Instante, evento.VersionDeEstado);
            if (revision.EsFallo)
                return revision.Error;

            var alta = revision.Valor;
            alta.Resolver(await revisiones.VersionDeCierreAsync(evento.BecaId, ct));
            var cambio = await revisiones.PosposicionAsync(evento.SuspensionId, ct);
            if (cambio is not null)
            {
                if (Coincide(alta, cambio) && alta.PosponerRevision(cambio.NuevaFecha, cambio.VersionDeEstado).EsExito)
                    await SincronizarFechaEnReplicaAsync(evento.BecaId, evento.SuspensionId,
                        cambio.NuevaFecha, cambio.VersionDeEstado, ct);
                revisiones.RetirarPosposicion(evento.SuspensionId);
            }
            revisiones.Agregar(alta);
        }

        await procesados.MarcarAsync(Manejador, evento.EventoId, ct);
        return Result.Exito();
    }

    public async Task<Result> Handle(AplicarFechaDeRevisionModificada evento, CancellationToken ct)
    {
        const string manejador = "revision-por-fecha-modificada";
        if (evento.EventoId == Guid.Empty || evento.BecaId == Guid.Empty || evento.SuspensionId == Guid.Empty ||
            evento.ProgramaId == Guid.Empty || evento.NuevaFecha == default || evento.VersionDeEstado < 1)
            return Error.Validacion("La modificación no contiene los datos obligatorios.");

        await revisiones.BloquearBecaAsync(evento.BecaId, ct);
        if (await procesados.YaProcesadoAsync(manejador, evento.EventoId, ct) ||
            await revisiones.BecaFinalizadaAsync(evento.BecaId, ct))
            return Result.Exito();

        var aplicar = false;
        var revision = await revisiones.ObtenerAsync(evento.SuspensionId, ct);
        if (revision is null)
        {
            var anterior = await revisiones.PosposicionAsync(evento.SuspensionId, ct);
            if ((anterior is null || anterior.VersionDeEstado < evento.VersionDeEstado) &&
                await revisiones.VersionDeCierreAsync(evento.BecaId, ct) < evento.VersionDeEstado)
            {
                revisiones.Conservar(evento);
                aplicar = true;
            }
        }
        else if (Coincide(revision, evento) && evento.VersionDeEstado > revision.VersionDeEstado)
        {
            aplicar = revision.PosponerRevision(evento.NuevaFecha, evento.VersionDeEstado).EsExito;
        }

        if (aplicar)
            await SincronizarFechaEnReplicaAsync(evento.BecaId, evento.SuspensionId,
                evento.NuevaFecha, evento.VersionDeEstado, ct);

        await procesados.MarcarAsync(manejador, evento.EventoId, ct);
        return Result.Exito();
    }

    public async Task<Result> Handle(ResolverRevisionesPorEstadoDeBeca evento, CancellationToken ct)
    {
        const string manejador = "revision-por-cierre";
        if (evento.EventoId == Guid.Empty || evento.BecaId == Guid.Empty || evento.VersionDeEstado < 1 ||
            evento.Tipo is not ("BecaReactivada" or "BecaRevocada" or "BecaConcluida"))
            return Error.Validacion("El cierre no contiene los datos obligatorios.");

        await revisiones.BloquearBecaAsync(evento.BecaId, ct);
        if (await procesados.YaProcesadoAsync(manejador, evento.EventoId, ct))
            return Result.Exito();

        if (await revisiones.VersionDeCierreAsync(evento.BecaId, ct) < evento.VersionDeEstado)
            revisiones.ConservarCierre(evento.BecaId, evento.VersionDeEstado);

        foreach (var revision in await revisiones.VigentesPorBecaAsync(evento.BecaId, ct))
            revision.Resolver(evento.VersionDeEstado);

        await procesados.MarcarAsync(manejador, evento.EventoId, ct);
        return Result.Exito();
    }

    private async Task SincronizarFechaEnReplicaAsync(
        Guid becaId, Guid suspensionId, DateOnly nuevaFecha, long versionDeEstado, CancellationToken ct)
    {
        if (becas is null) return;
        var replica = await becas.ObtenerAsync(new BecaId(becaId), ct);
        if (replica is not null
            && replica.VersionDeEstado <= versionDeEstado
            && replica.Estado == EstadoDeLaBeca.Suspendida
            && replica.Suspension?.SuspensionId == suspensionId)
        {
            await becas.ActualizarAsync(
                replica with
                {
                    Suspension = replica.Suspension with
                    {
                        FechaDeRevision = nuevaFecha,
                        RevisionIndefinida = false
                    }
                }, ct);
        }
    }

    private static bool Coincide(RevisionDeSuspension revision, AplicarFechaDeRevisionModificada evento) =>
        revision.BecaId == evento.BecaId && revision.ProgramaId == evento.ProgramaId &&
        revision.Estado == EstadoDeRevisionDeSuspension.Vigente;
}
