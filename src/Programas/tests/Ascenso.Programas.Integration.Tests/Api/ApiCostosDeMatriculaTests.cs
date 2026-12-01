using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-31 tarea 5.2: costos de matrícula de extremo a extremo (CA-31.1, CA-31.2, CA-31.4, FA-1, FA-2, RN-12).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiCostosDeMatriculaTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiCostosDeMatriculaTests(ApiDePrueba api) => _api = api;

    private static string Ruta(Guid universidad) => $"/api/programas/universidades/{universidad}/costos";
    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private Task<HttpResponseMessage> RegistrarAsync(Guid universidad, Guid periodo, params (Guid Carrera, decimal Monto)[] costos)
        => _api.Cliente("Direccion").PostAsJsonAsync(Ruta(universidad),
            new { PeriodoAcademicoId = periodo, Costos = costos.Select(c => new { CarreraId = c.Carrera, c.Monto }) });

    private Task<HttpResponseMessage> CorregirAsync(Guid universidad, Guid carrera, Guid periodo, decimal monto, string justificacion, string rol = "Direccion")
        => _api.Cliente(rol).PutAsJsonAsync($"{Ruta(universidad)}/{carrera}/{periodo}", new { Monto = monto, Justificacion = justificacion });

    [Fact]
    public async Task CA311_CA312_FA1_RegistrarCorregirYConsultarElHistorial()
    {
        var u = await _api.RegistrarUniversidadAsync();
        var derecho = u.Carreras["Derecho"];
        var periodo2027 = Guid.NewGuid();

        (await RegistrarAsync(u.Id, periodo2027, (derecho, 1_350m), (u.Carreras["Ingeniería Informática"], 1_350m)))
            .StatusCode.Should().Be(HttpStatusCode.Created);
        (await CorregirAsync(u.Id, derecho, periodo2027, 1_400m, "Error de transcripción")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var historial = await Json(await _api.Cliente("Coordinador").GetAsync(Ruta(u.Id)));
        var costos = historial.EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == derecho).GetProperty("costos");
        costos.GetArrayLength().Should().Be(2);
        var nuevo = costos.EnumerateArray().Single(c => c.GetProperty("periodoAcademicoId").GetGuid() == periodo2027);
        nuevo.GetProperty("monto").GetDecimal().Should().Be(1_400m);
        nuevo.GetProperty("correcciones")[0].GetProperty("montoAnterior").GetDecimal().Should().Be(1_350m);
    }

    [Fact]
    public async Task FA2_CostoCero_400SenalandoLaCarrera_YNoGuardaNinguno()
    {
        var u = await _api.RegistrarUniversidadAsync();
        var derecho = u.Carreras["Derecho"];
        var periodo = Guid.NewGuid();

        var r = await RegistrarAsync(u.Id, periodo, (u.Carreras["Ingeniería Informática"], 1_350m), (derecho, 0m));

        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problema = await Json(r);
        problema.GetProperty("title").GetString().Should().Be("Costo.MontoInvalido");
        problema.GetProperty("carreras")[0].GetString().Should().Be(derecho.ToString());
        var historial = await Json(await _api.Cliente("Direccion").GetAsync(Ruta(u.Id)));
        historial.EnumerateArray().SelectMany(c => c.GetProperty("costos").EnumerateArray())
            .Should().NotContain(c => c.GetProperty("periodoAcademicoId").GetGuid() == periodo);
    }

    [Fact]
    public async Task PeriodoYaRegistrado_422_UniversidadInexistente_404()
    {
        var u = await _api.RegistrarUniversidadAsync();
        var periodo = Guid.NewGuid();
        await RegistrarAsync(u.Id, periodo, (u.Carreras["Derecho"], 1_350m));

        var repetido = await RegistrarAsync(u.Id, periodo, (u.Carreras["Derecho"], 1_500m));
        repetido.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(repetido)).GetProperty("title").GetString().Should().Be("Costo.YaRegistrado");
        (await RegistrarAsync(Guid.NewGuid(), periodo, (u.Carreras["Derecho"], 1m))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.Cliente("Direccion").GetAsync(Ruta(Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CA314_CostoUsadoEnCalculos_409_YNoCambia()
    {
        var u = await _api.RegistrarUniversidadAsync();
        var derecho = u.Carreras["Derecho"];
        var periodo = Guid.NewGuid();
        await RegistrarAsync(u.Id, periodo, (derecho, 1_350m));
        using (var scope = _api.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
            db.UsosDeCostos.Add(new UsoDeCosto
            {
                Id = Guid.NewGuid(), UniversidadId = u.Id, CarreraId = derecho, PeriodoAcademicoId = periodo,
                Origen = "Oferta", OrigenId = Guid.NewGuid(), RegistradoEn = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var r = await CorregirAsync(u.Id, derecho, periodo, 1_400m, "Error de transcripción");

        r.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Costo.YaUsadoEnCalculos");
        using var lectura = _api.Services.CreateScope();
        var monto = await lectura.ServiceProvider.GetRequiredService<BecasDbContext>().Universidades.AsNoTracking()
            .Where(x => x.Id == u.Id).SelectMany(x => x.Costos)
            .Where(c => c.CarreraId == derecho && c.PeriodoAcademicoId == periodo).Select(c => c.Monto).SingleAsync();
        monto.Valor.Should().Be(1_350m);
    }

    [Fact]
    public async Task Corregir_SinJustificacion_400_CostoInexistente_404_SinCambios_422()
    {
        var u = await _api.RegistrarUniversidadAsync();
        var derecho = u.Carreras["Derecho"];
        var periodo = Guid.NewGuid();
        await RegistrarAsync(u.Id, periodo, (derecho, 1_350m));

        (await CorregirAsync(u.Id, derecho, periodo, 1_400m, "")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CorregirAsync(u.Id, derecho, Guid.NewGuid(), 1_400m, "Error de transcripción")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var sinCambios = await CorregirAsync(u.Id, derecho, periodo, 1_350m, "Error de transcripción");
        sinCambios.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(sinCambios)).GetProperty("title").GetString().Should().Be("Costo.SinCambios");
    }

    [Fact]
    public async Task RN12_ElCoordinadorNoRegistraNiCorrige_403()
    {
        var u = await _api.RegistrarUniversidadAsync();

        (await _api.Cliente("Coordinador").PostAsJsonAsync(Ruta(u.Id), new { PeriodoAcademicoId = Guid.NewGuid(), Costos = new[] { new { CarreraId = u.Carreras["Derecho"], Monto = 1m } } }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await CorregirAsync(u.Id, u.Carreras["Derecho"], Guid.NewGuid(), 1m, "Error de transcripción", "Coordinador"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Outbox_PublicaRegistroYCorreccion()
    {
        var u = await _api.RegistrarUniversidadAsync();
        var periodo = Guid.NewGuid();
        await RegistrarAsync(u.Id, periodo, (u.Carreras["Derecho"], 1_350m));
        await CorregirAsync(u.Id, u.Carreras["Derecho"], periodo, 1_400m, "Error de transcripción");

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var tipos = await db.Set<MensajeDeOutbox>().AsNoTracking().Select(m => m.Tipo).ToListAsync();
        tipos.Should().Contain(["CostoDeMatriculaRegistrado", "CostoDeMatriculaCorregido"]);
    }
}
