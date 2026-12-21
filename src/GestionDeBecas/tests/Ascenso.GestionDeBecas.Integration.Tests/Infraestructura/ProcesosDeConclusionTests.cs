using Ascenso.GestionDeBecas.Application.Conclusion;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using System.Net;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]

public class ProcesosDeConclusionTests(PostgresFixture postgres)
{
    private sealed class Comunicaciones : HttpMessageHandler
    {
        public bool Disponible { get; set; }
        public List<Guid> Cierres { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var sobre = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct));
            if (sobre.GetProperty("tipo").GetString() == "BecaConcluida")
                Cierres.Add(sobre.GetProperty("eventoId").GetGuid());
            return new HttpResponseMessage(Disponible ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Suspendida_alerta_una_vez_y_no_consulta_pagos(bool pausa)
    {
        var calendario = Substitute.For<IFinDePeriodo>();
        calendario.Obtener(default, default).ReturnsForAnyArgs((DateOnly?)new DateOnly(2025,1,1));
        var pagos = Substitute.For<IConsultaDeDesembolsosPendientes>();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
        {
            s.AddSingleton(calendario);
            s.AddSingleton(pagos);
        });
        var id = Guid.NewGuid();
        await using (var scope = bd.CrearScope())
        {
            var sp = scope.ServiceProvider;
            var alta = await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(Guid.NewGuid(), id,
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                "2026-1", 1200m, "USD", 4, false));
            Assert.True(alta.EsExito);
            var repo = sp.GetRequiredService<IBecaRepository>();
            var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
            await unidad.IniciarTransaccionAsync();
            var b = (await repo.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
            var decision = ContextoDeDecision.Crear(Guid.NewGuid(), "Coordinador", DateTimeOffset.UtcNow, "Revisión").Valor;
            Assert.True(b.Suspender(pausa ? TipoDeSuspension.PausaSolicitada : TipoDeSuspension.PorIncumplimientoORevision,
                "Revisión", "Resolver", pausa ? DateOnly.FromDateTime(decision.Instante.Date).AddDays(3) : null, !pausa, decision).EsExito);
            await repo.GuardarAsync(b);
            await unidad.ConfirmarAsync();
        }
        await using var consulta = bd.CrearScope();
        var proceso = consulta.ServiceProvider.GetRequiredService<ProcesoDeConclusion>();
        await proceso.Ejecutar(true, default);
        await proceso.Ejecutar(true, default);
        var db = consulta.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        Assert.Equal("Suspendida", await db.Becas.Select(x => x.Estado).SingleAsync());
        Assert.Equal(1, await db.OutboxMensajes.CountAsync(x => x.Tipo == "AvisoDeConclusion"));
        await pagos.DidNotReceiveWithAnyArgs().HayProgramados(default, default, default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reanuda_sin_duplicados_y_conserva_bitacora(bool tardia)
    {
        var ahora = new DateTimeOffset(2027, 1, 4, 12, 0, 0, TimeSpan.Zero);
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(_ => ahora);
        var pagos = Substitute.For<IConsultaDeDesembolsosPendientes>();
        bool? hay = null;
        pagos.HayProgramados(default, default, default).ReturnsForAnyArgs(_ => hay);
        var calendario = Substitute.For<IFinDePeriodo>();
        calendario.Obtener(default, default).ReturnsForAnyArgs((DateOnly?)new DateOnly(2027,1,1));
        var programa = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var id = Guid.NewGuid();
        var cfg = Substitute.For<IConfiguracionDelPrograma>();
        cfg.Obtener(default, default, default).ReturnsForAnyArgs(Result.Exito(new ConfiguracionAcademica(
            0, 20, [], actor, ExcepcionAConclusionAutomatica: true)));
        var contextos = Substitute.For<IContextosDeRenovacion>();
        var ventana = new VentanaDeRenovacion(new ProgramaId(programa), Guid.NewGuid(),
            PeriodoAcademico.Crear("2027-1").Valor, ahora.AddDays(-4), ahora.AddDays(-2));
        contextos.ObtenerAsync(null!, default).ReturnsForAnyArgs(new ContextoDeRenovacion(ventana, null, 10, null, actor, false));
        var receptor = new Comunicaciones();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
        {
            s.AddSingleton(reloj);
            s.AddSingleton(pagos);
            s.AddSingleton(calendario);
            s.AddSingleton(cfg);
            s.AddSingleton(contextos);
            s.AddHttpClient(DespachadorDeOutbox.NombreHttpClient).ConfigurePrimaryHttpMessageHandler(() => receptor);
        }, new Dictionary<string, string?> { ["EVENTOS_DESTINOS"] = "http://comunicaciones:8080/internos/eventos" });
        await using var scope = bd.CrearScope();
        var sp = scope.ServiceProvider;
        var sender = sp.GetRequiredService<ISender>();
        var alta = await sender.Send(new ProcesarOfertaAceptada(Guid.NewGuid(), id, Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), null, programa, Guid.NewGuid(), Guid.NewGuid(), "2026-1", 1200m, "USD", 4, false));
        Assert.True(alta.EsExito);
        var db = sp.GetRequiredService<GestionDeBecasDbContext>();
        async Task Ejecutar(bool fin)
        {
            await using var otro = bd.CrearScope();
            await otro.ServiceProvider.GetRequiredService<ProcesoDeConclusion>().Ejecutar(fin, default);
        }
        await Task.WhenAll(Ejecutar(false), Ejecutar(false));
        Assert.Equal(1, await db.Bitacora.CountAsync(x => x.TipoDeEvento == "RenovacionNoSolicitada"));
        if (tardia)
        {
            await using var nuevo = bd.CrearScope();
            var comando = nuevo.ServiceProvider.GetRequiredService<ISender>();
            Assert.True((await comando.Send(new AutorizarSolicitudTardia(id, Guid.NewGuid(), ahora.AddDays(1), "Caso"))).EsFallo);
            cfg.Obtener(default, default, default).ReturnsForAnyArgs(Result.Exito(new ConfiguracionAcademica(
                0, 20, [], actor, ExcepcionAConclusionAutomatica: false)));
            Assert.True((await comando.Send(new AutorizarSolicitudTardia(id, actor, ahora.AddDays(1), "Caso"))).EsFallo);
            cfg.Obtener(default, default, default).ReturnsForAnyArgs(Result.Exito(new ConfiguracionAcademica(
                0, 20, [], actor, ExcepcionAConclusionAutomatica: true)));
            Assert.True((await comando.Send(new AutorizarSolicitudTardia(id, actor, ahora.AddDays(1), "Caso"))).EsExito);
            await Ejecutar(true);
            await pagos.DidNotReceiveWithAnyArgs().HayProgramados(default, default, default);
            Assert.Equal(1, await db.Bitacora.CountAsync(x => x.TipoDeEvento == "SolicitudTardiaAutorizada"));
            ahora = ahora.AddDays(2);
        }
        await Ejecutar(true);
        Assert.Empty(await db.Set<AvanceDeConclusion>().Where(x => x.Proceso == "Gracia").ToListAsync());
        hay = true;
        await Task.WhenAll(Ejecutar(true), Ejecutar(true));
        Assert.Equal(1, await db.Set<AvanceDeConclusion>().CountAsync(x => x.Proceso == "Gracia"));
        Assert.False(await db.Bitacora.AnyAsync(x => x.TipoDeEvento == "BecaConcluida"));
        ahora = ahora.AddDays(tardia ? 5 : 1);
        hay = tardia;
        await Task.WhenAll(Ejecutar(true), Ejecutar(true));
        await Ejecutar(false);
        await Ejecutar(true);
        Assert.Equal("Concluida", await db.Becas.Select(x => x.Estado).SingleAsync());
        var cierre = await db.Bitacora.SingleAsync(x => x.TipoDeEvento == "BecaConcluida");
        var evento = await db.OutboxMensajes.SingleAsync(x => x.Tipo == "BecaConcluida");
        Assert.Equal(cierre.EventoId, evento.Id);
        async Task Despachar()
        {
            await using var envio = bd.CrearScope();
            await envio.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
        }
        await Despachar();
        Assert.Equal("Concluida", await db.Becas.Select(x => x.Estado).SingleAsync());
        Assert.Null(await db.OutboxMensajes.Where(x => x.Id == evento.Id).Select(x => x.ProcesadoEn).SingleAsync());
        receptor.Disponible = true;
        await Despachar();
        Assert.Equal(new[] { evento.Id, evento.Id }, receptor.Cierres);
        Assert.NotNull(await db.OutboxMensajes.Where(x => x.Id == evento.Id).Select(x => x.ProcesadoEn).SingleAsync());
        Assert.Equal(2, await db.OutboxMensajes.CountAsync(x => x.Tipo == "AvisoDeConclusion"));
    }
}
