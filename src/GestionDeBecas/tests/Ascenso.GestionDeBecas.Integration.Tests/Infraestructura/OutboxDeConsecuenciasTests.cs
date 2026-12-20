using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class OutboxDeConsecuenciasTests(PostgresFixture postgres)
{
    sealed class Receptor : HttpMessageHandler
    {
        public int Intentos;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(++Intentos == 1 ? System.Net.HttpStatusCode.ServiceUnavailable : System.Net.HttpStatusCode.OK));
    }

    [Fact]
    public async Task Descarte_persiste_y_reintenta()
    {
        var receptor = new Receptor();
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string, string?> { ["GESTION_BECAS_COMUNICACIONES_EVENTOS_URL"] = "https://comunicaciones/internos/eventos" });
        await using var scope = bd.CrearScope();
        var servicios = scope.ServiceProvider;
        var db = servicios.GetRequiredService<GestionDeBecasDbContext>();
        var id = await ConsecuenciasTests.Preparar(db);
        var u = servicios.GetRequiredService<IUnidadDeTrabajo>();
        var repo = servicios.GetRequiredService<IConsecuencias>();
        await u.IniciarTransaccionAsync(default);
        var (s, p) = (await repo.Bloquear(id, id, id, default))!;
        var d = Domain.Comun.ContextoDeDecision.Crear(id, "Coordinador", DateTimeOffset.UtcNow, "Excepción").Valor;
        s.DescartarConsecuencia(p, d, new(id, id, id));
        repo.Guardar(s);
        await u.ConfirmarAsync(default);
        var despacho = servicios.GetRequiredService<DespachadorDeOutbox>();
        Assert.Equal(0, await despacho.DespacharPendientesAsync());
        Assert.Equal("Descartada", (await db.Set<ConsecuenciaPropuesta>().AsNoTracking().SingleAsync()).Estado);
        Assert.Equal("Excepción", (await db.Bitacora.SingleAsync()).Justificacion);
        Assert.True(await db.OutboxMensajes.AnyAsync(x => x.Tipo == "RegistroDeBitacora"));
        Assert.Equal(1, await despacho.DespacharPendientesAsync());
        Assert.Equal(2, receptor.Intentos);
    }
}
