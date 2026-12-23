using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Base;

/// <summary>Base del servicio: arranca con sus migraciones y la bandeja de eventos guarda cada evento una sola vez.</summary>
public sealed class BaseDelServicioTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public BaseDelServicioTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Salud_ServicioLevantado_Responde()
    {
        (await _api.CreateClient().GetAsync("salud")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task BandejaDeEventos_EventoDuplicado_LoDescarta()
    {
        var cliente = _api.ClienteDeServicio();
        var sobre = new { eventoId = Guid.NewGuid(), tipo = "EventoDePrueba", origen = "Ascenso.Pruebas",
            ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba", contenido = new { valor = 1 } };

        (await cliente.PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        var repetido = await cliente.PostAsJsonAsync("internos/eventos", sobre);
        (await repetido.Content.ReadAsStringAsync()).Should().Contain("\"duplicado\":true");
        (await cliente.PostAsJsonAsync("internos/eventos", new { tipo = "SinId" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await using var alcance = _api.Services.CreateAsyncScope();
        (await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().EventosRecibidos
            .CountAsync(e => e.EventoId == sobre.eventoId)).Should().Be(1);
    }

    [Fact]
    public async Task BandejaDeEventos_SobreConOtroDesfaseHorario_SeGuardaEnUtc()
    {
        var ocurrido = new DateTimeOffset(2026, 12, 6, 20, 30, 0, TimeSpan.FromHours(-4));
        var sobre = new { eventoId = Guid.NewGuid(), tipo = "EventoDePrueba", origen = "Ascenso.Pruebas", ocurridoEn = ocurrido,
            correlacion = "prueba", contenido = new { valor = 1 } };

        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);

        await using var alcance = _api.Services.CreateAsyncScope();
        (await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().EventosRecibidos
            .SingleAsync(e => e.EventoId == sobre.eventoId)).OcurridoEn.Should().Be(ocurrido);
    }
}
