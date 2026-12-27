using System.Text.Json;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public sealed class PersistenciaDeRevisionesTests(PostgresFixture postgres)
{
    [Fact]
    public async Task PersistenciaDeRevisiones_ConPosposicionYEventoObsoleto_ConservaPosposicion()
    {
        var beca = Guid.NewGuid();
        var suspension = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var ahora = new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);
        var vencimiento = DateOnly.FromDateTime(ahora.Date);
        var cambio = new AplicarFechaDeRevisionModificada(Guid.NewGuid(), beca, suspension, programa,
            vencimiento.AddDays(7), 5);
        var alta = new RegistrarRevisionPorSuspension(Guid.NewGuid(), beca, suspension, programa,
            "PausaSolicitada", "Motivo", vencimiento, ahora, 3);
        await Aplicar(h => h.Handle(cambio, default));
        await Aplicar(h => h.Handle(cambio, default));
        await Aplicar(h => h.Handle(alta, default));
        await Aplicar(h => h.Handle(cambio with { EventoId = Guid.NewGuid(), VersionDeEstado = 4, NuevaFecha = vencimiento }, default));
        await using var lectura = postgres.CrearContexto();
        var revision = await lectura.Set<RevisionDeSuspension>().SingleAsync(r => r.SuspensionId == suspension);
        Assert.Equal(cambio.NuevaFecha, revision.FechaDeRevision);
        Assert.Equal(5, revision.VersionDeEstado);
        Assert.Equal(1, await lectura.EventosProcesados.CountAsync(e => e.EventoId == cambio.EventoId));

        async Task Aplicar(Func<ProcesarRevisionDeSuspensionHandler, Task<Result>> consumir)
        {
            await using var db = postgres.CrearContexto();
            var registro = new RegistroDeAgregados();
            var reloj = new RelojFijo(ahora);
            var unidad = new UnidadDeTrabajo(db, registro, new ActorDelSistema(), reloj);
            var handler = new ProcesarRevisionDeSuspensionHandler(new RevisionesDeSuspensionRepository(db, registro),
                new EventosProcesadosRepository(db, reloj));
            await unidad.IniciarTransaccionAsync(default);
            Assert.True((await consumir(handler)).EsExito);
            await unidad.ConfirmarAsync(default);
        }
    }

    [Fact]
    public async Task PersistenciaDeRevisiones_ConConcurrenciaXmin_ImpideDuplicarAviso()
    {
        await using var primero = postgres.CrearContexto();
        await using var segundo = postgres.CrearContexto();
        var id = Guid.NewGuid();
        var hoy = new DateOnly(2027, 1, 15);
        var ahora = new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);
        primero.Add(RevisionDeSuspension.Registrar(id, Guid.NewGuid(), Guid.NewGuid(), "PausaSolicitada",
            "Motivo", hoy, ahora, 3).Valor);
        await primero.SaveChangesAsync();
        primero.ChangeTracker.Clear();
        var revisionUno = await primero.Set<RevisionDeSuspension>().SingleAsync(r => r.SuspensionId == id);
        var revisionDos = await segundo.Set<RevisionDeSuspension>().SingleAsync(r => r.SuspensionId == id);

        revisionUno.RegistrarAvisoSiCorresponde(hoy, new(), ahora);
        revisionDos.RegistrarAvisoSiCorresponde(hoy, new(), ahora);
        await primero.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => segundo.SaveChangesAsync());
        Assert.Equal(1, (await primero.Set<RevisionDeSuspension>().AsNoTracking()
            .SingleAsync(r => r.SuspensionId == id)).AvisosEnviados);
    }

    [Fact]
    public async Task PersistenciaDeRevisiones_AnteFallaEnBitacora_RevierteContadorAlertaYOutbox()
    {
        await using var db = postgres.CrearContexto();
        var suspension = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var hoy = new DateOnly(2027, 1, 15);
        var ahora = new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);
        db.Add(RevisionDeSuspension.Registrar(suspension, beca, programa, "PausaSolicitada", "Motivo", hoy, ahora, 3).Valor);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE desembolsos.bitacora ADD CONSTRAINT prueba_fallo_hu46 CHECK (evento <> 'RevisionDeSuspensionVencida') NOT VALID");
        try
        {
            var registro = new RegistroDeAgregados();
            var repositorio = new RevisionesDeSuspensionRepository(db, registro);
            var unidad = new UnidadDeTrabajo(db, registro, new ActorDelSistema(), new RelojFijo(ahora));
            await unidad.IniciarTransaccionAsync(default);
            var revision = (await repositorio.ObtenerAsync(suspension, default))!;
            revision.RegistrarAvisoSiCorresponde(hoy, new(), ahora);
            var eventoId = revision.EventosPendientes.Single().EventoId;
            repositorio.Agregar(new AlertaDeRevisionDto(suspension, beca, programa, Guid.NewGuid(),
                "Becario", "Programa", "Motivo", 0, 1, hoy, "https://portal.example", null, ahora));
            await Assert.ThrowsAsync<DbUpdateException>(() => unidad.ConfirmarAsync(default));
            await unidad.RevertirAsync(default);

            Assert.Equal(0, (await repositorio.ObtenerAsync(suspension, default))!.AvisosEnviados);
            Assert.False(await db.Outbox.AnyAsync(o => o.Id == eventoId));
            Assert.False(await db.Set<AlertaDeRevisionDto>().AnyAsync(a => a.SuspensionId == suspension));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE desembolsos.bitacora DROP CONSTRAINT prueba_fallo_hu46");
        }
    }

    [Fact]
    public async Task PersistenciaDeRevisiones_ConTresAvisos_GeneraBitacoraYOutboxDeCorreo()
    {
        var suspension = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var hoy = new DateOnly(2027, 1, 15);
        var ahora = new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);
        var coordinador = Guid.NewGuid();
        await using var db = postgres.CrearContexto();
        db.Add(RevisionDeSuspension.Registrar(suspension, beca, programa, "PausaSolicitada", "Motivo", hoy, ahora, 3).Valor);
        await db.SaveChangesAsync();
        var registro = new RegistroDeAgregados();
        var repositorio = new RevisionesDeSuspensionRepository(db, registro);
        var unidad = new UnidadDeTrabajo(db, registro, new ActorDelSistema(), new RelojFijo(ahora));
        foreach (var dias in new[] { 0, 7, 14 })
        {
            await unidad.IniciarTransaccionAsync(default);
            var revision = (await repositorio.ObtenerAsync(suspension, default))!;
            revision.RegistrarAvisoSiCorresponde(hoy.AddDays(dias), new(), ahora.AddDays(dias));
            repositorio.Agregar(new AlertaDeRevisionDto(suspension, beca, programa, coordinador,
                "Becario", "Programa", "Motivo", dias, revision.AvisosEnviados, hoy,
                "https://portal.example", "Verificar", ahora.AddDays(dias)));
            await unidad.ConfirmarAsync(default);
        }

        var outbox = await db.Outbox.Where(o => o.TipoEvento == "RevisionDeSuspensionVencida").ToListAsync();
        var propios = outbox.Select(o => JsonSerializer.Deserialize<JsonElement>(o.PayloadJson))
            .Where(o => o.GetProperty("suspensionId").GetGuid() == suspension).ToArray();
        Assert.Equal(3, propios.Length);
        Assert.All(propios, o => Assert.Equal(coordinador, o.GetProperty("coordinadorId").GetGuid()));
        Assert.True(propios.Single(o => o.GetProperty("numeroDeAviso").GetInt32() == 3)
            .GetProperty("informarADireccion").GetBoolean());
        var ids = propios.Select(o => o.GetProperty("eventoId").GetGuid()).ToArray();
        var bitacora = await db.Bitacora.Where(b => ids.Contains(b.Id)).ToListAsync();
        Assert.Equal(3, bitacora.Count);
        Assert.All(bitacora, b => Assert.Equal("Sistema", b.ActorRol));

        var servicios = new ServiceCollection();
        servicios.AddScoped(_ => postgres.CrearContexto());
        servicios.AddSingleton<IReloj>(new RelojFijo(ahora));
        servicios.AddSingleton<IPublicadorDeIntegracion, CorreoNoDisponible>();
        await using var proveedor = servicios.BuildServiceProvider();
        var despachador = new DespachadorDeOutbox(proveedor.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<DespachadorDeOutbox>.Instance);
        Assert.False(await despachador.ProcesarAsync(ids[0]));
        Assert.Equal(3, (await db.Set<RevisionDeSuspension>().AsNoTracking()
            .SingleAsync(r => r.SuspensionId == suspension)).AvisosEnviados);
        var pendiente = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == ids[0]);
        Assert.Null(pendiente.ProcesadoEn);
        Assert.Equal(1, pendiente.Intentos);
    }

    private sealed record RelojFijo(DateTimeOffset Ahora) : IReloj;

    private sealed class CorreoNoDisponible : IPublicadorDeIntegracion
    {
        public Task Publicar(OutboxFila mensaje, CancellationToken ct) =>
            Task.FromException(new HttpRequestException("Correo no disponible"));
    }

    [Fact]
    public async Task PersistenciaDeRevisiones_AlConsultarPanel_ExigeSuspensionActualDeReplica()
    {
        await using var db = postgres.CrearContexto();
        var hoy = new DateOnly(2027, 1, 15);
        var beca = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var vigente = Guid.NewGuid();
        var antigua = Guid.NewGuid();
        var ahora = new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);
        db.BecasParaPagos.Add(new BecaParaPagosFila
        {
            BecaId = beca, BecarioId = Guid.NewGuid(), ProgramaId = programa, Estado = "Suspendida",
            Periodo = "2027-1", Moneda = "USD", ActualizadaEn = ahora, VersionDeEstado = 5, VersionFinanciera = 5,
            Suspension = JsonSerializer.Serialize(new SuspensionParaPagos(vigente, "PausaSolicitada", "Motivo",
                "Revisar", hoy, false))
        });
        var repositorio = new RevisionesDeSuspensionRepository(db, new RegistroDeAgregados());
        foreach (var id in new[] { vigente, antigua })
        {
            repositorio.Agregar(RevisionDeSuspension.Registrar(id, beca, programa, "PausaSolicitada",
                "Motivo", hoy, ahora, id == vigente ? 5 : 3).Valor);
            repositorio.Agregar(new AlertaDeRevisionDto(id, beca, programa, Guid.NewGuid(), "Becario", "Programa", "Motivo",
                0, 1, hoy, "https://portal.example", null, ahora));
        }
        await db.SaveChangesAsync();
        Assert.Equal(new[] { vigente }, await repositorio.CandidatasParaAviso(hoy, new(), default));
        Assert.Equal(vigente, Assert.Single(await repositorio.AlertasVigentes([programa], default)).SuspensionId);
        Assert.Empty(await repositorio.AlertasVigentes([Guid.NewGuid()], default));

        (await repositorio.ObtenerAsync(vigente, default))!.Resolver(6);
        await db.SaveChangesAsync();
        Assert.Empty(await repositorio.AlertasVigentes([programa], default));
    }
}
