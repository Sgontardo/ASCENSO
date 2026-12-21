using System.Net;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class PausasTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("180", 180)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("null", null)]
    [InlineData("\"180\"", null)]
    public void D5_aisla_maximo_invalido_de_otros_consumidores(string valor, int? esperado)
    {
        var json = JsonSerializer.Deserialize<JsonElement>("{\"escalaMaxima\":20,\"condiciones\":[],\"duracionMaximaDePausaEnDias\":" + valor + "}");
        var cfg = ConfiguracionAcademicaHttp.Leer(json);
        Assert.Equal(20, cfg!.EscalaMaxima);
        Assert.Equal(esperado, cfg.DuracionMaximaDePausaEnDias);
    }

    private sealed class Receptor(string tipo = "PausaSolicitada") : HttpMessageHandler
    {
        public List<Guid> Intentos { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var sobre = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct));
            if (sobre.GetProperty("tipo").GetString() == tipo)
            {
                Intentos.Add(sobre.GetProperty("eventoId").GetGuid());
                if (Intentos.Count == 1) return new(HttpStatusCode.ServiceUnavailable);
            }
            return new(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Reintenta_el_rechazo_sin_revertir_la_decision()
    {
        var receptor = new Receptor("PausaRechazada");
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient(DespachadorDeOutbox.NombreHttpClient).ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string,string?> { ["EVENTOS_DESTINOS"] = "http://comunicaciones:8080/internos/eventos" });
        await using var scope = bd.CrearScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<GestionDeBecasDbContext>();
        var id = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var solicitud = Guid.NewGuid();
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var alta = await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(Guid.NewGuid(), id,
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "2026-1", 1200m, "USD", 4, false));
        Assert.True(alta.EsExito);
        db.Add(new SolicitudDePausa(solicitud, id, Guid.NewGuid(), "privado", hoy, hoy.AddDays(2),
            "becas/privado.pdf", 30, actor, false, Guid.NewGuid(), DateTimeOffset.UtcNow));
        await db.SaveChangesAsync();
        var repo = sp.GetRequiredService<Application.Abstracciones.IBecaRepository>();
        var unidad = sp.GetRequiredService<Application.Abstracciones.IUnidadDeTrabajo>();
        await unidad.IniciarTransaccionAsync();
        var beca = (await repo.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
        var decision = ContextoDeDecision.Crear(actor, "Coordinador", DateTimeOffset.UtcNow, "Incompleta").Valor;
        Assert.True(beca.RechazarPausa(solicitud, "Incompleta", decision).EsExito);
        await repo.GuardarAsync(beca);
        await unidad.ConfirmarAsync();
        for (var i = 0; i < 2; i++)
        {
            await using var envio = bd.CrearScope();
            await envio.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
            Assert.Equal(EstadoSolicitudDePausa.Rechazada, await db.Set<SolicitudDePausa>().Select(p => p.Estado).SingleAsync());
        }
        Assert.Equal(2, receptor.Intentos.Count);
        Assert.Single(receptor.Intentos.Distinct());
    }

    [Fact]
    public async Task Compensa_antes_del_commit_y_reintenta_notificacion_despues()
    {
        var carpeta = Directory.CreateTempSubdirectory("hu59-");
        var usuario = Substitute.For<IUsuarioActual>();
        var titular = Guid.NewGuid();
        usuario.PersonaId.Returns(titular);
        var cfg = Substitute.For<IConfiguracionDelPrograma>();
        cfg.Obtener(default, default, default).ReturnsForAnyArgs(Result.Exito(new ConfiguracionAcademica(
            0, 20, [], Guid.NewGuid(), DuracionMaximaDePausaEnDias: 180)));
        var receptor = new Receptor();
        try
        {
            await using var bd = await postgres.CrearBaseMigradaAsync(s =>
            {
                s.AddSingleton(usuario);
                s.AddSingleton(cfg);
                s.AddHttpClient(DespachadorDeOutbox.NombreHttpClient).ConfigurePrimaryHttpMessageHandler(() => receptor);
            }, new Dictionary<string,string?>
            {
                ["EVENTOS_DESTINOS"] = "http://comunicaciones:8080/internos/eventos",
                ["ASPNETCORE_ENVIRONMENT"] = "Development",
                ["GESTION_BECAS_REPORTES_CARPETA_LOCAL"] = carpeta.FullName
            });
            var id = Guid.NewGuid();
            await using var scope = bd.CrearScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<GestionDeBecasDbContext>();
            var alta = await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(Guid.NewGuid(), id,
                Guid.NewGuid(), Guid.NewGuid(), titular, null, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                "2026-1", 1200m, "USD", 4, false));
            Assert.True(alta.EsExito);
            async Task<Result<PausaDto>> Pedir()
            {
                await using var operacion = bd.CrearScope();
                var inicio = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
                return await operacion.ServiceProvider.GetRequiredService<ISender>().Send(new SolicitarPausa(id,
                    "Privado", inicio, inicio.AddDays(10), new Constancia("justificante", "x.pdf", "application/pdf", "%PDF-1"u8.ToArray())));
            }
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE solicitudes_de_pausa ADD CONSTRAINT fallo_prueba CHECK (false)");
            await Assert.ThrowsAsync<DbUpdateException>(Pedir);
            Assert.Empty(carpeta.GetFiles("*", SearchOption.AllDirectories));
            Assert.False(await db.Bitacora.AnyAsync(x => x.TipoDeEvento == "PausaSolicitada"));
            Assert.False(await db.OutboxMensajes.AnyAsync(x => x.Tipo == "PausaSolicitada"));
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE solicitudes_de_pausa DROP CONSTRAINT fallo_prueba");
            var resultado = await Pedir();
            Assert.True(resultado.EsExito);
            var fila = await db.Set<SolicitudDePausa>().AsNoTracking().SingleAsync();
            var ruta = Path.Combine(carpeta.FullName, fila.Justificante);
            Assert.True(File.Exists(ruta));
            var lectura = await sp.GetRequiredService<ILectorDeJustificante>().Leer(fila.Justificante, default);
            Assert.Equal("%PDF-1"u8.ToArray(), lectura.Valor.Bytes);
            for (var n = 0; n < 2; n++)
            {
                await using var envio = bd.CrearScope();
                await envio.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
                Assert.Equal(EstadoSolicitudDePausa.Pendiente, (await db.Set<SolicitudDePausa>().AsNoTracking().SingleAsync()).Estado);
            }
            Assert.Equal(2, receptor.Intentos.Count);
            Assert.Single(receptor.Intentos.Distinct());
            var retiro = await sp.GetRequiredService<ISender>().Send(new RetirarSolicitudDePausa(fila.Id, id));
            Assert.True(retiro.EsExito);
            Assert.True(File.Exists(ruta));
        }
        finally { carpeta.Delete(true); }
    }
}
