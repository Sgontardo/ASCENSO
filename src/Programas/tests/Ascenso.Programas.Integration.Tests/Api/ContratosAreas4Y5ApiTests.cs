using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Periodos;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// Contratos Área 4 §2 (presupuesto por periodo y universidad M2M) y Área 5 §1 (configuración académica).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ContratosAreas4Y5ApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ContratosAreas4Y5ApiTests(ApiDePrueba api) => _api = api;

    private sealed class ResolutorDePrueba(Guid? id) : IResolutorDePeriodoPorCodigo
    {
        public Task<Guid?> ResolverAsync(string codigo, CancellationToken ct = default) => Task.FromResult(id);
    }

    private HttpClient ClienteConResolver(Guid? id)
    {
        var fabrica = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IResolutorDePeriodoPorCodigo>();
            servicios.AddSingleton<IResolutorDePeriodoPorCodigo>(new ResolutorDePrueba(id));
        }));
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token("Integracion", con2FA: false));
        return cliente;
    }

    [Fact]
    public async Task PresupuestoPorPeriodo_IntegracionM2M_DevuelveCifrasYAportesFiltradosEnLaRaiz()
    {
        var periodoId = Guid.NewGuid();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 3, periodoInicioId: periodoId);
        using var direccion = _api.Cliente("Direccion");
        var otroDonante = await _api.RegistrarDonanteAsync(nombre: "Donante Otro Periodo");
        (await direccion.PostAsJsonAsync($"/api/programas/{programa.Id}/aportes", new
        {
            DonanteId = otroDonante, Monto = 900m, PeriodoAcademicoId = Guid.NewGuid(),
            FechaDelAporte = DateTimeOffset.UtcNow.AddDays(-1), ReferenciaDelAcuerdo = "Acuerdo otro periodo"
        })).EnsureSuccessStatusCode();
        using var integracion = _api.Cliente("Integracion", con2FA: false);
        (await integracion.PostAsJsonAsync($"/api/programas/{programa.Id}/reservas", new
        {
            Origen = "Oferta", OrigenId = Guid.NewGuid(), PeriodoAcademicoId = periodoId,
            Monto = 1_200m, OperacionId = Guid.NewGuid()
        })).EnsureSuccessStatusCode();
        (await integracion.PostAsJsonAsync($"/api/programas/{programa.Id}/reservas", new
        {
            Origen = "Oferta", OrigenId = Guid.NewGuid(), PeriodoAcademicoId = Guid.NewGuid(),
            Monto = 700m, OperacionId = Guid.NewGuid()
        })).EnsureSuccessStatusCode();

        using var cliente = ClienteConResolver(periodoId);
        var respuesta = await cliente.GetAsync($"/api/programas/{programa.Id}/presupuesto?periodo=2026-1");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var detalle = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        var cifras = detalle.GetProperty("cifras");
        cifras.GetProperty("programaId").GetGuid().Should().Be(programa.Id);
        cifras.GetProperty("periodo").GetString().Should().Be("2026-1");
        cifras.GetProperty("moneda").GetString().Should().Be("USD");
        cifras.GetProperty("presupuestoTotal").GetDecimal().Should().Be(5_000m);
        cifras.GetProperty("ofertasEmitidas").GetDecimal().Should().Be(1_200m);
        cifras.GetProperty("liberadoPorRevocacion").GetDecimal().Should().Be(0m);
        var aportes = detalle.GetProperty("aportesPorDonante").EnumerateArray().ToList();
        aportes.Should().ContainSingle();
        aportes[0].GetProperty("neto").GetDecimal().Should().Be(5_000m);

        (await cliente.GetAsync($"/api/programas/{programa.Id}/presupuesto?periodo=2026-0"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var sinPeriodo = ClienteConResolver(null);
        (await sinPeriodo.GetAsync($"/api/programas/{programa.Id}/presupuesto?periodo=2030-1"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var lista = _api.Cliente("Integracion", con2FA: false);
        (await lista.GetAsync("/api/programas/presupuesto")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UniversidadM2M_Integracion_ObtieneDisponibleYDatosBancariosEnmascarados()
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        using var integracion = _api.Cliente("Integracion", con2FA: false);

        var respuesta = await integracion.GetAsync($"/api/programas/universidades/{universidad.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var texto = await respuesta.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(texto);
        json.RootElement.GetProperty("id").GetGuid().Should().Be(universidad.Id);
        json.RootElement.GetProperty("disponible").GetBoolean().Should().BeTrue();
        json.RootElement.GetProperty("datosBancarios").GetProperty("cuentaEnmascarada").GetString()
            .Should().Be("****1234");
        texto.Should().NotContain("01050123450000001234");
    }

    [Fact]
    public async Task ConfiguracionAcademica_ContratoExactoArea5YErrores()
    {
        var universidad = await _api.RegistrarUniversidadAsync(integracion: new
        {
            UrlDeLaApi = "https://universidad.prueba/api", Formato = 1, EscalaMinima = 0m, EscalaMaxima = 10m
        });
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 2, universidadElegible: universidad);
        using var integracion = _api.Cliente("Integracion", con2FA: false);

        var respuesta = await integracion.GetAsync(
            $"/internos/programas/{programa.Id}/universidades/{universidad.Id}/configuracion-academica");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        datos.GetProperty("coordinadorId").GetGuid().Should().Be(programa.CoordinadorId);
        datos.GetProperty("escalaMinima").GetDecimal().Should().Be(0m);
        datos.GetProperty("escalaMaxima").GetDecimal().Should().Be(10m);
        datos.GetProperty("intercambioDeDatosHabilitado").GetBoolean().Should().BeTrue();
        datos.GetProperty("convenioVigente").GetBoolean().Should().BeTrue();
        datos.GetProperty("consecuenciaPorReporteNoEntregado").GetString().Should().Be("Suspension");
        datos.GetProperty("promedioMinimoDeRenovacion").GetDecimal().Should().Be(14m);
        datos.GetProperty("excepcionAConclusionAutomatica").GetBoolean().Should().BeFalse();
        datos.GetProperty("duracionMaximaDePausaEnDias").GetInt32().Should().Be(180);
        var condicion = datos.GetProperty("condiciones").EnumerateArray().Single();
        condicion.GetProperty("nombre").GetString().Should().Be("Promedio mínimo");
        condicion.GetProperty("tipoDeDato").GetInt32().Should().Be(1);
        condicion.GetProperty("obligatoria").GetBoolean().Should().BeTrue();
        condicion.GetProperty("esPromedioMinimo").GetBoolean().Should().BeTrue();
        condicion.GetProperty("minimo").GetDecimal().Should().Be(15m);
        condicion.GetProperty("valorEsperado").ValueKind.Should().Be(JsonValueKind.Null);
        condicion.GetProperty("campoAcademico").GetString().Should().Be("Promedio");
        condicion.GetProperty("consecuencia").GetString().Should().Be("Suspension");

        (await integracion.GetAsync($"/internos/programas/{Guid.NewGuid()}/universidades/{universidad.Id}/configuracion-academica"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        var otra = await _api.RegistrarUniversidadAsync();
        (await integracion.GetAsync($"/internos/programas/{programa.Id}/universidades/{otra.Id}/configuracion-academica"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var direccion = _api.Cliente("Direccion");
        (await direccion.GetAsync($"/internos/programas/{programa.Id}/universidades/{universidad.Id}/configuracion-academica"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var anonimo = _api.CreateClient();
        (await anonimo.GetAsync($"/internos/programas/{programa.Id}/universidades/{universidad.Id}/configuracion-academica"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
