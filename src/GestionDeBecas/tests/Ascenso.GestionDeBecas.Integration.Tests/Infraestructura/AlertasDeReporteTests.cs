using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.Json;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class AlertasDeReporteTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("Suspension", 2)]
    [InlineData("Revocacion", 3)]
    [InlineData("LlamadoDeAtencion", 1)]
    [InlineData("NoExiste", null)]
    [InlineData("2", null)]
    [InlineData(null, null)]
    public void D4_opcional_no_invalida_la_configuracion(string? valor, int? esperado)
    {
        var json = JsonSerializer.SerializeToElement(new { escalaMinima = 0, escalaMaxima = 20, condiciones = Array.Empty<object>(),
            coordinadorId = Guid.NewGuid(), consecuenciaPorReporteNoEntregado = valor });
        var config = ConfiguracionAcademicaHttp.Leer(json)!;
        Assert.Equal(20, config.EscalaMaxima);
        Assert.Equal(esperado, (int?)config.ConsecuenciaPorReporteNoEntregado);
    }

    sealed class Receptor : HttpMessageHandler
    {
        public List<Guid> Eventos { get; } = [];
        public List<string> Tipos { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            using var json = JsonDocument.Parse(await req.Content!.ReadAsStringAsync(ct));
            Assert.DoesNotContain("promedio", json.RootElement.ToString());
            Eventos.Add(json.RootElement.GetProperty("eventoId").GetGuid());
            Tipos.Add(json.RootElement.GetProperty("tipo").GetString()!);
            return new(Eventos.Count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK);
        }
    }

    sealed class Reloj : IReloj
    {
        public DateTimeOffset Ahora { get; set; } = new(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);
    }

    sealed class Programa : IConfiguracionDelPrograma
    {
        public ConfiguracionAcademica Datos = new(0, 20, [], Guid.NewGuid());
        public Task<Domain.Comun.Result<ConfiguracionAcademica>> Obtener(Guid programa, Guid universidad, CancellationToken ct) =>
            Task.FromResult((Domain.Comun.Result<ConfiguracionAcademica>)Datos);
    }

    [Fact]
    public async Task Trabajos_concurrentes_recuperan_D4_y_descartan_avisos_obsoletos()
    {
        var receptor = new Receptor();
        var reloj = new Reloj();
        var programa = new Programa();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
        {
            s.AddSingleton<IReloj>(reloj);
            s.AddSingleton<IConfiguracionDelPrograma>(programa);
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor);
        }, new Dictionary<string,string?> { ["EVENTOS_DESTINOS"] = "https://comunicaciones/internos/eventos" });
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var b = new BecaFila { Id = Guid.NewGuid(), ProgramaId = Guid.NewGuid(), UniversidadId = Guid.NewGuid(),
            PersonaId = Guid.NewGuid(), BecarioId = Guid.NewGuid(), OfertaId = Guid.NewGuid(),
            PeriodoAcademicoId = Guid.NewGuid(), PeriodoActual = "2026-2", Estado = "Activa", DuracionEnPeriodos = 4,
            PeriodosCubiertos = 1, MontoAprobadoDelPeriodo = 100 };
        db.Add(b);
        var id = Guid.NewGuid();
        db.Add(new SeguimientoFila { Id = id, BecaId = b.Id, PeriodoAcademicoId = b.PeriodoAcademicoId,
            Periodo = b.PeriodoActual, Limite = new(2026,6,30) });
        await db.SaveChangesAsync();
        async Task Ejecutar()
        {
            await using var trabajo = bd.CrearScope();
            await trabajo.ServiceProvider.GetRequiredService<Infrastructure.Seguimiento.ProcesoDeAlertasDeReporte>().Ejecutar(default);
        }
        await Task.WhenAll(Ejecutar(), Ejecutar());
        reloj.Ahora = reloj.Ahora.AddDays(7);
        await Ejecutar();
        reloj.Ahora = reloj.Ahora.AddDays(7);
        await Ejecutar();
        Assert.Empty(await db.Set<ConsecuenciaPropuesta>().ToListAsync());
        Assert.Single(await db.OutboxMensajes.Where(m => m.Tipo == "ConfiguracionDeReporteAcademicoFaltante").ToListAsync());
        programa.Datos = programa.Datos with { ConsecuenciaPorReporteNoEntregado = ConsecuenciaDePermanencia.Revocacion };
        await Ejecutar();
        Assert.Single(await db.Set<ConsecuenciaPropuesta>().ToListAsync());
        Assert.Equal("Activa", (await db.Becas.AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(3, await db.Bitacora.CountAsync(x => x.ActorRol == "Sistema"));
        db.Add(new ReporteFila { Id = Guid.NewGuid(), SeguimientoId = id, Version = 1, EsVigente = true,
            Datos = JsonSerializer.Serialize(new { Estado = "Recibido", EntregaTardia = true }) });
        await db.SaveChangesAsync();
        reloj.Ahora = reloj.Ahora.AddDays(7);
        await Ejecutar();
        Assert.Equal(3, await db.Set<AvisoFila>().CountAsync());
        await scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
        // Solo la incidencia de configuración y la propuesta pendiente (D53-08) conservan vigencia.
        Assert.Equal(2, receptor.Eventos.Count);
        Assert.Contains("ConfiguracionDeReporteAcademicoFaltante", receptor.Tipos);
        Assert.Contains("ConsecuenciaPorReporteNoEntregadoPropuesta", receptor.Tipos);
    }

    [Fact]
    public async Task Reanuda_sin_duplicar_y_conserva_bitacora_si_falla_comunicaciones()
    {
        var receptor = new Receptor();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string,string?> { ["EVENTOS_DESTINOS"] = "https://comunicaciones/internos/eventos" });
        await using var scope = bd.CrearScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<GestionDeBecasDbContext>();
        var fin = new DateOnly(2026,6,30);
        var periodo = Guid.NewGuid();
        foreach (var estado in new[] { "Activa", "Renovada", "Suspendida", "Concluida", "Revocada" })
        {
            var b = new BecaFila { Id = Guid.NewGuid(), ProgramaId = Guid.NewGuid(), UniversidadId = Guid.NewGuid(),
                PersonaId = Guid.NewGuid(), BecarioId = Guid.NewGuid(), OfertaId = Guid.NewGuid(),
                PeriodoAcademicoId = periodo, PeriodoActual = "2026-2", Estado = estado, DuracionEnPeriodos = 4,
                PeriodosCubiertos = 1, MontoAprobadoDelPeriodo = 100 };
            db.Add(b);
            db.Add(new SeguimientoFila { Id = Guid.NewGuid(), BecaId = b.Id, PeriodoAcademicoId = periodo, Periodo = "2026-2", Limite = fin });
        }
        await db.SaveChangesAsync();
        var q = sp.GetRequiredService<IBecasQueries>();
        Assert.Empty(await q.Vencidas(fin, Guid.Empty, 10, default));
        var candidatos = await q.Vencidas(fin.AddDays(1), Guid.Empty, 10, default);
        Assert.Equal(3, candidatos.Length);
        var config = new ConfiguracionAcademica(0,20,[],Guid.NewGuid(), ConsecuenciaPorReporteNoEntregado: ConsecuenciaDePermanencia.Suspension);
        var repo = sp.GetRequiredService<IAlertasDeReporte>();
        foreach (var n in new[] { 1, 1, 8, 15, 22 })
        {
            var dia = fin.AddDays(n);
            var ahora = new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            foreach (var c in candidatos) await repo.Registrar(c, dia, ahora, 7, config, default);
            await repo.Resumir(ahora, default);
        }
        Assert.Equal(12, await db.Set<AvisoFila>().CountAsync());
        Assert.Equal(3, await db.Set<ConsecuenciaPropuesta>().CountAsync());
        var resumenes = await db.OutboxMensajes.Where(m => m.Tipo == "ResumenDeReportesAcademicosNoEntregados")
            .OrderBy(m => m.OcurridoEn).ToListAsync();
        Assert.Equal(4, resumenes.Count);
        using (var r1 = JsonDocument.Parse(resumenes[0].Contenido))
            Assert.All(r1.RootElement.GetProperty("becas").EnumerateArray(), x => Assert.Equal(JsonValueKind.Null, x.GetProperty("propuestaId").ValueKind));
        using (var r3 = JsonDocument.Parse(resumenes[2].Contenido))
            Assert.All(r3.RootElement.GetProperty("becas").EnumerateArray(), x => Assert.NotEqual(Guid.Empty, x.GetProperty("propuestaId").GetGuid()));
        Assert.Equal(12, await db.OutboxMensajes.CountAsync(m => m.Tipo == "RegistroDeBitacora"));
        var d = sp.GetRequiredService<DespachadorDeOutbox>();
        await d.DespacharPendientesAsync();
        Assert.Equal(12, await db.Bitacora.CountAsync());
        await d.DespacharPendientesAsync();
        Assert.Equal(2, receptor.Eventos.Count(id => id == receptor.Eventos.First()));
        var primero = candidatos[0];
        db.Add(new ReporteFila { Id = Guid.NewGuid(), SeguimientoId = primero.Id, Version = 1, EsVigente = true,
            Datos = JsonSerializer.Serialize(new { Estado = "Recibido", EntregaTardia = true }) });
        await db.SaveChangesAsync();
        Assert.Equal(2, (await q.Vencidas(fin.AddDays(29), Guid.Empty, 10, default)).Length);
    }
}
