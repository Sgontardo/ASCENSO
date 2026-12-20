using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class RenovacionesTests(PostgresFixture postgres)
{
    sealed class Receptor : HttpMessageHandler
    {
        public int Intentos;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(++Intentos == 1 ? System.Net.HttpStatusCode.ServiceUnavailable : System.Net.HttpStatusCode.OK));
    }

    [Fact]
    public async Task Renovacion_reintenta_el_aviso_sin_repetir_la_solicitud()
    {
        var receptor = new Receptor();
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string, string?> { ["GESTION_BECAS_COMUNICACIONES_EVENTOS_URL"] = "https://comunicaciones/internos/eventos" });
        var id = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var renovacionId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var decision = ContextoDeDecision.Crear(persona, "Becario", ahora, "Solicitar renovación").Valor;
        var ventana = new VentanaDeRenovacion(new ProgramaId(programa), periodoId,
            PeriodoAcademico.Crear("2026-2").Valor, ahora.AddDays(-1), ahora.AddDays(1));

        await using (var scope = baseDatos.CrearScope())
        {
            var servicios = scope.ServiceProvider;
            var otorgamiento = await servicios.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(
                Guid.NewGuid(), id, Guid.NewGuid(), Guid.NewGuid(), persona, null, programa, Guid.NewGuid(),
                Guid.NewGuid(), "2026-1", 1200m, "USD", 4, false));
            otorgamiento.EsExito.Should().BeTrue();
            var repositorio = servicios.GetRequiredService<IBecaRepository>();
            var unidad = servicios.GetRequiredService<IUnidadDeTrabajo>();
            await unidad.IniciarTransaccionAsync();
            var beca = (await repositorio.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
            beca.SolicitarRenovacion(renovacionId, ventana, Dinero.Crear(900, "USD").Valor, decision)
                .EsExito.Should().BeTrue();
            await repositorio.GuardarAsync(beca);
            await unidad.ConfirmarAsync();
        }
        await using var lectura = baseDatos.CrearScope();
        var db = lectura.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var despacho = lectura.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();
        (await despacho.DespacharPendientesAsync()).Should().Be(0);
        (await db.Renovaciones.SingleAsync()).Id.Should().Be(renovacionId);
        (await despacho.DespacharPendientesAsync()).Should().Be(1);
        receptor.Intentos.Should().Be(2);
        (await db.Bitacora.CountAsync(b => b.TipoDeEvento == "RenovacionSolicitada")).Should().Be(1);
    }
}
