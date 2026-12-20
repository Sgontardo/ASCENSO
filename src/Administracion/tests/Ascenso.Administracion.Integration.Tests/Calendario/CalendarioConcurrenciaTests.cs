using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Administracion.Application.Calendario;
using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Calendario;

/// <summary>
/// Tarea 6.4 (HU-78): dos activaciones anticipadas simultáneas sobre el calendario académico contra PostgreSQL real
/// garantizan una única transición: exactamente un 200, un único periodo Actual y ningún PeriodoActualCambiado duplicado.
/// </summary>
public sealed class CalendarioConcurrenciaTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public CalendarioConcurrenciaTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task DosActivacionesAnticipadasSimultaneas_DejanUnSoloResultadoYUnUnicoPeriodoActual()
    {
        var direccion = _api.ClienteDe("Direccion");
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var actual = await Crear(direccion, "2026-1", hoy.AddDays(-30), hoy.AddDays(60));
        actual.Estado.Should().Be(EstadoDePeriodo.Actual);
        var siguiente = await Crear(direccion, "2026-2", hoy.AddDays(70), hoy.AddDays(200));
        siguiente.Estado.Should().Be(EstadoDePeriodo.Futuro);

        int antes;
        await using (var alcance = _api.Services.CreateAsyncScope())
            antes = await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Outbox
                .CountAsync(o => o.Tipo == nameof(PeriodoActualCambiado));

        const string ruta = "api/calendario/periodos/2026-2/activacion-anticipada";
        var cuerpo = new { justificacion = "inicio adelantado por la universidad", confirmado = true };
        var compuerta = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var clienteA = _api.ClienteDe("Direccion", sujeto: Guid.NewGuid());
        using var clienteB = _api.ClienteDe("Direccion", sujeto: Guid.NewGuid());
        var peticionA = Task.Run(async () =>
        {
            await compuerta.Task;
            return await clienteA.PostAsJsonAsync(ruta, cuerpo);
        });
        var peticionB = Task.Run(async () =>
        {
            await compuerta.Task;
            return await clienteB.PostAsJsonAsync(ruta, cuerpo);
        });
        compuerta.SetResult(true);

        var respuestas = await Task.WhenAll(peticionA, peticionB);
        var estados = respuestas.Select(r => r.StatusCode).ToList();
        var detalles = string.Join(" / ", estados);
        estados.Count(e => e == HttpStatusCode.OK).Should().Be(1, "solo una activación anticipada puede ganar: " + detalles);
        estados.Single(e => e != HttpStatusCode.OK).Should().BeOneOf(
            new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity },
            "la perdedora debe rechazarse por conflicto de concurrencia o regla del calendario: " + detalles);

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
            var periodos = await db.Calendarios.AsNoTracking().SelectMany(c => c.Periodos).ToListAsync();
            periodos.Where(p => p.Estado == EstadoDePeriodo.Actual).Should().ContainSingle()
                .Which.Codigo.Valor.Should().Be("2026-2");

            (await db.Outbox.CountAsync(o => o.Tipo == nameof(PeriodoActualCambiado))).Should().Be(antes + 1,
                "no se duplica PeriodoActualCambiado");
            var mensajes = await db.Outbox.AsNoTracking().Where(o => o.Tipo == nameof(PeriodoActualCambiado)).ToListAsync();
            var para20262 = mensajes.Count(m =>
            {
                using var doc = JsonDocument.Parse(m.Contenido);
                return doc.RootElement.GetProperty("actual").GetString() == "2026-2";
            });
            para20262.Should().Be(1, "exactamente un PeriodoActualCambiado hacia 2026-2");
        }
    }

    private static async Task<PeriodoDto> Crear(HttpClient cliente, string codigo, DateOnly inicio, DateOnly fin)
    {
        var respuesta = await cliente.PostAsJsonAsync("api/calendario/periodos", new { codigo, fechaInicio = inicio, fechaFin = fin });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<PeriodoDto>(ApiJson.Opciones))!;
    }
}
