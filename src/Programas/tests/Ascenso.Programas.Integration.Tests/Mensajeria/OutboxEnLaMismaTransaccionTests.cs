using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Integration.Tests.Api;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Mensajeria;

/// <summary>
/// Cambio técnico, tarea 7.2 (spec "Eventos de integración en la misma transacción"): el mensaje queda en el outbox
/// junto con el cambio que lo origina; si la operación se rechaza, no queda mensaje.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class OutboxEnLaMismaTransaccionTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;
    private readonly BaseDeDatosFixture _bd;

    public OutboxEnLaMismaTransaccionTests(ApiDePrueba api, BaseDeDatosFixture bd)
    {
        _api = api;
        _bd = bd;
    }

    private async Task<List<(string Tipo, JsonElement Contenido)>> MensajesAsync(string tipo)
    {
        await using var db = new BecasDbContext(_bd.Opciones);
        var filas = await db.Outbox.AsNoTracking().Where(m => m.Tipo == tipo).ToListAsync();
        return filas.Select(m => (m.Tipo, JsonDocument.Parse(m.Contenido).RootElement)).ToList();
    }

    private async Task<Guid> ProgramaAsync(Guid donante, decimal monto)
    {
        var r = await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Beca Outbox " + Guid.NewGuid().ToString()[..8],
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 5,
            DuracionPeriodos = 2,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = donante, Monto = monto } }
        });
        r.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task DonanteRegistrado_QuedaEnElOutbox_SinIdentificacionNiContacto()
    {
        var donante = await _api.RegistrarDonanteAsync();

        var mensaje = (await MensajesAsync("DonanteRegistrado"))
            .Should().ContainSingle(m => m.Contenido.GetProperty("donanteId").GetGuid() == donante).Subject;
        mensaje.Contenido.GetRawText().Should().NotContain("@").And.NotContain("identificacion");
    }

    [Fact]
    public async Task ProgramaRegistrado_QuedaEnElOutboxConSuActor()
    {
        var programa = await ProgramaAsync(await _api.RegistrarDonanteAsync(), 5_000m);

        var mensaje = (await MensajesAsync("ProgramaDeBecaRegistrado"))
            .Should().ContainSingle(m => m.Contenido.GetProperty("programaId").GetGuid() == programa).Subject;
        mensaje.Contenido.GetProperty("actorRol").GetString().Should().Be("Direccion");
    }

    [Fact]
    public async Task ProgramaAprobado_ElEventoPublicadoQuedaEnElOutboxAlGuardar()
    {
        // Spec "Programa aprobado": la decisión de la Dirección publica ProgramaDeBecaAprobado por MediatR (HU-28);
        // el manejador del outbox lo agrega al mismo contexto y queda guardado con el cambio.
        var programaId = Guid.NewGuid();
        using (var alcance = _api.Services.CreateScope())
        {
            var publicador = alcance.ServiceProvider.GetRequiredService<MediatR.IPublisher>();
            await publicador.Publish(new Ascenso.Programas.Application.Events.DomainEventNotification<Ascenso.Programas.Domain.Programas.Events.ProgramaDeBecaAprobado>(
                new(programaId, Guid.NewGuid(), Guid.NewGuid(), 2, "Aprobado", DateTimeOffset.UtcNow),
                Guid.NewGuid(), "Direccion", "Aprobación del programa"));
            await alcance.ServiceProvider.GetRequiredService<BecasDbContext>().SaveChangesAsync();
        }

        var mensaje = (await MensajesAsync("ProgramaDeBecaAprobado"))
            .Should().ContainSingle(m => m.Contenido.GetProperty("programaId").GetGuid() == programaId).Subject;
        mensaje.Contenido.GetProperty("versionRevisada").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task OperacionRechazada_NoDejaMensaje()
    {
        var programa = await ProgramaAsync(await _api.RegistrarDonanteAsync(), 5_000m);
        var cliente = _api.Cliente("AdministradorFinanciero");
        var aporte = (await cliente.GetFromJsonAsync<JsonElement>($"/api/programas/aportes?programaId={programa}"))
            .EnumerateArray().First().GetProperty("aporteId").GetGuid();

        var r = await cliente.PostAsJsonAsync($"/api/programas/{programa}/aportes/{aporte}/ajustes",
            new { Monto = -8_000m, Justificacion = "Retiro del donante" });

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await MensajesAsync("AporteAjustado"))
            .Should().NotContain(m => m.Contenido.GetProperty("programaId").GetGuid() == programa);
    }
}
