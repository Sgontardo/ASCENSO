using Ascenso.Programas.Integration.Tests.Apoyo;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Api.Controllers;
using Ascenso.Programas.Application.Programas.Registrar;
using Ascenso.Programas.Domain.Programas;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Ascenso.Programas.Integration.Tests.Api;

[Collection(ColeccionPostgreSql.Nombre)]
public class ApiProgramasControllerTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _factory;

    public ApiProgramasControllerTests(ApiDePrueba factory)
    {
        _factory = factory;
    }

    private HttpClient CrearCliente(string rol = "Direccion", bool tiene2Fa = true)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", rol);
        client.DefaultRequestHeaders.Add("X-Test-2FA", tiene2Fa ? "true" : "false");
        return client;
    }

    // ── 3.3.8 Test de API: flujo completo CA-26.1 de extremo a extremo ─────────

    [Fact]
    public async Task Post_CA2601_RegistroValido_Retorna201ConPresupuesto50000()
    {
        var client = CrearCliente("Direccion", tiene2Fa: true);

        var payload = new
        {
            Nombre = "Beca Excelencia Nacional " + Guid.NewGuid().ToString()[..8],
            Descripcion = "Programa con cobertura parcial al 50%",
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new
            {
                Tipo = 2, // Parcial
                Porcentaje = 50
            },
            Cupo = 10,
            DuracionPeriodos = 4,
            PermiteAcumulacion = false,
            ExigeCompromiso = true,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[]
            {
                new { DonanteId = await _factory.RegistrarDonanteAsync(), Monto = 30000m },
                new { DonanteId = await _factory.RegistrarDonanteAsync(), Monto = 20000m }
            }
        };

        var response = await client.PostAsJsonAsync("/api/programas", payload);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();

        var content = await response.Content.ReadFromJsonAsync<ProgramaRegistradoDto>();
        content.Should().NotBeNull();
        content!.PresupuestoTotal.Should().Be(50000m);
        content.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        content.Cupo.Should().Be(10);
        content.DuracionPeriodos.Should().Be(4);
        content.Aportes.Should().HaveCount(2);
    }

    // ── 3.3.6 Test de API: rechaza presupuestoTotal enviado por el cliente ─────

    [Fact]
    public async Task Post_CA2604_PresupuestoTotalEnviadoPorCliente_Retorna400BadRequest()
    {
        var client = CrearCliente("Direccion", tiene2Fa: true);

        // Payload con presupuestoTotal explícito (violación de RD-09)
        var json = """
        {
            "nombre": "Beca Invalida Presupuesto",
            "periodoInicioId": "d3b07384-d113-4e67-8e6f-a189f7831d04",
            "presupuestoTotal": 60000,
            "cobertura": { "tipo": 1 },
            "cupo": 10,
            "duracionPeriodos": 4,
            "coordinadorId": "d3b07384-d113-4e67-8e6f-a189f7831d05",
            "aportes": [
                { "donanteId": "d3b07384-d113-4e67-8e6f-a189f7831d06", "monto": 30000 }
            ]
        }
        """;

        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/programas", content);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var responseString = await response.Content.ReadAsStringAsync();
        responseString.Should().Contain("presupuestoTotal");
    }

    // ── 3.3.7 Test de API: Coordinador intenta registrar → 403 ─────────────────

    [Fact]
    public async Task Post_CA2606_CoordinadorIntentaRegistrar_Retorna403Forbidden()
    {
        // Usuario con rol Coordinador en vez de Dirección
        var client = CrearCliente("Coordinador", tiene2Fa: true);

        var payload = new
        {
            Nombre = "Beca Denegada",
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 5,
            DuracionPeriodos = 2,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = Guid.NewGuid(), Monto = 5000m } }
        };

        var response = await client.PostAsJsonAsync("/api/programas", payload);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Post_RN12_DireccionSin2FA_Retorna403Forbidden()
    {
        // Usuario Dirección pero sin 2FA
        var client = CrearCliente("Direccion", tiene2Fa: false);

        var payload = new
        {
            Nombre = "Beca Sin 2FA",
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 5,
            DuracionPeriodos = 2,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = Guid.NewGuid(), Monto = 5000m } }
        };

        var response = await client.PostAsJsonAsync("/api/programas", payload);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Modificar y Cambiar Coordinador vía API ───────────────────────────────

    [Fact]
    public async Task Put_ModificarPrograma_Retorna204NoContent()
    {
        var client = CrearCliente("Direccion", tiene2Fa: true);

        // 1. Crear un programa inicial
        var postPayload = new
        {
            Nombre = "Beca Modificable " + Guid.NewGuid().ToString()[..8],
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 10,
            DuracionPeriodos = 4,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = await _factory.RegistrarDonanteAsync(), Monto = 20000m } }
        };

        var postRes = await client.PostAsJsonAsync("/api/programas", postPayload);
        postRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var creado = await postRes.Content.ReadFromJsonAsync<ProgramaRegistradoDto>();

        // 2. Modificarlo
        var putPayload = new ModificarProgramaRequest(
            Nombre: "Beca Ya Modificada " + Guid.NewGuid().ToString()[..8],
            Descripcion: "Nueva descripción vía API",
            Cobertura: new CoberturaDto(TipoCobertura.Parcial, Porcentaje: 80),
            Cupo: 15,
            DuracionPeriodos: 6,
            PermiteAcumulacion: true,
            ExigeCompromiso: false,
            Justificacion: "Actualización de cupos");

        var putRes = await client.PutAsJsonAsync($"/api/programas/{creado!.Id}", putPayload);
        putRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Put_CambiarCoordinador_Retorna204NoContent()
    {
        var client = CrearCliente("Direccion", tiene2Fa: true);

        // 1. Crear un programa
        var postPayload = new
        {
            Nombre = "Beca Con Coordinador " + Guid.NewGuid().ToString()[..8],
            PeriodoInicioId = Guid.NewGuid(),
            Cobertura = new { Tipo = 1 },
            Cupo = 10,
            DuracionPeriodos = 4,
            CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = await _factory.RegistrarDonanteAsync(), Monto = 20000m } }
        };

        var postRes = await client.PostAsJsonAsync("/api/programas", postPayload);
        var creado = await postRes.Content.ReadFromJsonAsync<ProgramaRegistradoDto>();

        // 2. Cambiar coordinador
        var nuevoCoordinadorId = Guid.NewGuid();
        var putPayload = new CambiarCoordinadorRequest(
            nuevoCoordinadorId,
            "Asignación de nuevo responsable");

        var putRes = await client.PutAsJsonAsync($"/api/programas/{creado!.Id}/coordinador", putPayload);
        putRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
