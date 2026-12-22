using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Reporteria.Application.Consentimientos;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Ascenso.Reporteria.Integration.Tests.Bitacora;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Consentimientos;

/// <summary>HU-67 de punta a punta: la beca llega por eventos, el becario decide y todo queda en la bitácora.</summary>
public sealed class ConsentimientoDePresentacionTests : IClassFixture<ApiDePrueba>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly ApiDePrueba _api;

    public ConsentimientoDePresentacionTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_67_1_SinDecisionElBecarioVeQueNoConsienteYLosDonantesDeSuPrograma()
    {
        var (beca, _, usuario, programa) = await BecaHabilitada();
        var donante = Guid.NewGuid();
        await Publicar("DonanteRegistrado", "Ascenso.Programas", new { donanteId = donante, nombre = "Fundación Amiga" });
        await Publicar("AporteRegistrado", "Ascenso.Programas", new
        {
            programaId = programa, aporteId = Guid.NewGuid(), donanteId = donante, periodoAcademicoId = Guid.NewGuid(), monto = 1000m,
            presupuestoTotal = 1000m
        });
        await Procesar();

        var privacidad = await _api.ClienteDe("Becario", usuario)
            .GetFromJsonAsync<PrivacidadDeLaBecaDto>($"api/reporteria/becas/{beca}/consentimiento", Web);

        privacidad!.Estado.Should().Be("SinDecision");
        privacidad.DatosAutorizados.Should().BeEmpty();
        privacidad.Donantes.Should().ContainSingle().Which.Nombre.Should().Be("Fundación Amiga");
        privacidad.DatosQueNuncaSeComparten.Should().Contain("Ingreso familiar");
    }

    [Fact]
    public async Task CA_67_2_OtorgarRetirarYVolverAOtorgarQuedanEnLaBitacoraYAvisanAComunicaciones()
    {
        var (beca, becario, usuario, _) = await BecaHabilitada();
        var cliente = _api.ClienteDe("Becario", usuario);

        var otorgado = await Enviar(cliente, $"api/reporteria/becas/{beca}/consentimiento/otorgamiento",
            new { datos = new[] { "Nombre", "Carrera", "Testimonio" }, testimonio = "Gracias a la beca estudio ingeniería." });
        otorgado.Estado.Should().Be("Otorgado");
        otorgado.DatosAutorizados.Should().Equal("Nombre", "Carrera", "Testimonio");
        (await Enviar(cliente, $"api/reporteria/becas/{beca}/consentimiento/retiro", null)).Estado.Should().Be("Retirado");
        var final = await Enviar(cliente, $"api/reporteria/becas/{beca}/consentimiento/otorgamiento", new { datos = new[] { "Universidad" } });

        final.Historial.Select(h => h.Estado).Should().Equal("Otorgado", "Retirado", "Otorgado");
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>();
        var registros = await db.RegistrosDeBitacora.AsNoTracking()
            .Where(r => r.EntidadId == beca.ToString() && r.Accion.StartsWith("Consentimiento")).OrderBy(r => r.Secuencia).ToListAsync();
        registros.Select(r => r.Accion).Should().Equal("ConsentimientoOtorgado", "ConsentimientoRetirado", "ConsentimientoOtorgado");
        registros[0].ActorUsuarioId.Should().Be(usuario);
        var avisos = await db.Outbox.AsNoTracking().Where(m => m.Tipo == "ConsentimientoOtorgado").Select(m => m.Contenido).ToListAsync();
        avisos.Where(a => a.Contains(becario.ToString())).Should().HaveCount(2);
    }

    [Fact]
    public async Task CA_67_4_UnDatoSensibleSeRechazaConUnMensajeClaro()
    {
        var (beca, _, usuario, _) = await BecaHabilitada();

        var respuesta = await _api.ClienteDe("Becario", usuario).PostAsJsonAsync(
            $"api/reporteria/becas/{beca}/consentimiento/otorgamiento", new { datos = new[] { "Nombre", "IngresoFamiliar" } });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("nunca se comparte");
    }

    [Fact]
    public async Task NadieMasQueElBecarioPuedeVerODecidir()
    {
        var (beca, _, _, _) = await BecaHabilitada();

        foreach (var cliente in new[] { _api.ClienteDe("Coordinador", Guid.NewGuid()), _api.ClienteDe("Becario", Guid.NewGuid()) })
        {
            (await cliente.GetAsync($"api/reporteria/becas/{beca}/consentimiento")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await cliente.PostAsJsonAsync($"api/reporteria/becas/{beca}/consentimiento/otorgamiento", new { datos = new[] { "Nombre" } }))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task ConLaBecaRevocadaNoSePuedeOtorgar()
    {
        var (beca, _, usuario, _) = await BecaHabilitada();
        await Publicar("BecaRevocada", "Ascenso.Programas", new { becaId = beca, motivo = "prueba" });
        await Procesar();

        var respuesta = await _api.ClienteDe("Becario", usuario).PostAsJsonAsync(
            $"api/reporteria/becas/{beca}/consentimiento/otorgamiento", new { datos = new[] { "Nombre" } });

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task MisBecasListaLaPrivacidadDeCadaBecaDelBecario()
    {
        var (beca, _, usuario, _) = await BecaHabilitada();

        var lista = await _api.ClienteDe("Becario", usuario)
            .GetFromJsonAsync<List<PrivacidadDeLaBecaDto>>("api/reporteria/mis-becas/privacidad", Web);

        lista!.Should().ContainSingle().Which.BecaId.Should().Be(beca);
    }

    // ── Apoyo ─────────────────────────────────────────────────────────────────────────────────────────────────

    private async Task<(Guid Beca, Guid Becario, Guid Usuario, Guid Programa)> BecaHabilitada()
    {
        var (beca, becario, usuario, programa) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await Publicar("OfertaAceptada", "Ascenso.Programas", new
        {
            ofertaId = Guid.NewGuid(), programaId = programa, becaId = beca, becarioId = becario, postulanteId = Guid.NewGuid()
        });
        await Publicar("BecarioHabilitado", "Ascenso.Programas", new { becarioId = becario, usuarioId = usuario, becaId = beca });
        await Procesar();
        return (beca, becario, usuario, programa);
    }

    private static async Task<PrivacidadDeLaBecaDto> Enviar(HttpClient cliente, string ruta, object? cuerpo)
    {
        var respuesta = await cliente.PostAsJsonAsync(ruta, cuerpo ?? new { });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<PrivacidadDeLaBecaDto>(Web))!;
    }

    private async Task Publicar(string tipo, string origen, object contenido)
    {
        var sobre = new SobreDePrueba(Guid.NewGuid(), tipo, origen, DateTimeOffset.UtcNow, "prueba", contenido);
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre);
        respuesta.IsSuccessStatusCode.Should().BeTrue(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task Procesar()
    {
        while (await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes() > 0) { }
    }
}
