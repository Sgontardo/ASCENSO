using System.Net;
using System.Net.Http.Json;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Base;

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
        (await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().EventosRecibidos
            .CountAsync(e => e.EventoId == sobre.eventoId)).Should().Be(1);
    }

    [Fact]
    public async Task Migracion_Aplicada_EliminaLasTablasByteaYActualizaPromedioProyectado()
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>();

        var tablasBytea = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*)::int AS \"Value\" FROM information_schema.tables " +
            "WHERE table_schema = 'reporteria' AND table_name IN " +
            "('archivo_de_reporte_institucional', 'pdf_de_reporte_de_impacto', 'paquete_de_auditoria')").SingleAsync();
        var columnasPromedio = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*)::int AS \"Value\" FROM information_schema.columns " +
            "WHERE table_schema = 'reporteria' AND table_name = 'promedio_proyectado' " +
            "AND column_name IN ('promedio', 'promedio_original', 'escala_maxima') " +
            "AND data_type = 'numeric' AND numeric_precision = 8 AND numeric_scale = 4").SingleAsync();

        tablasBytea.Should().Be(0);
        columnasPromedio.Should().Be(3);
    }
}
