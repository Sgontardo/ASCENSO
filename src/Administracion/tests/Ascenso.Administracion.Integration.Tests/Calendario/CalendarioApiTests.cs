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
/// HU-78 de punta a punta: API → MediatR → agregado → EF Core → PostgreSQL, con bitácora y outbox en la misma
/// transacción. Un solo calendario por base, así que las pruebas corren en orden dentro de un mismo escenario.
/// </summary>
public sealed class CalendarioApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public CalendarioApiTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Escenario_CompletoDelCalendario()
    {
        var direccion = _api.ClienteDe("Direccion");
        var anonimo = _api.CreateClient();

        // Sin periodo actual todavía.
        (await anonimo.GetAsync("api/calendario/periodo-actual")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Solo quien tiene el permiso GestionarCalendario (Dirección) y 2FA puede crear; el intento del Coordinador
        // queda en la bitácora como AccesoDenegado (HU-77).
        (await anonimo.PostAsJsonAsync("api/calendario/periodos", Periodo("2026-1", "2026-02-01", "2026-07-31")))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _api.ClienteDe("Direccion", conSegundoFactor: false)
                .PostAsJsonAsync("api/calendario/periodos", Periodo("2026-1", "2026-02-01", "2026-07-31")))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized, "sin segundo factor se lleva a la verificación (HU-74)");
        (await _api.ClienteDe("Coordinador")
                .PostAsJsonAsync("api/calendario/periodos", Periodo("2026-1", "2026-02-01", "2026-07-31")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Primer periodo ya iniciado → Actual (D-A7-05). Fechas relativas a hoy para que la prueba no envejezca.
        var hoy = DateOnly.FromDateTime(DateTime.UtcNow);
        var actual = await Crear(direccion, "2026-1", hoy.AddDays(-30), hoy.AddDays(60));
        actual.Estado.Should().Be(EstadoDePeriodo.Actual);

        var siguiente = await Crear(direccion, "2026-2", hoy.AddDays(70), hoy.AddDays(200));
        siguiente.Estado.Should().Be(EstadoDePeriodo.Futuro);

        // CA-78.2: solapamiento → 422 y no se guarda.
        var solapado = await direccion.PostAsJsonAsync("api/calendario/periodos",
            new PeriodoSolicitudDePrueba("2027-1", hoy.AddDays(150), hoy.AddDays(300)));
        solapado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Servicio abierto: periodo actual, por código y por id, sin token.
        (await anonimo.GetFromJsonAsync<PeriodoDto>("api/calendario/periodo-actual", ApiJson.Opciones))!.Codigo.Should().Be("2026-1");
        (await anonimo.GetFromJsonAsync<PeriodoDto>("api/calendario/periodos/por-codigo/2026-2", ApiJson.Opciones))!.Id.Should().Be(siguiente.Id);
        (await anonimo.GetFromJsonAsync<PeriodoDto>($"api/calendario/periodos/{siguiente.Id}", ApiJson.Opciones))!.Codigo.Should().Be("2026-2");
        (await anonimo.GetFromJsonAsync<List<PeriodoDto>>("api/calendario/periodos", ApiJson.Opciones))!.Should().HaveCount(2);

        // FA-3: extender el fin del actual.
        var editado = await direccion.PutAsJsonAsync("api/calendario/periodos/2026-1",
            new { fechaInicio = actual.FechaInicio, fechaFin = hoy.AddDays(65) });
        editado.StatusCode.Should().Be(HttpStatusCode.OK);

        // FA-2: sin confirmación no se adelanta; con justificación y confirmación sí.
        (await direccion.PostAsJsonAsync("api/calendario/periodos/2026-2/activacion-anticipada",
            new { justificacion = "inicio adelantado por la universidad", confirmado = false }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var adelantado = await direccion.PostAsJsonAsync("api/calendario/periodos/2026-2/activacion-anticipada",
            new { justificacion = "inicio adelantado por la universidad", confirmado = true });
        adelantado.StatusCode.Should().Be(HttpStatusCode.OK);

        (await anonimo.GetFromJsonAsync<PeriodoDto>("api/calendario/periodo-actual", ApiJson.Opciones))!.Codigo.Should().Be("2026-2");
        (await anonimo.GetFromJsonAsync<PeriodoDto>("api/calendario/periodos/por-codigo/2026-1", ApiJson.Opciones))!.Estado
            .Should().Be(EstadoDePeriodo.Anterior);

        // Un Anterior no se edita.
        (await direccion.PutAsJsonAsync("api/calendario/periodos/2026-1",
            new { fechaInicio = actual.FechaInicio, fechaFin = hoy.AddDays(66) }))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Cada decisión dejó su fila de bitácora y su mensaje de outbox en la misma transacción.
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var eventos = await db.Bitacora.OrderBy(b => b.Id).Select(b => b.Evento).ToListAsync();
        eventos.Should().Equal(
            "AccesoDenegado", nameof(PeriodoAcademicoCreado), nameof(PeriodoActualCambiado), nameof(PeriodoAcademicoCreado),
            nameof(PeriodoAcademicoModificado), nameof(PeriodoActualCambiado));
        var outbox = await db.Outbox.AsNoTracking().ToListAsync();
        var eventosDeDominio = outbox.Where(o => o.Tipo != "RegistroDeBitacora").ToList();
        eventosDeDominio.Select(o => o.Tipo).Should().BeEquivalentTo(eventos);
        var registrosDeBitacora = outbox.Where(o => o.Tipo == "RegistroDeBitacora").ToList();
        registrosDeBitacora.Should().HaveCount(eventos.Count, "cada evento de dominio publica su RegistroDeBitacora (§10.1)");
        foreach (var evento in eventosDeDominio)
            registrosDeBitacora.Should().ContainSingle(m =>
                JsonDocument.Parse(m.Contenido, default).RootElement.GetProperty("eventoId").GetGuid() == evento.Id);
        (await db.Bitacora.Where(b => b.Evento == nameof(PeriodoActualCambiado)).Select(b => b.ActorRol).ToListAsync())
            .Should().Contain("Direccion");
    }

    private static PeriodoSolicitudDePrueba Periodo(string codigo, string inicio, string fin) =>
        new(codigo, DateOnly.Parse(inicio), DateOnly.Parse(fin));

    private static async Task<PeriodoDto> Crear(HttpClient cliente, string codigo, DateOnly inicio, DateOnly fin)
    {
        var respuesta = await cliente.PostAsJsonAsync("api/calendario/periodos", new PeriodoSolicitudDePrueba(codigo, inicio, fin));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<PeriodoDto>(ApiJson.Opciones))!;
    }

    private sealed record PeriodoSolicitudDePrueba(string Codigo, DateOnly FechaInicio, DateOnly FechaFin);
}
