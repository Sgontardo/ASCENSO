using Ascenso.Programas.Integration.Tests.Apoyo;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// HU-29 tarea 5.1: donantes y aportes de extremo a extremo (CA-29.1 a CA-29.6, FA-4, FA-5, FA-6, RN-12).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiDonantesYAportesTests : IClassFixture<ApiDePrueba>
{
    private const string Finanzas = "AdministradorFinanciero";
    private readonly ApiDePrueba _api;

    public ApiDonantesYAportesTests(ApiDePrueba api) => _api = api;

    private static object Donante(string identificacion, string nombre = "Empresas Polar") => new
    {
        Nombre = nombre,
        Tipo = 1,
        Identificacion = identificacion,
        Contacto = new { Persona = "Ana Pérez", Correo = "ana@empresa.com", Telefono = "0212-5551234" }
    };

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private async Task<Guid> ProgramaAsync(Guid donanteId, decimal monto = 50_000m)
    {
        var r = await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Beca Aportes " + Guid.NewGuid().ToString()[..8],
            Descripcion = "Programa de prueba",
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 10,
            DuracionPeriodos = 4,
            PermiteAcumulacion = false,
            ExigeCompromiso = false,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = donanteId, Monto = monto } }
        });
        r.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await Json(r)).GetProperty("id").GetGuid();
    }

    private static object Aporte(Guid donanteId, decimal monto, Guid? periodo = null) => new
    {
        DonanteId = donanteId,
        PeriodoAcademicoId = periodo ?? Guid.NewGuid(),
        Monto = monto,
        FechaDelAporte = DateTimeOffset.UtcNow.AddDays(-1),
        ReferenciaDelAcuerdo = "Acuerdo 2026-15"
    };

    private static async Task<Guid> AporteInicialAsync(HttpClient cliente, Guid programaId)
    {
        var aportes = await Json(await cliente.GetAsync($"/api/programas/aportes?programaId={programaId}"));
        return aportes.EnumerateArray().First().GetProperty("aporteId").GetGuid();
    }

    // ── Donantes ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Alta_DonanteValido_201ConUbicacionYDetalle()
    {
        var identificacion = ApiDePrueba.IdentificacionNueva();

        var r = await _api.Cliente(Finanzas).PostAsJsonAsync("/api/programas/donantes", Donante(identificacion));

        r.StatusCode.Should().Be(HttpStatusCode.Created);
        r.Headers.Location.Should().NotBeNull();
        var detalle = await Json(r);
        detalle.GetProperty("estado").GetInt32().Should().Be(1);
        detalle.GetProperty("identificacion").GetString().Should().Be($"{identificacion[0]}-{identificacion[1..9]}-{identificacion[9]}");
    }

    [Fact]
    public async Task CA291_IdentificacionDuplicada_409ConElDonanteExistente()
    {
        var identificacion = ApiDePrueba.IdentificacionNueva();
        var existente = await _api.RegistrarDonanteAsync(identificacion);

        var r = await _api.Cliente(Finanzas).PostAsJsonAsync("/api/programas/donantes",
            Donante(identificacion.ToLowerInvariant().Insert(1, "-"), "Otro nombre"));

        r.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var problema = await Json(r);
        problema.GetProperty("title").GetString().Should().Be("Donante.IdentificacionDuplicada");
        problema.GetProperty("donanteExistenteId").GetGuid().Should().Be(existente);
    }

    [Fact]
    public async Task Alta_IdentificacionConFormatoInvalido_400()
    {
        var r = await _api.Cliente(Finanzas).PostAsJsonAsync("/api/programas/donantes", Donante("ABC-1"));

        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BuscarYDetalle_LaBusquedaEnmascaraYElDetalleNo()
    {
        var nombre = "Fundación " + Guid.NewGuid().ToString()[..8];
        var id = await _api.RegistrarDonanteAsync(nombre: nombre);
        var cliente = _api.Cliente(Finanzas);

        var busqueda = await Json(await cliente.GetAsync($"/api/programas/donantes?buscar={Uri.EscapeDataString(nombre)}"));
        var resumen = busqueda.EnumerateArray().Should().ContainSingle().Subject;
        resumen.GetProperty("id").GetGuid().Should().Be(id);
        resumen.GetProperty("identificacionEnmascarada").GetString().Should().Contain("*****");

        var detalle = await cliente.GetAsync($"/api/programas/donantes/{id}");
        detalle.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(detalle)).GetProperty("identificacion").GetString().Should().NotContain("*");

        (await cliente.GetAsync($"/api/programas/donantes/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FA6_ActualizarContacto_204YElDetalleLoRefleja()
    {
        var id = await _api.RegistrarDonanteAsync();
        var cliente = _api.Cliente(Finanzas);

        var r = await cliente.PutAsJsonAsync($"/api/programas/donantes/{id}/contacto",
            new { Persona = "Luis Gómez", Correo = "compras@empresa.com", Telefono = "0212-5559876" });

        r.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var detalle = await Json(await cliente.GetAsync($"/api/programas/donantes/{id}"));
        detalle.GetProperty("contacto").GetProperty("correo").GetString().Should().Be("compras@empresa.com");
    }

    [Fact]
    public async Task FA5_DonanteDesactivado_NoAdmiteAportesNuevos()
    {
        var donante = await _api.RegistrarDonanteAsync();
        var programa = await ProgramaAsync(donante);
        var cliente = _api.Cliente(Finanzas);

        (await cliente.PostAsync($"/api/programas/donantes/{donante}/desactivacion", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var r = await cliente.PostAsJsonAsync($"/api/programas/{programa}/aportes", Aporte(donante, 1_000m));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Donante.Inactivo");
    }

    [Fact]
    public async Task HU26_ProgramaConDonanteNoRegistrado_422()
    {
        var r = await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Beca Sin Donante " + Guid.NewGuid().ToString()[..8],
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 10,
            DuracionPeriodos = 4,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = Guid.NewGuid(), Monto = 1_000m } }
        });

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Programa.DonanteNoRegistrado");
    }

    // ── Aportes y ajustes ─────────────────────────────────────────────────────

    [Fact]
    public async Task CA292_RegistrarAporte_201YElPresupuestoSube()
    {
        var donante = await _api.RegistrarDonanteAsync();
        var programa = await ProgramaAsync(donante);

        var r = await _api.Cliente(Finanzas).PostAsJsonAsync($"/api/programas/{programa}/aportes", Aporte(donante, 10_000m));

        r.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Json(r)).GetProperty("presupuestoTotal").GetDecimal().Should().Be(60_000m);
    }

    [Fact]
    public async Task FA3_AporteConMontoCero_400()
    {
        var donante = await _api.RegistrarDonanteAsync();
        var programa = await ProgramaAsync(donante);

        var r = await _api.Cliente(Finanzas).PostAsJsonAsync($"/api/programas/{programa}/aportes", Aporte(donante, 0m));

        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FA4_Ajuste_201YCA293_LaConsultaMuestraAjusteYNeto()
    {
        var donante = await _api.RegistrarDonanteAsync();
        var programa = await ProgramaAsync(donante);
        var cliente = _api.Cliente(Finanzas);
        var aporte = await AporteInicialAsync(cliente, programa);

        var r = await cliente.PostAsJsonAsync($"/api/programas/{programa}/aportes/{aporte}/ajustes",
            new { Monto = -2_000m, Justificacion = "Error de transcripción" });

        r.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Json(r)).GetProperty("presupuestoTotal").GetDecimal().Should().Be(48_000m);

        foreach (var filtro in new[] { $"programaId={programa}", $"donanteId={donante}" })
        {
            var consultado = (await Json(await cliente.GetAsync($"/api/programas/aportes?{filtro}"))).EnumerateArray().Single();
            consultado.GetProperty("monto").GetDecimal().Should().Be(50_000m);
            consultado.GetProperty("neto").GetDecimal().Should().Be(48_000m);
            consultado.GetProperty("ajustes").EnumerateArray().Single().GetProperty("monto").GetDecimal().Should().Be(-2_000m);
        }
    }

    [Fact]
    public async Task CA293_AportesPorPeriodo()
    {
        var donante = await _api.RegistrarDonanteAsync();
        var programa = await ProgramaAsync(donante);
        var periodo = Guid.NewGuid();
        var cliente = _api.Cliente(Finanzas);
        await cliente.PostAsJsonAsync($"/api/programas/{programa}/aportes", Aporte(donante, 7_000m, periodo));

        var porPeriodo = await Json(await cliente.GetAsync($"/api/programas/aportes?periodoId={periodo}"));

        porPeriodo.EnumerateArray().Should().ContainSingle().Which.GetProperty("monto").GetDecimal().Should().Be(7_000m);
    }

    [Fact]
    public async Task CA293_ConsultaSinCriterio_400()
    {
        (await _api.Cliente(Finanzas).GetAsync("/api/programas/aportes")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CA295_AjusteMayorQueElDisponible_422()
    {
        var donante = await _api.RegistrarDonanteAsync();
        var programa = await ProgramaAsync(donante, 5_000m);
        var cliente = _api.Cliente(Finanzas);
        var aporte = await AporteInicialAsync(cliente, programa);

        var r = await cliente.PostAsJsonAsync($"/api/programas/{programa}/aportes/{aporte}/ajustes",
            new { Monto = -8_000m, Justificacion = "Retiro del donante" });

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Programa.DisponibleInsuficiente");
    }

    // ── Autorización (CA-29.6, RN-12) ─────────────────────────────────────────

    [Fact]
    public async Task CA296_Coordinador_403EnDonantesYAportes()
    {
        var coordinador = _api.Cliente("Coordinador");

        (await coordinador.PostAsJsonAsync("/api/programas/donantes", Donante(ApiDePrueba.IdentificacionNueva())))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await coordinador.PostAsJsonAsync($"/api/programas/{Guid.NewGuid()}/aportes", Aporte(Guid.NewGuid(), 1m)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await coordinador.GetAsync($"/api/programas/aportes?programaId={Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RN12_FinanzasSin2FA_403()
    {
        var sin2FA = _api.Cliente(Finanzas, con2FA: false);

        (await sin2FA.PostAsJsonAsync("/api/programas/donantes", Donante(ApiDePrueba.IdentificacionNueva())))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Direccion_Con2FA_PuedeRegistrarDonantes()
    {
        (await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas/donantes", Donante(ApiDePrueba.IdentificacionNueva())))
            .StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // ── CA-29.4: sin rutas para modificar o borrar aportes ────────────────────

    [Fact]
    public async Task CA294_OpenApi_SinPutPatchNiDeleteDeAportesOAjustes()
    {
        var documento = await Json(await _api.CreateClient().GetAsync("/swagger/v1/swagger.json"));

        var rutas = documento.GetProperty("paths").EnumerateObject()
            .Where(p => p.Name.Contains("aportes", StringComparison.OrdinalIgnoreCase)
                        || p.Name.Contains("ajustes", StringComparison.OrdinalIgnoreCase))
            .ToList();

        rutas.Should().NotBeEmpty();
        foreach (var ruta in rutas)
        {
            var metodos = ruta.Value.EnumerateObject().Select(m => m.Name).ToList();
            metodos.Should().NotContain(["put", "patch", "delete"], $"la ruta {ruta.Name} no puede modificar ni borrar");
        }
    }
}
