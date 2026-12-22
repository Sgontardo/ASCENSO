using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;
[Collection(ColeccionPostgres.Nombre)]
public class SeguimientoTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migracion_revierte_y_reaplica_sin_eliminar_certificados()
    {
        await using var bd = await postgres.CrearBaseMigradaAsync();
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync("20261217021624_Hu46FinDePausa");
        Assert.True(await db.Database.SqlQueryRaw<bool>("""
            SELECT to_regclass('public.reportes_academicos_certificados') IS NOT NULL
               AND to_regclass('public.reportes_academicos') IS NULL AS "Value"
            """).SingleAsync());
        await db.Database.MigrateAsync();
        Assert.Empty(await db.Set<ReporteFila>().ToListAsync());
    }
    [Fact]
    public async Task Apertura_repetida_es_idempotente()
    {
        await using var baseDatos = await postgres.CrearBaseMigradaAsync();
        await using var scope = baseDatos.CrearScope();
        var repo = scope.ServiceProvider.GetRequiredService<ISeguimientos>();
        var u = scope.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        var e = new ProcesarPeriodoDeReporteAbierto(Guid.NewGuid(), Guid.NewGuid(), "2026-2", new(2027, 2, 1), null);
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var programa = Guid.NewGuid();
        e = e with { ProgramaId = programa };
        foreach (var estado in new[] { "Activa", "Suspendida", "Renovada", "Concluida", "Revocada", "Otorgada", "Activa" })
        {
            db.Becas.Add(new BecaFila
            {
                Id = Guid.NewGuid(),
                ProgramaId = db.Becas.Local.Count == 6 ? Guid.NewGuid() : programa,
                UniversidadId = Guid.NewGuid(),
                PersonaId = Guid.NewGuid(),
                BecarioId = Guid.NewGuid(),
                OfertaId = Guid.NewGuid(),
                PeriodoAcademicoId = e.PeriodoAcademicoId,
                PeriodoActual = e.Periodo,
                Estado = estado,
                DuracionEnPeriodos = 4,
                PeriodosCubiertos = 1,
                MontoAprobadoDelPeriodo = 100
            });
        }
        await db.SaveChangesAsync();
        for (int i = 0; i < 3; i++)
        {
            await u.IniciarTransaccionAsync();
            if (i == 2) e = e with { EventoId = Guid.NewGuid() };
            Assert.True((await repo.Abrir(e, default)).EsExito);
            await u.ConfirmarAsync();
        }
        Assert.Single(await db.Set<PeriodoReporteFila>().ToArrayAsync());
        Assert.Equal(3, await db.Set<SeguimientoFila>().CountAsync());
        var fila = await db.Set<SeguimientoFila>().FirstAsync();
        db.Add(new SeguimientoFila { BecaId = fila.BecaId, Periodo = fila.Periodo, PeriodoAcademicoId = fila.PeriodoAcademicoId, Limite = fila.Limite });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
    [Fact]
    public async Task Almacen_local_compensa_las_cargas()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var c = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["GESTION_BECAS_REPORTES_CARPETA_LOCAL"] = carpeta
        }).Build();
        var almacen = new AlmacenDeArchivos(c, Microsoft.Extensions.Logging.Abstractions.NullLogger<AlmacenDeArchivos>.Instance);
        await almacen.Subir("nota.pdf", new Constancia("notas", "nota.pdf", "application/pdf", "%PDF-1"u8.ToArray()), default);
        Assert.True(File.Exists(Path.Combine(carpeta, "nota.pdf")));
        await almacen.Compensar();
        Assert.Empty(Directory.GetFiles(carpeta));
        Directory.Delete(carpeta);
    }
    sealed class Destino : HttpMessageHandler
    {
        public List<string> Historial { get; } = [];
        public int Intentos;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var host = request.RequestUri!.Host;
            if (host == "id") return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "test" }) };
            var cuerpo = await request.Content!.ReadAsStringAsync(ct);
            if (host == "historial") Historial.Add(cuerpo);
            if (host == "comunicaciones")
            {
                Assert.DoesNotContain("promedio", cuerpo);
                if (++Intentos == 1) return new(HttpStatusCode.ServiceUnavailable);
            }
            return new(HttpStatusCode.OK);
        }
    }
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Solo_toma_mensajes_con_todos_sus_destinos(bool comunicaciones, bool reporteria)
    {
        var destino = new Destino { Intentos = 1 };
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => destino),
            new Dictionary<string, string?>
            {
                ["EVENTOS_DESTINOS"] = comunicaciones ? "https://comunicaciones/internos/eventos" : "https://otro/internos/eventos",
                ["GESTION_BECAS_REPORTERIA_EVENTOS_URL"] = reporteria ? "https://reporteria/internos/eventos" : null
            });
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        foreach (var tipo in new[] { "ReporteAcademicoRecibido", "RegistroDeBitacora", "ReporteAcademicoTardio" })
            db.OutboxMensajes.Add(new OutboxMensajeFila
            {
                Id = Guid.NewGuid(),
                Tipo = tipo,
                Origen = "Ascenso.GestionDeBecas",
                CreadoEn = DateTimeOffset.UtcNow,
                OcurridoEn = DateTimeOffset.UtcNow
            });
        await db.SaveChangesAsync();
        var d = scope.ServiceProvider.GetRequiredService<Infrastructure.Mensajeria.DespachadorDeOutbox>();
        var esperados = reporteria
            ? new[] { "RegistroDeBitacora", "ReporteAcademicoTardio" }
            : new[] { "ReporteAcademicoTardio" };
        Assert.Equal(esperados.Length, await d.DespacharPendientesAsync());
        Assert.Equal(0, await d.DespacharPendientesAsync());
        var filas = await db.OutboxMensajes.AsNoTracking().ToListAsync();
        Assert.Equal(esperados, filas.Where(x => x.ProcesadoEn != null).Select(x => x.Tipo).OrderBy(x => x).ToArray());
        Assert.All(filas.Where(x => x.ProcesadoEn == null), x => Assert.Equal(0, x.Intentos));
        Assert.Equal(comunicaciones ? 2 : 1, destino.Intentos);
    }

    [Fact]
    public async Task Aviso_universitario_reintenta_sin_exponer_nota()
    {
        var destino = new Destino();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => destino),
            new Dictionary<string, string?> { ["GESTION_BECAS_COMUNICACIONES_EVENTOS_URL"] = "https://comunicaciones/internos/eventos" });
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = Guid.NewGuid(),
            Tipo = "ReporteAcademicoCertificadoPorUniversidad",
            Origen = "Ascenso.GestionDeBecas",
            Contenido = "{\"promedio\":19}",
            CreadoEn = DateTimeOffset.UtcNow,
            OcurridoEn = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        var d = scope.ServiceProvider.GetRequiredService<Infrastructure.Mensajeria.DespachadorDeOutbox>();
        Assert.Equal(0, await d.DespacharPendientesAsync());
        Assert.Equal(1, await d.DespacharPendientesAsync());
    }

    [Fact]
    public async Task Reintenta_aviso_y_solo_envia_tardio_al_historial()
    {
        var destino = new Destino();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
        {
            foreach (var nombre in new[] { "OutboxEventos", "OutboxProgramas" })
                s.AddHttpClient(nombre).ConfigurePrimaryHttpMessageHandler(() => destino);
        }, new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "https://id",
            ["KEYCLOAK_REALM"] = "test",
            ["GESTION_BECAS_PROGRAMAS_CLIENT_ID"] = "test",
            ["GESTION_BECAS_PROGRAMAS_CLIENT_SECRET"] = "test",
            ["GESTION_BECAS_PROGRAMAS_EVENTOS_URL"] = "https://historial/internos/eventos",
            ["GESTION_BECAS_COMUNICACIONES_EVENTOS_URL"] = "https://comunicaciones/internos/eventos",
            ["GESTION_BECAS_REPORTERIA_EVENTOS_URL"] = "https://reporteria/internos/eventos"
        });
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        foreach (var tipo in new[] { "ReporteAcademicoRecibido", "ReporteAcademicoTardio" })
            db.OutboxMensajes.Add(new OutboxMensajeFila
            {
                Id = Guid.NewGuid(),
                Tipo = tipo,
                Origen = "Ascenso.GestionDeBecas",
                CreadoEn = DateTimeOffset.UtcNow,
                OcurridoEn = DateTimeOffset.UtcNow,
                Contenido = """{"entregaTardia":true,"promedio":12}"""
            });
        await db.SaveChangesAsync();
        var d = scope.ServiceProvider.GetRequiredService<Infrastructure.Mensajeria.DespachadorDeOutbox>();
        Assert.Equal(1, await d.DespacharPendientesAsync());
        Assert.Equal(1, await d.DespacharPendientesAsync());
        Assert.Equal(0, await d.DespacharPendientesAsync());
        Assert.Contains("ReporteAcademicoTardio", Assert.Single(destino.Historial.Distinct()));
        Assert.Equal(3, destino.Intentos);
    }
    [Fact]
    public async Task Despachador_ReporteAcademicoTardioSinComunicaciones_EntregaAReporteria()
    {
        var receptor = new ReceptorOutbox();
        await using var bd = await postgres.CrearBaseMigradaAsync(
            s => s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string, string?>
            {
                ["GESTION_BECAS_REPORTERIA_EVENTOS_URL"] = "https://reporteria/internos/eventos"
            });
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var id = Guid.NewGuid();
        db.OutboxMensajes.Add(new OutboxMensajeFila
        {
            Id = id,
            Tipo = "ReporteAcademicoTardio",
            Origen = "Ascenso.GestionDeBecas",
            CreadoEn = DateTimeOffset.UtcNow,
            OcurridoEn = DateTimeOffset.UtcNow,
            Contenido = """{"becaId":"33333333-3333-3333-3333-333333333333","entregaTardia":true,"promedio":14.5,"escalaMaxima":20}"""
        });
        await db.SaveChangesAsync();
        var despachador = scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();

        Assert.Equal(1, await despachador.DespacharPendientesAsync());

        var enviado = Assert.Single(receptor.Enviados);
        enviado.Ruta.Host.Should().Be("reporteria");
        using var doc = JsonDocument.Parse(enviado.Cuerpo);
        doc.RootElement.GetProperty("tipo").GetString().Should().Be("ReporteAcademicoTardio");
        var contenido = doc.RootElement.GetProperty("contenido");
        contenido.GetProperty("promedio").GetDecimal().Should().Be(14.5m);
        contenido.GetProperty("escalaMaxima").GetDecimal().Should().Be(20m);
        (await db.OutboxMensajes.AsNoTracking().SingleAsync(x => x.Id == id)).ProcesadoEn.Should().NotBeNull();
    }

    [Fact]
    public async Task Despachador_ProyeccionAcademicaCertificada_EntregaReporteConEscalaMaxima()
    {
        var receptor = new ReceptorOutbox();
        await using var bd = await postgres.CrearBaseMigradaAsync(
            s => s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string, string?>
            {
                ["GESTION_BECAS_REPORTERIA_EVENTOS_URL"] = "https://reporteria/internos/eventos"
            });
        await using var scope = bd.CrearScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<GestionDeBecasDbContext>();
        var ahora = DateTimeOffset.UtcNow;
        var decision = ContextoDeDecision.Crear(Guid.NewGuid(), "Universidad", ahora, "Certificación académica").Valor;
        var seguimiento = SeguimientoAcademico.Abrir(Guid.NewGuid(), Guid.NewGuid(), "2026-2",
            DateOnly.FromDateTime(ahora.Date)).Valor;
        var certificado = new Certificado(1,
            new DatosAcademicos(8.4m, 4, 0, "Inscrito", new Dictionary<string, string>()), 10, "referencia-de-prueba");
        var registro = seguimiento.RecibirReporteCertificado(
            new EstatusAcademicoNormalizado(certificado),
            new ConfiguracionAcademica(0, 10, [], Guid.NewGuid()),
            decision, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        registro.EsExito.Should().BeTrue();
        db.RegistrarAgregado(seguimiento);
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();

        var proyeccion = await db.OutboxMensajes.AsNoTracking()
            .SingleAsync(m => m.Tipo == "ProyeccionAcademicaCertificada");
        using (var previo = JsonDocument.Parse(proyeccion.Contenido))
        {
            previo.RootElement.GetProperty("promedio").GetDecimal().Should().Be(16.8m);
            previo.RootElement.GetProperty("escalaMaxima").GetDecimal().Should().Be(20m);
        }

        var despachador = sp.GetRequiredService<DespachadorDeOutbox>();
        await despachador.DespacharPendientesAsync();
        var recibidos = receptor.Enviados.Select(x =>
        {
            using var doc = JsonDocument.Parse(x.Cuerpo);
            return doc.RootElement.Clone();
        }).Where(x => x.GetProperty("tipo").GetString() == "ReporteAcademicoRecibido").ToArray();
        var recibido = Assert.Single(recibidos);
        var contenido = recibido.GetProperty("contenido");
        contenido.GetProperty("promedio").GetDecimal().Should().Be(16.8m);
        contenido.GetProperty("escalaMaxima").GetDecimal().Should().Be(20m);
    }

    private sealed class ReceptorOutbox : HttpMessageHandler
    {
        public List<(Uri Ruta, string Cuerpo)> Enviados { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var cuerpo = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            Enviados.Add((request.RequestUri!, cuerpo));
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    sealed class Simulado : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method == HttpMethod.Post) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { access_token = "prueba" }) });
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Contains("configuracion-academica", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { escalaMinima = 0, escalaMaxima = 10, coordinadorId = Guid.NewGuid(), condiciones = new[] { new { nombre = "Horas", tipoDeDato = 1, obligatoria = true } } }) });
        }
    }
    [Fact]
    public async Task Consulta_con_token_de_servicio()
    {
        var c = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AREA3_PROGRAMAS_URL"] = "https://programas",
            ["KEYCLOAK_URL"] = "https://id",
            ["KEYCLOAK_REALM"] = "test",
            ["GESTION_BECAS_CONFIGURACION_ACADEMICA_CLIENT_ID"] = "test",
            ["GESTION_BECAS_CONFIGURACION_ACADEMICA_CLIENT_SECRET"] = "test"
        }).Build();
        using var http = new HttpClient(new Simulado());
        var r = await new ConfiguracionAcademicaHttp(http, c).Obtener(Guid.NewGuid(), Guid.NewGuid(), default);
        Assert.Equal(10, r.Valor.EscalaMaxima);
        Assert.Equal("Horas", Assert.Single(r.Valor.Condiciones).Nombre);
    }
}
